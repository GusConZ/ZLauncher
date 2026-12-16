namespace GCraft.Core.Minecraft;

public interface IInstallationSource
{
    bool IsAllowed(Uri source);

    /// <summary>El consumidor debe cerrar el flujo de lectura.</summary>
    Task<Stream> OpenReadAsync(Uri source, CancellationToken cancellationToken);
}
