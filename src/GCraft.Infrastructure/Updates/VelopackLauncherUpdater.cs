using GCraft.Core.Updates;
using Velopack;
using Velopack.Locators;

namespace GCraft.Infrastructure.Updates;

public sealed class VelopackLauncherUpdater : ILauncherUpdater
{
    private readonly string folder;
    private readonly string publicKey;
    private readonly IVelopackLocator locator;

    internal VelopackLauncherUpdater(string folder, string publicKey, IVelopackLocator locator)
    {
        this.folder = folder;
        this.publicKey = publicKey;
        this.locator = locator;
    }

    public static ILauncherUpdater? TryCreate(string? folder, string? publicKey) =>
        !string.IsNullOrWhiteSpace(folder) && !string.IsNullOrWhiteSpace(publicKey) &&
        VelopackLocator.Current.AppId == SignedLocalUpdateSource.AppId &&
        VelopackLocator.Current.CurrentlyInstalledVersion is not null
            ? new VelopackLauncherUpdater(folder, publicKey, VelopackLocator.Current) : null;

    public async Task ApplyIfAvailableAsync(IProgress<int> progress, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(2));
        var ct = deadline.Token;
        var source = new SignedLocalUpdateSource(folder, publicKey, ct);
        var manager = new UpdateManager(source, new UpdateOptions { AllowVersionDowngrade = false }, locator);
        if (!manager.IsInstalled) return;
        var update = await manager.CheckForUpdatesAsync().ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (update is null) return;
        await manager.DownloadUpdatesAsync(update, progress.Report, ct).ConfigureAwait(false);
        await SignedLocalUpdateSource.VerifyStagedAsync(locator.PackagesDir ??
            throw new InvalidDataException("Falta la carpeta de paquetes de Velopack."), update.TargetFullRelease, ct)
            .ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        manager.ApplyUpdatesAndRestart(update.TargetFullRelease);
    }
}
