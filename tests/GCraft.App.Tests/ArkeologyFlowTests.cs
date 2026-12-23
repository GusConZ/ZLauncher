using System.IO;
using GCraft.App.ViewModels;
using GCraft.Core.Catalog;
using GCraft.Core.Instances;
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
    private readonly CatalogLocalProfiles local = new();
    private readonly List<DirectConnection> calls = [];
    private readonly TaskCompletionSource installing = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private int installs;
    private bool block;
    private bool fail;
    private InstallationProgress? baseProgress;

    private CatalogServer server = new("arkeology", "Arkeology", "nuevo.test", 33333, "1.21.1")
        { Pack = new("fabric", "0.20.1", []) };
    private CatalogServer? second;
    public Task<CatalogResult> LoadAsync(IProgress<CatalogStage> progress, CancellationToken token) =>
        Task.FromResult(new CatalogResult(new ServerCatalog(second is null ? [server] : [server, second]),
            CatalogOrigin.Remote));

    public ArkeologyFlowTests()
    {
        accounts = PlayerAccounts.Create(false, null, new CatalogLocalSessions(local));
        main = CreateModel();
        _ = main.Connection;
    }

    private MainWindowViewModel CreateModel(IServerStatusSource? status = null,
        IAternosStartPrompt? prompt = null) =>
        new(new JsonLocalProfileStore(root), accounts, Token, this)
        {
            LocalProfiles = local,
            Instances = new InstanceViewModel(new InstanceManager(new JsonInstanceStore(root)), Token),
            Installation = new InstallationViewModel(this, Token),
            Catalog = new CatalogViewModel(this, Token, statusSource: status),
            AternosStartPrompt = prompt
        };

    private async Task EnterAsync(MainWindowViewModel? model = null)
    {
        model ??= main;
        await model.LoadAsync();
        Assert.False(model.Connection.ConnectCommand.CanExecute(null));
        Assert.False(model.ShowMicrosoft);
        Assert.True(model.ShowCatalog);
        model.Name = "Prueba";
        await model.SaveAsync();
        Assert.True(model.Connection.ConnectCommand.CanExecute(null));
    }

    [Fact]
    public async Task PlayRetriesWhenStatusDoesNotRespondThenLaunchesWhenOnline()
    {
        server = server with { Host = "arkeology.aternos.me" };
        var status = new PlayStatusSource { Availability = ServerAvailability.NoResponse };
        var prompt = new StartPrompt(AternosStartResult.Cancelled);
        var model = CreateModel(status, prompt);
        await EnterAsync(model);

        await model.Connection.ConnectAsync();
        Assert.Equal("Reintentar", model.Connection.PlayLabel);
        Assert.True(model.Connection.ShowPlayWithoutJoining);
        Assert.Equal(0, prompt.Calls);
        Assert.Equal(0, installs);

        status.Availability = ServerAvailability.Online;
        await model.Connection.ConnectAsync();
        Assert.Equal(server, Assert.Single(calls).Server);
        Assert.True(calls[0].JoinServer);
        Assert.Equal(0, prompt.Calls);
    }

    [Fact]
    public async Task CancellingAternosStillAllowsOpeningMinecraftMenuWithTheSelectedModpack()
    {
        server = server with { Host = "arkeology.aternos.me" };
        var prompt = new StartPrompt(AternosStartResult.Cancelled);
        var model = CreateModel(new PlayStatusSource { Availability = ServerAvailability.Offline }, prompt);
        await EnterAsync(model);
        Assert.True(model.Connection.ShowPlayWithoutJoining);

        await model.Connection.ConnectAsync();
        Assert.True(model.Connection.ShowPlayWithoutJoining);
        Assert.Equal("Servidor desconectado.", model.Connection.Notice);

        await model.Connection.ConnectAsync();
        Assert.Equal("Encendido cancelado.", model.Connection.Notice);
        Assert.True(model.Connection.ShowPlayWithoutJoining);
        Assert.True(model.Connection.PlayWithoutJoiningCommand.CanExecute(null));

        model.Connection.PlayWithoutJoiningCommand.Execute(null);
        await model.Connection.Running;

        var request = Assert.Single(calls);
        Assert.False(request.JoinServer);
        Assert.Equal(server, request.Server);
        Assert.Equal(server.Id, request.Instance?.ServerId);
        Assert.Equal(ConnectionRequirement.Ready, request.Requirement);
        Assert.Equal(1, installs);
        Assert.Equal(1, prompt.Calls);
        Assert.False(model.Connection.IsGameRunning);
        Assert.True(model.Connection.ShowPlayWithoutJoining);
    }

    [Theory]
    [InlineData(AternosStartResult.Ready, 1)]
    [InlineData(AternosStartResult.Cancelled, 0)]
    [InlineData(AternosStartResult.TimedOut, 0)]
    public async Task OfflineAternosOpensThePanelOnlyAfterConfirmation(AternosStartResult result, int expectedLaunches)
    {
        server = server with { Host = "arkeology.aternos.me" };
        var status = new PlayStatusSource { Availability = ServerAvailability.Offline };
        var prompt = new StartPrompt(result);
        var model = CreateModel(status, prompt);
        await EnterAsync(model);

        await model.Connection.ConnectAsync();
        Assert.Equal("Encender servidor", model.Connection.PlayLabel);
        Assert.Equal(0, prompt.Calls);
        Assert.Equal(0, installs);

        await model.Connection.ConnectAsync();
        Assert.Equal(1, prompt.Calls);
        Assert.Equal(expectedLaunches, calls.Count);
        Assert.Equal(expectedLaunches, installs);
    }

    private sealed class PlayStatusSource : IServerStatusSource
    {
        public ServerAvailability Availability { get; set; }
        public Task<ServerStatus> QueryAsync(CatalogServer server, CancellationToken token) =>
            Task.FromResult(new ServerStatus(Availability));
    }

    private sealed class StartPrompt(AternosStartResult result) : IAternosStartPrompt
    {
        public int Calls { get; private set; }
        public Task<AternosStartResult> WaitAsync(CatalogServer server, Func<CancellationToken, Task<bool>> waitForOnline,
            CancellationToken token)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    [Fact]
    public async Task PlayUsesIndependentInstancesForTwoAuthorizedServers()
    {
        var digest = new string('a', 64);
        var url = $"{CatalogReleaseAssets.BaseUrl}otra-zona-{new string('1', 32)}/bundles-{digest}.zip";
        await EnterAsync();
        second = new("otra-zona", "Otra zona", "otra.test", 25566, "1.21.1")
        {
            AllowLocalProfiles = true,
            Pack = new("vanilla", null, [])
            {
                UseReleaseAssets = true,
                Bundles = [new("extras.zip", url, 100, digest)]
            }
        };
        await main.Catalog!.RefreshAsync();
        await main.Connection.ConnectAsync();
        main.Catalog.Selected = second;
        Assert.True(main.Connection.ConnectCommand.CanExecute(null));

        await main.Connection.ConnectAsync();
        Assert.Equal(2, calls.Count);
        Assert.Equal(server.Id, calls[0].Instance?.ServerId);
        Assert.Equal(second.Id, calls[1].Instance?.ServerId);
        Assert.NotEqual(calls[0].Instance?.Id, calls[1].Instance?.Id);
        Assert.Equal(url, Assert.Single(calls[1].Server!.Pack!.Bundles).Url);
        Assert.NotNull(accounts.GetAuthorizedSession(calls[1].Profile!, second));
        Assert.Equal(1, installs);

        second = second with { AllowLocalProfiles = false };
        await main.Catalog.RefreshAsync();
        Assert.False(main.Connection.ConnectCommand.CanExecute(null));
        Assert.Contains("no admite perfiles locales", main.Connection.Status);
    }

    [Fact]
    public async Task SavedProfileOpensPanelAndPreparesPlayWithoutDownloading()
    {
        var store = new JsonLocalProfileStore(root);
        Assert.True(LocalProfileName.TryCreate("Guardado", out var name));
        await store.SaveAsync(name, Token);

        await main.LoadAsync();

        Assert.False(main.ShowPrompt);
        Assert.Equal("Guardado", main.CurrentProfile?.Name.Value);
        Assert.Equal(server, main.Catalog?.Selected);
        Assert.True(main.Connection.ConnectCommand.CanExecute(null));
        Assert.Equal(0, installs);
        Assert.Empty(calls);
    }

    [Theory]
    [InlineData(1, 4, 300, 1000, false, null, "Descargando… 30 %", 30)]
    [InlineData(2154, 4366, 9, 10, true, null, "Verificando… 49 %", 49)]
    [InlineData(0, 0, 0, 0, false, InstallationPhase.Installing, "Instalando…", null)]
    public async Task PlayShowsTheStageAndAvailablePercentage(int files, int totalFiles, int bytes, int totalBytes,
        bool verifying, InstallationPhase? phase, string text, int? percent)
    {
        await EnterAsync();
        block = true;
        baseProgress = new(files, totalFiles, bytes, totalBytes, verifying, Phase: phase);
        var pending = main.Connection.ConnectAsync();
        await installing.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(text, main.Connection.Status);
        Assert.Equal(percent, main.Connection.ProgressPercent);
        Assert.Equal(percent is null, main.Connection.IsProgressIndeterminate);
        Assert.Null(main.Connection.Notice);
        Assert.False(main.Connection.ShowPlayWithoutJoining);
        main.Connection.Cancel();
        await pending.WaitAsync(TimeSpan.FromSeconds(10), Token);
        Assert.Equal("Inicio cancelado.", main.Connection.Notice);
        Assert.Null(main.Connection.ProgressPercent);
    }

    [Fact]
    public async Task PlayUsesTheUpdatedModpackForTheSelectedServer()
    {
        await EnterAsync();
        var mod = new ClientMod("extra.jar", "https://cdn.modrinth.com/data/Ab/versions/Cd/extra.jar", 42,
            new string('a', 64));
        server = server with { Pack = server.Pack! with { Mods = [mod] } };
        await main.Connection.ConnectAsync();
        Assert.Equal(mod, Assert.Single(Assert.Single(calls).Server!.Pack!.Mods));
    }

    [Fact]
    public async Task PlayReusesNamedInstanceWhenNoneIsActive()
    {
        var store = new JsonInstanceStore(root);
        var arkeology = new GameInstance(Guid.NewGuid(), "Arkeology", "1.21.1");
        await store.CreateAsync(arkeology, Token);
        var savedWorld = Path.Combine(store.GetGameDirectory(arkeology.Id), "saves", "my-world");
        File.WriteAllText(savedWorld, "existing data");
        await store.CreateAsync(new GameInstance(Guid.NewGuid(), "Otro mundo", "1.21.1"), Token);
        await EnterAsync();
        Assert.Null(main.Instances!.Active);

        await main.Connection.ConnectAsync();

        Assert.Equal(arkeology with { ServerId = "arkeology" }, Assert.Single(calls).Instance);
        Assert.Equal("existing data", File.ReadAllText(savedWorld));
        Assert.Equal(2, main.Instances.Items.Count);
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
    public async Task KeepsAnUnrelatedInstanceSeparateAndBlocksLaunchOnFailedInstall()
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
        var selected = Assert.Single(calls).Instance;
        Assert.Equal("arkeology", selected?.ServerId);
        Assert.NotEqual(existing?.Id, selected?.Id);
        Assert.Contains(existing!, main.Instances.Items);
        Assert.Equal(2, main.Instances.Items.Count);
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
        if (baseProgress is { } value) progress.Report(value);
        installing.TrySetResult();
        if (block) await Task.Delay(Timeout.Infinite, token);
        if (fail) throw new InvalidDataException();
        return new MinecraftInstallation(new("1.21.1", "release", 21), root, "javaw.exe");
    }

    Task<IRunningGame> IDirectConnectionService.StartAsync(DirectConnection request, IProgress<InstallationProgress> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        calls.Add(request);
        return Task.FromResult<IRunningGame>(new FakeRunningGame());
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
