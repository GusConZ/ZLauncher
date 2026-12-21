using GCraft.Core.Catalog;

namespace GCraft.Core.Minecraft;

public interface IVanillaInstaller
{
    Task<MinecraftInstallation> InstallAsync(IProgress<InstallationProgress> progress,
        CancellationToken cancellationToken);

    Task<MinecraftInstallation> InstallAsync(string version, IProgress<InstallationProgress> progress,
        CancellationToken cancellationToken) =>
        version == MinecraftCompatibility.DefaultVersion
            ? InstallAsync(progress, cancellationToken)
            : throw new InvalidDataException("La versión solicitada no está disponible.");

    Task<MinecraftInstallation> InstallAsync(CatalogServer server, IProgress<InstallationProgress> progress,
        CancellationToken cancellationToken) => InstallAsync(server.MinecraftVersion, progress, cancellationToken);
}
