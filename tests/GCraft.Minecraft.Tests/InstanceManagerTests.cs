using GCraft.Core.Instances;
using GCraft.Core.Minecraft;
using GCraft.Minecraft.Instances;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class InstanceManagerTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly InstanceManager manager = new(new MemoryStore());
    private readonly MinecraftInstallation installation =
        new(new MinecraftVersionInfo("1.21.1", "release", 21), "runtime", "javaw.exe");

    [Fact]
    public async Task ActiveInstanceChangesOnlyTheGameDirectory()
    {
        var first = (await manager.CreateAsync("Uno", Token)).Active!;
        var a = await manager.ResolveActiveAsync(installation, Token);
        await manager.CreateAsync("Dos", Token);
        var b = await manager.ResolveActiveAsync(installation, Token);

        Assert.NotEqual(a.GameDirectory, b.GameDirectory);
        Assert.Same(installation, a.Installation);
        Assert.Same(installation, b.Installation);
        await manager.SelectAsync(first.Id, Token);
        Assert.Equal(a, await manager.ResolveActiveAsync(installation, Token));
    }

    [Fact]
    public async Task RejectsDuplicatesAndUnknownSelection()
    {
        var first = (await manager.CreateAsync("Mundo", Token)).Active;
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.CreateAsync("MUNDO", Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.SelectAsync(Guid.NewGuid(), Token));
        var state = await manager.LoadAsync(Token);
        Assert.Equal(first, state.Active);
        Assert.Single(state.Items);
    }

    [Fact]
    public async Task RequiresAnActiveInstance()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.ResolveActiveAsync(installation, Token));
    }

    [Theory]
    [InlineData("1.20.1", "release", 21)]
    [InlineData("1.21.1", "snapshot", 21)]
    [InlineData("1.21.1", "release", 17)]
    public async Task RejectsMismatchedInstallation(string id, string type, int java)
    {
        await manager.CreateAsync("Uno", Token);
        var other = installation with { Version = new MinecraftVersionInfo(id, type, java) };
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.ResolveActiveAsync(other, Token));
    }

    private sealed class MemoryStore : IInstanceStore
    {
        private readonly List<GameInstance> items = [];
        private Guid? active;
        public Task<InstanceState> LoadAsync(CancellationToken token) =>
            Task.FromResult(new InstanceState(items.ToArray(), active));
        public Task CreateAsync(GameInstance instance, CancellationToken token)
        {
            items.Add(instance);
            return Task.CompletedTask;
        }
        public Task SaveActiveAsync(Guid id, CancellationToken token)
        {
            active = id;
            return Task.CompletedTask;
        }
        public string GetGameDirectory(Guid id) => Path.Combine(id.ToString("N"), "game");
    }
}
