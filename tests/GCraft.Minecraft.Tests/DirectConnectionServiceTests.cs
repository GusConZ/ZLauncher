using CmlLib.Core.Auth;
using GCraft.Core.Catalog;
using GCraft.Core.Instances;
using GCraft.Core.Minecraft;
using GCraft.Core.Profiles;
using GCraft.Minecraft.Instances;
using GCraft.Minecraft.Launch;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class DirectConnectionServiceTests : ILocalProfilePolicy, IInstallationVerifier,
    IAuthorizedSessionProvider, IInstanceStore
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly GameInstance active = new(Guid.NewGuid(), "Mundo", "1.21.1");
    private readonly DirectConnection request;
    private readonly DirectConnectionService service;
    private readonly Progress<InstallationProgress> progress = new();
    private bool allowed = true;
    private int checks;
    private int sessions;
    private Action? onVerify;

    public DirectConnectionServiceTests()
    {
        var server = new CatalogServer("norte", "Norte", "norte.test", 25565, "1.21.1");
        Assert.True(LocalProfileName.TryCreate("Prueba", out var name));
        request = new(new CatalogResult(new ServerCatalog([server]), CatalogOrigin.Remote), server,
            active, new MinecraftInstallation(new("1.21.1", "release", 21), "test", "javaw.exe"),
            LocalProfile.CreateIfAllowed(name, this));
        service = new DirectConnectionService(new InstanceManager(this), this, this, this);
    }

    [Fact]
    public async Task RejectsMissingAuthorizationBeforeReadingFiles()
    {
        var unconfigured = new DirectConnectionService(new InstanceManager(this), this, this, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => unconfigured.StartAsync(request, progress, Token));
        allowed = false;
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.StartAsync(request, progress, Token));
        Assert.Equal(0, checks);
    }

    [Fact]
    public async Task RechecksRevocationBeforeRequestingSession()
    {
        onVerify = () => allowed = false;
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.StartAsync(request, progress, Token));
        Assert.Equal(1, checks);
        Assert.Equal(0, sessions);
    }

    [Fact]
    public async Task DifferentActiveInstanceStopsLaunch()
    {
        var changed = request with { Instance = active with { Id = Guid.NewGuid() } };
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.StartAsync(changed, progress, Token));
        Assert.Equal(0, sessions);
    }

    [Fact]
    public async Task CancellationDuringVerificationStopsLaunch()
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);
        onVerify = cancel.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.StartAsync(request, progress, cancel.Token));
        Assert.Equal(0, sessions);
    }

    [Fact]
    public async Task VerificationFailureStopsLaunchAndAllowsRetry()
    {
        onVerify = () => throw new InvalidDataException();
        await Assert.ThrowsAsync<InvalidDataException>(() => service.StartAsync(request, progress, Token));
        Assert.Equal(0, sessions);
        onVerify = null;
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.StartAsync(request, progress, Token));
        Assert.Equal(2, checks);
        Assert.Equal(1, sessions);
    }

    bool ILocalProfilePolicy.Allows(LocalProfileName name) => allowed;
    Task IInstallationVerifier.VerifyAsync(MinecraftInstallation installation,
        IProgress<InstallationProgress> reporter, CancellationToken token)
    {
        checks++;
        onVerify?.Invoke();
        return Task.CompletedTask;
    }

    MSession? IAuthorizedSessionProvider.GetAuthorizedSession(LocalProfile profile, CatalogServer server)
    {
        sessions++;
        return null;
    }

    Task<InstanceState> IInstanceStore.LoadAsync(CancellationToken token) =>
        Task.FromResult(new InstanceState([active], active.Id));
    Task IInstanceStore.CreateAsync(GameInstance instance, CancellationToken token) => throw new NotSupportedException();
    Task IInstanceStore.BindServerAsync(Guid id, string serverId, CancellationToken token) => throw new NotSupportedException();
    Task IInstanceStore.SaveActiveAsync(Guid id, CancellationToken token) => throw new NotSupportedException();
    string IInstanceStore.GetGameDirectory(Guid id) => Path.Combine(AppContext.BaseDirectory, "game");
}
