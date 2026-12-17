using GCraft.Core.Minecraft;

namespace GCraft.Infrastructure.Downloads;

public sealed class PackFileSource : IInstallationSource, IDisposable
{
    private readonly HttpClient client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        ConnectTimeout = TimeSpan.FromSeconds(15),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    }) { Timeout = TimeSpan.FromSeconds(45) };

    public bool IsAllowed(Uri source) =>
        source.IsAbsoluteUri && source.Scheme == Uri.UriSchemeHttps && source.IsDefaultPort &&
        source.UserInfo.Length == 0 && source.Query.Length == 0 && source.Fragment.Length == 0 &&
        source.Host is "maven.fabricmc.net" or "maven.minecraftforge.net" or
            "libraries.minecraft.net" or "cdn.modrinth.com";

    public Task<Stream> OpenReadAsync(Uri source, CancellationToken token)
    {
        if (!IsAllowed(source)) throw new InvalidDataException("Origen de paquete no permitido.");
        return client.GetStreamAsync(source, token);
    }

    public void Dispose() => client.Dispose();
}
