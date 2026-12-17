using System.Net;
using System.Net.Http.Headers;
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
        (source.Host is "maven.fabricmc.net" or "maven.minecraftforge.net" or
            "libraries.minecraft.net" or "cdn.modrinth.com" ||
            source.Host == "raw.githubusercontent.com" &&
            source.AbsolutePath.StartsWith("/GusConZ/GCraft.Catalog/", StringComparison.Ordinal));

    public Task<Stream> OpenReadAsync(Uri source, CancellationToken token)
    {
        if (!IsAllowed(source)) throw new InvalidDataException("Origen de paquete no permitido.");
        return client.GetStreamAsync(source, token);
    }

    public async Task TransferAsync(Uri source, long offset, long size, Func<Stream, bool, Task> consume,
        CancellationToken cancellationToken)
    {
        if (!IsAllowed(source)) throw new InvalidDataException("Origen de paquete no permitido.");
        using var request = new HttpRequestMessage(HttpMethod.Get, source);
        if (offset > 0) request.Headers.Range = new RangeHeaderValue(offset, null);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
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

    public void Dispose() => client.Dispose();
}
