namespace GCraft.Core.Updates;

public interface ILauncherUpdater
{
    Task ApplyIfAvailableAsync(IProgress<int> progress, CancellationToken token);
}
