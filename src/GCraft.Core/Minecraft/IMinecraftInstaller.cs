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
    bool Verifying = false, string? Stage = null, double BytesPerSecond = 0, InstallationPhase? Phase = null);

public enum InstallationPhase { Preparing, Verifying, Downloading, Installing, Updating }

public sealed record MinecraftInstallation(MinecraftVersionInfo Version, string Root, string JavaExecutable)
{
    public string? RuntimeProfileUrl { get; init; }
    public string? DescriptorSha256 { get; init; }
}
