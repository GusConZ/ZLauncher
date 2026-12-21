namespace GCraft.Core.Updates;

public interface ILauncherUpdater
{
    Task ApplyIfAvailableAsync(Func<CancellationToken, Task> updateAvailable, IProgress<int> progress,
        CancellationToken token);
}
