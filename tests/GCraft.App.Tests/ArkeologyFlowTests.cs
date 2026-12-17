using System.IO;
using GCraft.App.ViewModels;
using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;
using GCraft.Core.Profiles;
using GCraft.Infrastructure.Instances;
using GCraft.Infrastructure.Profiles;
using GCraft.Minecraft.Instances;
using GCraft.Minecraft.Launch;
using Xunit;

namespace GCraft.App.Tests;

public sealed class ArkeologyFlowTests : IVanillaInstaller, IDirectConnectionService, IServerCatalogSource, IDisposable
{
    private readonly string root = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
    private readonly MainWindowViewModel main;
    private readonly PlayerAccounts accounts;
    private readonly List<DirectConnection> calls = [];
    private readonly TaskCompletionSource installing = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private int installs;
    private bool block;
    private bool fail;

    private CatalogServer server = new("arkeology", "Arkeology", "nuevo.test", 33333, "1.21.1")
        { Pack = new("fabric", "0.20.1", []) };
    public Task<CatalogResult> LoadAsync(IProgress<CatalogStage> progress, CancellationToken token) =>
        Task.FromResult(new CatalogResult(new ServerCatalog([server]), CatalogOrigin.Remote));

    public ArkeologyFlowTests()
    {
        var local = new ArkeologyProfile();
        accounts = PlayerAccounts.Create(false, null, new ArkeologySessions(local));
        main = new MainWindowViewModel(new JsonLocalProfileStore(root), accounts, Token, this)
        {
            Arkeology = local,
            Instances = new InstanceViewModel(new InstanceManager(new JsonInstanceStore(root)), Token),
            Installation = new InstallationViewModel(this, Token),
            Catalog = new CatalogViewModel(this, Token)
        };
        _ = main.Connection;
    }

    private async Task EnterAsync()
    {
        await main.LoadAsync();
        Assert.False(main.Connection.ConnectCommand.CanExecute(null));
        Assert.False(main.ShowMicrosoft);
        Assert.True(main.ShowCatalog);
        main.Name = "Prueba";
        await main.SaveAsync();
        Assert.True(main.Connection.ConnectCommand.CanExecute(null));
    }

    [Fact]
    public async Task FirstPlayPreparesOneInstanceAndOnlyUsesArkeology()
    {
        await EnterAsync();
        Assert.Empty(main.Instances!.Items);
        Assert.Equal(0, installs);
        await main.Connection.ConnectAsync();
        var request = Assert.Single(calls);
        Assert.Equal("Prueba", request.Profile?.Name.Value);
        Assert.Equal("Arkeology", request.Instance?.Name);
        Assert.Equal(CatalogOrigin.Remote, request.Catalog?.Origin);
        Assert.Equal(server, request.Server);
        Assert.NotNull(accounts.GetAuthorizedSession(request.Profile!, server));
        Assert.Equal(ConnectionRequirement.Ready, request.Requirement);
        var redirect = request with { Server = request.Server! with { Host = "otro.test" } };
        Assert.Equal(ConnectionRequirement.RefreshCatalog, redirect.Requirement);
        var cache = new CatalogResult(new ServerCatalog([request.Server]), CatalogOrigin.Cache);
        Assert.Equal(ConnectionRequirement.RefreshCatalog, (request with { Catalog = cache }).Requirement);
        Assert.Equal(ConnectionRequirement.RefreshCatalog, new DirectConnection(null, request.Server,
            request.Instance, request.Installation, request.Profile).Requirement);

        main.ChangeProfileCommand.Execute(null);
        Assert.False(accounts.Allows(request.Profile!.Name));
        main.Name = "Segundo";
        await main.SaveAsync();
        await main.Connection.ConnectAsync();
        Assert.Equal("Segundo", calls[1].Profile?.Name.Value);
        Assert.Single(main.Instances.Items);
        Assert.Equal(1, installs);
    }

    [Fact]
    public async Task RemoteUpdateSelectsNewAddressAndLoaderAndRevokesOldDestination()
    {
        await EnterAsync();
        var before = server;
        var profile = main.CurrentProfile!;
        Assert.NotNull(accounts.GetAuthorizedSession(profile, before));
        server = server with { Port = 24444, Host = "forge.test", Pack = new("forge", "52.1.20", []) };
        await main.Catalog!.RefreshAsync();
        Assert.Null(accounts.GetAuthorizedSession(profile, before));
        Assert.Contains("forge.test:24444", main.Catalog.Details);
        Assert.Contains("Forge 52.1.20", main.Catalog.Details);
        await main.Connection.ConnectAsync();
        Assert.Equal(server, Assert.Single(calls).Server);
    }

    [Fact]
    public async Task KeepsExistingInstanceAndBlocksLaunchOnFailedInstall()
    {
        await EnterAsync();
        main.Instances!.NewName = "Existente";
        await main.Instances.CreateAsync();
        var existing = main.Instances.Active;
        fail = true;
        await main.Connection.ConnectAsync();
        Assert.Empty(calls);
        Assert.Contains("verificación", main.Connection.Status);
        fail = false;
        await main.Connection.ConnectAsync();
        Assert.Equal(existing, Assert.Single(calls).Instance);
        Assert.Single(main.Instances.Items);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancellingOrSwitchingProfileStopsPendingPreparation(bool change)
    {
        await EnterAsync();
        block = true;
        var pending = main.Connection.ConnectAsync();
        await installing.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
        await main.Connection.ConnectAsync();
        if (change) main.ChangeProfileCommand.Execute(null);
        else main.Connection.Cancel();
        await pending.WaitAsync(TimeSpan.FromSeconds(10), Token);
        Assert.Empty(calls);
        Assert.Equal(1, installs);
        Assert.False(main.Connection.IsBusy);
        Assert.False(main.Installation!.IsBusy);
        Assert.Equal(!change, main.Connection.ConnectCommand.CanExecute(null));
    }

    public async Task<MinecraftInstallation> InstallAsync(IProgress<InstallationProgress> progress, CancellationToken token)
    {
        installs++;
        installing.TrySetResult();
        if (block) await Task.Delay(Timeout.Infinite, token);
        if (fail) throw new InvalidDataException();
        return new MinecraftInstallation(new("1.21.1", "release", 21), root, "javaw.exe");
    }

    Task IDirectConnectionService.StartAsync(DirectConnection request, IProgress<InstallationProgress> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        calls.Add(request);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
