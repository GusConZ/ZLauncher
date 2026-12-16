namespace GCraft.Core.Minecraft;

public interface IVanillaInstaller
{
    Task<MinecraftInstallation> InstallAsync(IProgress<InstallationProgress> progress,
        CancellationToken cancellationToken);
}
