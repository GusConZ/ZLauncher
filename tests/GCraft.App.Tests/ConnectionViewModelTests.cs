using System.IO;
using GCraft.App.ViewModels;
using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;
using GCraft.Core.Profiles;
using GCraft.Infrastructure.Instances;
using GCraft.Minecraft.Instances;
using Xunit;

namespace GCraft.App.Tests;

public sealed class ConnectionViewModelTests : IServerCatalogSource, IVanillaInstaller, ILocalProfilePolicy,
    ILocalProfileStore, IDirectConnectionService, IDisposable
{
    private readonly string root = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
    private readonly CatalogServer server = new("norte", "Norte", "norte.test", 25565, "1.21.1");
    private readonly MainWindowViewModel main;
    private readonly ConnectionViewModel connection;
    private bool allow = true;
    private bool block;
    private bool fail;
    private bool removeSelected;
    private FakeRunningGame game = new();
    private readonly List<DirectConnection> calls = [];

    public ConnectionViewModelTests()
    {
        var token = TestContext.Current.CancellationToken;
        main = new MainWindowViewModel(this, this, token, this)
        {
            Installation = new InstallationViewModel(this, token),
            Catalog = new CatalogViewModel(this, token),
            Instances = new InstanceViewModel(new InstanceManager(new JsonInstanceStore(root)), token)
        };
        connection = main.Connection;
    }

    private async Task PrepareAsync()
    {
        await main.LoadAsync();
        Assert.Equal("Prueba", main.CurrentProfile?.Name.Value);
        Assert.Equal(server, main.Catalog!.Selected);
        main.Instances!.NewName = "Prueba";
        await main.Instances.CreateAsync();
        await main.Installation!.InstallAsync();
    }

    [Fact]
    public async Task PassesActiveInstanceAndSelectedServerOnlyWhenAuthorized()
    {
        Assert.False(connection.ConnectCommand.CanExecute(null));
        await PrepareAsync();
        allow = false;
        await connection.ConnectAsync();
        Assert.Empty(calls);
        Assert.Contains("autorizado", connection.Status);
        allow = true;
        main.Catalog!.Selected = main.Catalog.Servers[1];
        Assert.True(connection.ConnectCommand.CanExecute(null));
        await connection.ConnectAsync();
        var request = Assert.Single(calls);
        Assert.Equal(main.Instances!.Active, request.Instance);
        Assert.Equal(main.Installation!.Verified, request.Installation);
        Assert.Equal(25566, request.Server?.Port);
        Assert.Null(connection.Notice);
        main.ChangeProfileCommand.Execute(null);
        main.Name = "Otro";
        Assert.False(connection.ConnectCommand.CanExecute(null));
    }

    [Fact]
    public async Task FailedCatalogRefreshInvalidatesVisibleSelection()
    {
        await PrepareAsync();
        fail = true;
        await main.Catalog!.RefreshAsync();
        Assert.Equal(server, main.Catalog.Selected);
        Assert.True(connection.ConnectCommand.CanExecute(null));
        Assert.Contains("Actualiza", connection.Status);
        Assert.Null(connection.Notice);
        await connection.ConnectAsync();
        Assert.Empty(calls);
        Assert.Contains("No se pudo verificar", connection.Notice);
    }

    [Fact]
    public async Task PlayDoesNotLaunchTheFallbackWhenTheSelectedServerDisappears()
    {
        await PrepareAsync();
        removeSelected = true;
        await connection.ConnectAsync();
        Assert.Equal("sur", main.Catalog!.Selected?.Id);
        Assert.Empty(calls);
        Assert.Contains("ya no está disponible", connection.Status);
    }

    [Fact]
    public async Task FailedReverificationClearsPreviousInstallation()
    {
        await PrepareAsync();
        fail = true;
        await main.Installation!.InstallAsync();
        Assert.Null(main.Installation.Verified);
        Assert.False(connection.ConnectCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelsOnceAndGuardsAgainstRepeatedClicks(bool changeSelection)
    {
        await PrepareAsync();
        block = true;
        connection.ConnectCommand.Execute(null);
        Assert.True(connection.IsBusy);
        Assert.Equal("En ejecución", connection.PlayLabel);
        Assert.False(connection.ConnectCommand.CanExecute(null));
        await connection.ConnectAsync();
        Assert.Single(calls);
        if (changeSelection) main.Catalog!.Selected = main.Catalog.Servers[1];
        else connection.CancelCommand.Execute(null);
        await connection.Running;
        Assert.False(connection.IsBusy);
        Assert.True(connection.ConnectCommand.CanExecute(null));
        Assert.Contains("cancelado", connection.Status);
    }

    [Fact]
    public async Task ChangeProfileCancelsPendingLaunchAndRequiresNewConfirmation()
    {
        await PrepareAsync();
        block = true;
        var starting = connection.ConnectAsync();
        main.ChangeProfileCommand.Execute(null);
        await starting;
        Assert.True(main.ShowPrompt);
        Assert.False(connection.ConnectCommand.CanExecute(null));
        Assert.Null(main.CurrentProfile);
        Assert.Contains("cancelado", connection.Status);
        await main.SaveAsync();
        Assert.True(connection.ConnectCommand.CanExecute(null));
        Assert.Single(calls);
    }

    [Fact]
    public async Task RunningGameCanBeStoppedAndReturnsToPlayAfterExit()
    {
        await PrepareAsync();
        game = new FakeRunningGame(alreadyExited: false);

        await connection.ConnectAsync();

        Assert.True(connection.IsGameRunning);
        Assert.Equal("Detener", connection.PlayLabel);
        Assert.Null(connection.Notice);
        await connection.ConnectAsync();
        Assert.Single(calls);

        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(connection.IsGameRunning) && !connection.IsGameRunning)
                exited.TrySetResult();
        };
        connection.ConnectCommand.Execute(null);
        await exited.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(1, game.CloseRequests);
        Assert.Equal("_Jugar", connection.PlayLabel);
        Assert.Null(connection.Notice);
    }

    [Fact]
    public async Task FailureDoesNotExposeProcessDetails()
    {
        await PrepareAsync();
        fail = true;
        await connection.ConnectAsync();
        Assert.DoesNotContain("interno", connection.Status);
        Assert.Contains("No se pudo", connection.Status);
    }

    public bool Allows(LocalProfileName name) => allow;
    public Task<LocalProfileName?> LoadAsync(CancellationToken token)
    {
        LocalProfileName.TryCreate("Prueba", out var name);
        return Task.FromResult<LocalProfileName?>(name);
    }
    Task ILocalProfileStore.SaveAsync(LocalProfileName name, CancellationToken token) => throw new NotSupportedException();

    public Task<CatalogResult> LoadAsync(IProgress<CatalogStage> progress, CancellationToken token) =>
        fail ? throw new InvalidDataException() : Task.FromResult(new CatalogResult(new ServerCatalog(
            removeSelected ? [server with { Id = "sur", Name = "Sur", Port = 25566 }] :
            [server, server with { Id = "sur", Name = "Sur", Port = 25566 }]), CatalogOrigin.Remote));

    public Task<MinecraftInstallation> InstallAsync(IProgress<InstallationProgress> progress, CancellationToken token) =>
        fail ? throw new InvalidDataException() :
        Task.FromResult(new MinecraftInstallation(new("1.21.1", "release", 21), root, "javaw.exe"));

    async Task<IRunningGame> IDirectConnectionService.StartAsync(DirectConnection request, IProgress<InstallationProgress> progress,
        CancellationToken token)
    {
        calls.Add(request);
        if (fail) throw new InvalidOperationException("interno");
        if (block) await Task.Delay(Timeout.Infinite, token);
        return game;
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }
}
