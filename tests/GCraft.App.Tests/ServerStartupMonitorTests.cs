using GCraft.App.ViewModels;
using GCraft.Core.Catalog;
using Xunit;

namespace GCraft.App.Tests;

public sealed class ServerStartupMonitorTests
{
    [Fact]
    public async Task RequiresConsecutiveOnlineRepliesEvenWithoutPlayerCounts()
    {
        var results = new Queue<ServerAvailability>(
            [ServerAvailability.Online, ServerAvailability.NoResponse, ServerAvailability.Online, ServerAvailability.Online]);

        var ready = await ServerStartupMonitor.WaitAsync(
            _ => Task.FromResult(new ServerStatus(results.Dequeue())),
            TimeSpan.FromMilliseconds(10), TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);

        Assert.True(ready);
        Assert.Empty(results);
    }

    [Fact]
    public async Task ClosingWhileWaitingCancelsTheProbe()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = ServerStartupMonitor.WaitAsync(async token =>
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new(ServerAvailability.Online);
        }, TimeSpan.FromMilliseconds(10), TimeSpan.FromSeconds(3), stop.Token);

        await started.Task.WaitAsync(stop.Token);
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
    }
}
