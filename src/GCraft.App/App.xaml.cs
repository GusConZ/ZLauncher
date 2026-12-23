using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using GCraft.App.ViewModels;
using GCraft.App.Views;
using GCraft.Core.Profiles;
using GCraft.Infrastructure;
using GCraft.Infrastructure.Catalog;
using GCraft.Infrastructure.Downloads;
using GCraft.Infrastructure.Instances;
using GCraft.Infrastructure.Profiles;
using GCraft.Infrastructure.Updates;
using GCraft.Minecraft.Installation;
using GCraft.Minecraft.Instances;
using GCraft.Minecraft.Launch;

namespace GCraft.App;

public partial class App : Application
{
    private readonly CancellationTokenSource lifetime = new();
    private MojangFileSource? source;
    private readonly PackFileSource packSource = new();
    private RemoteServerCatalog? catalogSource;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(local))
        {
            MessageBox.Show("No se encontró la carpeta de datos locales.", "ZL");
            Shutdown(1);
            return;
        }

        string dataRoot;
        try { dataRoot = await Task.Run(() => LauncherDataDirectory.Prepare(local), lifetime.Token); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            MessageBox.Show("No se pudo preparar la carpeta .zlauncher. Cierra el juego y cualquier otra ventana de ZL y vuelve a intentar.", "ZL");
            Shutdown(1);
            return;
        }
        var store = new JsonLocalProfileStore(dataRoot);
        var manager = new InstanceManager(new JsonInstanceStore(dataRoot));
        var instances = new InstanceViewModel(manager, lifetime.Token);
        source = new MojangFileSource(Path.Combine(dataRoot, "objects"));
        var profiles = new SignedRuntimeFiles(packSource, RemoteServerCatalog.PublisherKey);
        var installer = new Vanilla1211Installer(dataRoot, source, profiles);
        var installation = new InstallationViewModel(installer, lifetime.Token);
        var catalog = CreateCatalog(dataRoot);
        var localProfiles = new CatalogLocalProfiles();
        var accounts = PlayerAccounts.Create(showMicrosoft: false, clientId: null, local: new CatalogLocalSessions(localProfiles));
        var service = new DirectConnectionService(manager, installer, accounts, accounts, packSource, profiles);
        var model = new MainWindowViewModel(store, accounts, lifetime.Token, service)
        {
            LocalProfiles = localProfiles,
            Installation = installation,
            Instances = instances,
            Catalog = catalog,
            AternosStartPrompt = new AternosStartPrompt(dataRoot)
        };
        var connection = model.Connection;
        var window = new MainWindow { DataContext = model };
        MainWindow = window;
        var closing = false;
        window.Closing += async (_, args) =>
        {
            if (!installation.IsBusy && !catalog.IsBusy && !connection.IsBusy) return;
            args.Cancel = true;
            if (closing) return;
            closing = true;
            window.IsEnabled = false;
            installation.Cancel();
            catalog.Cancel();
            connection.Cancel();
            await Task.WhenAll(installation.Running, catalog.Running, connection.Running);
            window.Close();
        };
        window.Closed += (_, _) =>
        {
            localProfiles.Select(null);
            accounts.SignOut();
        };
        var loading = model.LoadAsync();
        window.Show();
        await Task.WhenAll(loading, CheckLauncherUpdateAsync(window, model, loading));
    }

    private async Task CheckLauncherUpdateAsync(MainWindow owner, MainWindowViewModel model, Task loading)
    {
        var metadata = typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToArray();
        var publicKey = metadata.SingleOrDefault(attribute => attribute.Key == "ZL.UpdatePublicKey")?.Value;
        var repository = metadata.SingleOrDefault(attribute => attribute.Key == "ZL.UpdateRepository")?.Value;
        var updater = VelopackLauncherUpdater.TryCreate(Environment.GetEnvironmentVariable("ZL_UPDATE_FEED"),
            publicKey, repository);
        if (updater is null) return;

        var token = lifetime.Token;
        UpdateWindow? update = null;
        try
        {
            var progress = new Progress<int>(value => update?.SetProgress(value));
            await Task.Run(() => updater.ApplyIfAvailableAsync(
                ct => Dispatcher.InvokeAsync(() => ShowUpdateAsync(ct)).Task.Unwrap(), progress, token), token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or
            OperationCanceledException or HttpRequestException or CryptographicException or JsonException or FormatException or
            ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or
            Velopack.Exceptions.AcquireLockFailedException or Velopack.Exceptions.ChecksumFailedException or
            Velopack.Exceptions.NotInstalledException)
        {
            if (update?.IsVisible == true)
                MessageBox.Show(update, "No se pudo completar la actualización. Puedes seguir usando la versión instalada.",
                    "ZL", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally
        {
            if (update is not null)
            {
                update.Complete();
                owner.IsEnabled = true;
            }
        }

        async Task ShowUpdateAsync(CancellationToken ct)
        {
            await loading.WaitAsync(ct);
            await WhenIdleAsync(model, () =>
            {
                update = new UpdateWindow { Owner = owner };
                owner.IsEnabled = false;
                update.Show();
            }, ct);
        }
    }

    private static async Task WhenIdleAsync(MainWindowViewModel model, Action start, CancellationToken token)
    {
        var connection = model.Connection;
        var catalog = model.Catalog!;
        var installation = model.Installation!;
        while (Busy())
        {
            var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            model.PropertyChanged += OnChanged;
            connection.PropertyChanged += OnChanged;
            catalog.PropertyChanged += OnChanged;
            installation.PropertyChanged += OnChanged;
            try { await idle.Task.WaitAsync(token); }
            finally
            {
                model.PropertyChanged -= OnChanged;
                connection.PropertyChanged -= OnChanged;
                catalog.PropertyChanged -= OnChanged;
                installation.PropertyChanged -= OnChanged;
            }

            void OnChanged(object? sender, PropertyChangedEventArgs args)
            {
                if (!Busy()) idle.TrySetResult();
            }
        }

        token.ThrowIfCancellationRequested();
        start();

        bool Busy() => model.IsProfileBusy || connection.IsBusy || connection.IsGameRunning ||
            catalog.IsBusy || installation.IsBusy;
    }

    private CatalogViewModel CreateCatalog(string dataRoot)
    {
        var url = Environment.GetEnvironmentVariable("GCRAFT_CATALOG_URL");
        var key = Environment.GetEnvironmentVariable("GCRAFT_CATALOG_PUBLIC_KEY");
        if (string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(key))
        {
            url = RemoteServerCatalog.DefaultUrl;
            key = RemoteServerCatalog.PublisherKey;
        }
        try
        {
            if (key != RemoteServerCatalog.PublisherKey)
                throw new InvalidDataException("Clave de editor no reconocida.");
            catalogSource = new RemoteServerCatalog(dataRoot, url ?? "", key);
            return new CatalogViewModel(catalogSource, lifetime.Token, statusSource: new MinecraftServerStatusSource());
        }
        catch (InvalidDataException)
        {
            return new CatalogViewModel(null, lifetime.Token, invalidConfig: true);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        lifetime.Cancel();
        source?.Dispose();
        packSource.Dispose();
        catalogSource?.Dispose();
        lifetime.Dispose();
        base.OnExit(e);
    }
}
