using GCraft.Core.Minecraft;

namespace GCraft.Infrastructure.Downloads;

public sealed class MojangFileSource(string? objectCache = null) : IInstallationSource, IDisposable
{
    private readonly HttpClient client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        ConnectTimeout = TimeSpan.FromSeconds(15),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    public bool IsAllowed(Uri source) =>
        source.IsAbsoluteUri && source.Scheme == Uri.UriSchemeHttps && source.IsDefaultPort &&
        source.UserInfo.Length == 0 && source.Fragment.Length == 0 && source.Query.Length == 0 &&
        source.Host is "piston-meta.mojang.com" or "piston-data.mojang.com" or
            "launchermeta.mojang.com" or "launcher.mojang.com" or
            "libraries.minecraft.net" or "resources.download.minecraft.net";

    public Task<Stream> OpenReadAsync(Uri source, CancellationToken cancellationToken)
    {
        if (!IsAllowed(source))
            throw new InvalidDataException("Origen de instalación no permitido.");

        cancellationToken.ThrowIfCancellationRequested();
        // El identificador de Mojang sirve solo para localizar el objeto. El instalador
        // comprueba también el tamaño y SHA-256 firmado de cada archivo de la caché.
        if (objectCache is not null && Directory.Exists(objectCache) &&
            !File.GetAttributes(objectCache).HasFlag(FileAttributes.ReparsePoint))
        {
            var hash = source.Segments.Select(s => s.TrimEnd('/'))
                .FirstOrDefault(s => s.Length == 40 && s.All(char.IsAsciiHexDigit));
            if (hash is not null)
            {
                var file = Path.Combine(objectCache, hash);
                if (File.Exists(file) && !File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))
                    return Task.FromResult<Stream>(new FileStream(file, FileMode.Open, FileAccess.Read,
                        FileShare.Read, bufferSize: 81920, useAsync: true));
            }
        }

        return client.GetStreamAsync(source, cancellationToken);
    }

    public void Dispose() => client.Dispose();
}
