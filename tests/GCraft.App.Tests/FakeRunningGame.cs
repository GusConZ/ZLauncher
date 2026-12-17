using GCraft.Core.Minecraft;

namespace GCraft.App.Tests;

internal sealed class FakeRunningGame : IRunningGame
{
    private readonly TaskCompletionSource exited = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public FakeRunningGame(bool alreadyExited = true)
    {
        if (alreadyExited) Exit();
    }

    public int CloseRequests { get; private set; }

    public bool RequestClose()
    {
        CloseRequests++;
        Exit();
        return true;
    }

    public void Exit() => exited.TrySetResult();
    public Task WaitForExitAsync(CancellationToken token) => exited.Task.WaitAsync(token);
    public void Dispose() { }
}
