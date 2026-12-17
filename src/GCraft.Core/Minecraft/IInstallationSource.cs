namespace GCraft.Core.Minecraft;

public interface IInstallationSource
{
    bool IsAllowed(Uri source);

    /// <summary>El consumidor debe cerrar el flujo de lectura.</summary>
    Task<Stream> OpenReadAsync(Uri source, CancellationToken cancellationToken);
}

public interface IResumableInstallationSource : IInstallationSource
{
    /// <summary>El segundo argumento de consume indica si se aceptó el desplazamiento solicitado.</summary>
    Task TransferAsync(Uri source, long offset, long size, Func<Stream, bool, Task> consume,
        CancellationToken cancellationToken);
}
