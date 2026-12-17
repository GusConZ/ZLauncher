using System.Net;
using GCraft.Core.Catalog;

namespace GCraft.Infrastructure.Catalog;

public sealed class RemoteServerCatalog : IServerCatalogSource, IDisposable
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

    private async Task<CatalogResult> LoadCoreAsync(IProgress<CatalogStage> progress, CancellationToken token)
    {
        byte[] json;
        byte[] signature;
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(timeout);
            progress.Report(CatalogStage.Downloading);
            json = await DownloadAsync(url, SignedCatalog.MaxBytes, deadline.Token);
            progress.Report(CatalogStage.DownloadingSignature);
            signature = await DownloadAsync(new Uri(url.AbsoluteUri + ".sig"), SignedCatalog.SignatureSize, deadline.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
        {
            token.ThrowIfCancellationRequested();
            progress.Report(CatalogStage.ReadingCache);
            var cached = await cache.ReadAsync(verifier, token);
            if (cached is null) throw;
            return new CatalogResult(cached, CatalogOrigin.Cache);
        }

        token.ThrowIfCancellationRequested();
        progress.Report(CatalogStage.Verifying);
        var catalog = verifier.Verify(json, signature);
        token.ThrowIfCancellationRequested();
        try
        {
            await cache.SaveAsync(json, signature, token);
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
