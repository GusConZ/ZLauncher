using GCraft.Core.Catalog;

namespace GCraft.App.ViewModels;

public enum AternosStartResult { Ready, Cancelled, TimedOut }

public interface IAternosStartPrompt
{
    Task<AternosStartResult> WaitAsync(CatalogServer server, Func<CancellationToken, Task<bool>> waitForOnline,
        CancellationToken token);
}

internal static class ServerStartupMonitor
{
    internal static async Task<bool> WaitAsync(Func<CancellationToken, Task<ServerStatus>> query,
        TimeSpan interval, TimeSpan timeout, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        using var timer = new PeriodicTimer(interval);
        var consecutive = 0;
        try
        {
            do
            {
                var status = await query(deadline.Token);
                deadline.Token.ThrowIfCancellationRequested();
                consecutive = status.Availability == ServerAvailability.Online ? consecutive + 1 : 0;
                if (consecutive == 2) return true;
            } while (await timer.WaitForNextTickAsync(deadline.Token));
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !token.IsCancellationRequested) { }
        return false;
    }
}
