using System.Net;
using System.Net.Http.Headers;
using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;

namespace GCraft.Infrastructure.Downloads;

public sealed class PackFileSource : IResumableInstallationSource, IDisposable
{
    private readonly HttpClient client;

    public PackFileSource() : this(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        ConnectTimeout = TimeSpan.FromSeconds(15),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    }) { }

    internal PackFileSource(HttpMessageHandler handler) => client = new(handler) { Timeout = TimeSpan.FromSeconds(45) };

    public bool IsAllowed(Uri source) =>
        source.IsAbsoluteUri && source.Scheme == Uri.UriSchemeHttps && source.IsDefaultPort &&
        source.UserInfo.Length == 0 && source.Query.Length == 0 && source.Fragment.Length == 0 &&
        (source.Host is "maven.fabricmc.net" or "maven.minecraftforge.net" or "maven.neoforged.net" or
            "libraries.minecraft.net" or "cdn.modrinth.com" ||
            source.Host == "raw.githubusercontent.com" &&
            source.AbsolutePath.StartsWith("/GusConZ/GCraft.Catalog/", StringComparison.Ordinal) ||
            CatalogReleaseAssets.IsAssetUrl(source.OriginalString));

    public async Task<Stream> OpenReadAsync(Uri source, CancellationToken token)
    {
        if (!IsAllowed(source)) throw new InvalidDataException("Origen de paquete no permitido.");
        if (!CatalogReleaseAssets.IsAssetUrl(source.OriginalString))
            return await client.GetStreamAsync(source, token);
        var response = await SendAsync(source, 0, token);
        try
        {
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStreamAsync(token);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    public async Task TransferAsync(Uri source, long offset, long size, Func<Stream, bool, Task> consume,
        CancellationToken cancellationToken)
    {
        if (!IsAllowed(source)) throw new InvalidDataException("Origen de paquete no permitido.");
        using var response = await SendAsync(source, offset, cancellationToken);
        if (offset > 0 && response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            response.Dispose();
            await TransferAsync(source, 0, size, consume, cancellationToken);
            return;
        }
        response.EnsureSuccessStatusCode();
        var resumed = response.StatusCode == HttpStatusCode.PartialContent;
        var headers = response.Content.Headers;
        var range = headers.ContentRange;
        if (resumed
            ? offset == 0 || range?.Unit != "bytes" || range.From != offset || range.To != size - 1 || range.Length != size
            : response.StatusCode != HttpStatusCode.OK || range is not null)
            throw new InvalidDataException("Rango de descarga incorrecto.");
        if (headers.ContentLength is long length && length != size - (resumed ? offset : 0))
            throw new InvalidDataException("Longitud de descarga incorrecta.");
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await consume(stream, resumed);
    }

    private async Task<HttpResponseMessage> SendAsync(Uri source, long offset, CancellationToken token)
    {
        var response = await GetAsync(source);
        if (!CatalogReleaseAssets.IsAssetUrl(source.OriginalString) ||
            response.StatusCode is not (HttpStatusCode.Found or HttpStatusCode.TemporaryRedirect))
            return response;

        var destination = response.Headers.Location;
        response.Dispose();
        if (destination is not { IsAbsoluteUri: true, Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0,
                Fragment.Length: 0, IdnHost: "release-assets.githubusercontent.com" or "objects.githubusercontent.com" })
            throw new InvalidDataException("Redirección del archivo del modpack no permitida.");
        return await GetAsync(destination);

        async Task<HttpResponseMessage> GetAsync(Uri address)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            if (offset > 0) request.Headers.Range = new RangeHeaderValue(offset, null);
            return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        }
    }

    public void Dispose() => client.Dispose();
}
