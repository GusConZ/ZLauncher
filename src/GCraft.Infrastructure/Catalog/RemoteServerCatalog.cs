using System.Net;
using System.Security.Cryptography;
using GCraft.Core.Catalog;

namespace GCraft.Infrastructure.Catalog;

public sealed class RemoteServerCatalog : IServerCatalogSource, IServerIconSource, IDisposable
{
    public const string DefaultUrl = "https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/catalog.json";
    public const string PublisherKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEZKNtRL9E0pfy75iJLIjs8eg4k8v3o2KroUBv/OCtC5PYEq0IJztoi/yCIPw2RHqeUPNHvsglT/aWvzeaftWsBw==";
    private readonly Uri url;
    private readonly SignedCatalog verifier;
    private readonly CatalogCache cache;
    private readonly HttpClient client;
    private readonly TimeSpan timeout;

    public RemoteServerCatalog(string dataDirectory, string source, string publicKey)
        : this(dataDirectory, source, publicKey, null, TimeSpan.FromSeconds(20)) { }

    internal RemoteServerCatalog(string dataDirectory, string source, string publicKey,
        HttpMessageHandler? handler, TimeSpan timeout)
    {
        url = ValidateSource(source);
        verifier = new SignedCatalog(publicKey);
        cache = new CatalogCache(dataDirectory, url, publicKey);
        this.timeout = timeout;
        client = new HttpClient(handler ?? new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(8),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        });
    }

    private static Uri ValidateSource(string source)
    {
        const string prefix = "https://raw.githubusercontent.com/";
        if (source.Length <= 1024 && source.StartsWith(prefix, StringComparison.Ordinal) &&
            source.EndsWith(".json", StringComparison.Ordinal))
        {
            var segments = source[prefix.Length..].Split('/');
            if (segments.Length >= 4 && segments.All(s => s.Length > 0 && s is not "." and not ".." &&
                s.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')))
                return new Uri(source);
        }
        throw new InvalidDataException("Origen de catálogo no permitido.");
    }

    public Task<CatalogResult> LoadAsync(IProgress<CatalogStage> progress, CancellationToken token) =>
        Task.Run(() => LoadCoreAsync(progress, token), token);

    public async Task<IReadOnlyDictionary<string, CatalogIcon>> LoadIconIndexAsync(CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        var index = new Uri(url, "server-icons.json");
        var pair = await Task.WhenAll(DownloadAsync(index, SignedCatalog.MaxBytes, deadline.Token),
            DownloadAsync(new Uri(index.AbsoluteUri + ".sig"), SignedCatalog.SignatureSize, deadline.Token))
            .ConfigureAwait(false);
        return verifier.VerifyIcons(pair[0], pair[1]);
    }

    public async Task<byte[]> LoadIconAsync(string serverId, CatalogIcon icon, CancellationToken token)
    {
        if (!icon.IsValidFor(serverId))
            throw new InvalidDataException("Origen del icono del servidor no permitido.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        var bytes = await DownloadAsync(new Uri(icon.Url), icon.Size, deadline.Token).ConfigureAwait(false);
        if (bytes.Length != icon.Size ||
            !CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes), Convert.FromHexString(icon.Sha256)))
            throw new InvalidDataException("El icono no coincide con el índice firmado.");
        return bytes;
    }

    private async Task<CatalogResult> LoadCoreAsync(IProgress<CatalogStage> progress, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        progress.Report(CatalogStage.Downloading);
        var manifest = DownloadAsync(url, SignedCatalog.MaxBytes, deadline.Token);
        progress.Report(CatalogStage.DownloadingSignature);
        var detachedSignature = DownloadAsync(new Uri(url.AbsoluteUri + ".sig"),
            SignedCatalog.SignatureSize, deadline.Token);
        var downloads = Task.WhenAll(manifest, detachedSignature);
        byte[][] pair;
        try
        {
            pair = await downloads;
        }
        catch (Exception) when (downloads.IsCanceled ||
            downloads.Exception?.InnerExceptions.All(ex => ex is HttpRequestException or IOException) == true)
        {
            token.ThrowIfCancellationRequested();
            progress.Report(CatalogStage.ReadingCache);
            var cached = await cache.ReadAsync(verifier, token);
            if (cached is null) throw;
            return new CatalogResult(cached, CatalogOrigin.Cache);
        }

        token.ThrowIfCancellationRequested();
        progress.Report(CatalogStage.Verifying);
        var catalog = verifier.Verify(pair[0], pair[1]);
        token.ThrowIfCancellationRequested();
        try
        {
            await cache.SaveAsync(pair[0], pair[1], token);
            return new CatalogResult(catalog, CatalogOrigin.Remote);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new CatalogResult(catalog, CatalogOrigin.RemoteWithoutCache);
        }
    }

    private async Task<byte[]> DownloadAsync(Uri address, int limit, CancellationToken token)
    {
        using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > limit)
            throw new InvalidDataException("Respuesta de catálogo no admitida.");

        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var buffer = new byte[limit + 1];
        var count = 0;
        while (count <= limit)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(count), token);
            if (read == 0) return buffer[..count];
            count += read;
        }
        throw new InvalidDataException("El catálogo supera el límite de descarga.");
    }

    public void Dispose() => client.Dispose();
}
