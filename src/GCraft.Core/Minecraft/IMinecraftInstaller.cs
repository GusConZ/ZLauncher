namespace GCraft.Core.Minecraft;

public interface IMinecraftInstaller
{
    Task<MinecraftInstallation> InstallAsync(
        ReadOnlyMemory<byte> manifest,
        ReadOnlyMemory<byte> signature,
        IProgress<InstallationProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

public sealed record InstallationProgress(int CompletedFiles, int TotalFiles, long Bytes, long TotalBytes,
    bool Verifying = false, string? Stage = null);

public sealed record MinecraftInstallation(MinecraftVersionInfo Version, string Root, string JavaExecutable);
