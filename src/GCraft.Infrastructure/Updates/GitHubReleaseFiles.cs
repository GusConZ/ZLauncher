using System.Net;
using System.Text.RegularExpressions;

namespace GCraft.Infrastructure.Updates;

internal sealed class GitHubReleaseFiles
{
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        ConnectTimeout = TimeSpan.FromSeconds(10),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    }) { Timeout = TimeSpan.FromSeconds(30) };

    private readonly string prefix;
    private readonly HttpClient client;

    internal GitHubReleaseFiles(string repository, HttpClient? client = null)
    {
        if (!Regex.IsMatch(repository, @"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9][A-Za-z0-9_.-]{0,99}\z"))
            throw new InvalidDataException("Repositorio de actualizaciones inválido.");

        prefix = "/" + repository + "/releases/";
        this.client = client ?? Client;
    }

    internal async Task<UpdateArtifact> OpenAsync(string name, CancellationToken token)
    {
        var address = new Uri($"https://github.com{prefix}latest/download/{name}");
        for (var hop = 0; hop < 5; hop++)
        {
            var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, token)
                .ConfigureAwait(false);
            try
            {
                if (response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or
                    HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
                {
                    var location = response.Headers.Location;
                    if (location is null || !Uri.TryCreate(address, location, out var destination) ||
                        !IsAllowed(destination, name))
                        throw new InvalidDataException("Redirección de actualización no permitida.");
                    address = destination;
                    response.Dispose();
                    continue;
                }
                response.EnsureSuccessStatusCode();
                if (response.StatusCode != HttpStatusCode.OK)
                    throw new InvalidDataException("Respuesta de actualización inválida.");
                var content = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                return new UpdateArtifact(content, response);
            }
            catch
            {
                response.Dispose();
                throw;
            }
        }
        throw new InvalidDataException("Demasiadas redirecciones para la actualización.");
    }

    private bool IsAllowed(Uri uri, string name) =>
        uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
        uri.Fragment.Length == 0 && (uri.IdnHost is "release-assets.githubusercontent.com" or "objects.githubusercontent.com" ||
            (uri.IdnHost == "github.com" && uri.Query.Length == 0 &&
             uri.AbsolutePath.StartsWith(prefix + "download/", StringComparison.OrdinalIgnoreCase) &&
             uri.AbsolutePath.EndsWith("/" + name, StringComparison.Ordinal)));
}

internal sealed class UpdateArtifact(Stream content, HttpResponseMessage? response = null) : IAsyncDisposable
{
    internal Stream Content => content;
    internal long? Length => content.CanSeek ? content.Length : response?.Content.Headers.ContentLength;

    public async ValueTask DisposeAsync()
    {
        try { await content.DisposeAsync().ConfigureAwait(false); }
        finally { response?.Dispose(); }
    }
}
