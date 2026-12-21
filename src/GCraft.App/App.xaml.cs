using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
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
        await CheckLauncherUpdateAsync();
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
            Catalog = catalog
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
        await loading;
    }

    private async Task CheckLauncherUpdateAsync()
    {
        var metadata = typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToArray();
        var publicKey = metadata.SingleOrDefault(attribute => attribute.Key == "ZL.UpdatePublicKey")?.Value;
        var repository = metadata.SingleOrDefault(attribute => attribute.Key == "ZL.UpdateRepository")?.Value;
        var updater = VelopackLauncherUpdater.TryCreate(Environment.GetEnvironmentVariable("ZL_UPDATE_FEED"),
            publicKey, repository);
        if (updater is null) return;

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        var label = new TextBlock { Text = "Buscando actualizaciones…", Margin = new Thickness(0, 0, 0, 10) };
        var bar = new ProgressBar { IsIndeterminate = true, Height = 6, Maximum = 100 };
        var skip = new Button { Content = "Omitir", HorizontalAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 14, 0, 0) };
        skip.Click += (_, _) => cancellation.Cancel();
        var content = new StackPanel { Margin = new Thickness(18) };
        content.Children.Add(label);
        content.Children.Add(bar);
        content.Children.Add(skip);
        var window = new Window
        {
            Title = "Actualización de ZL", Width = 340, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, ResizeMode = ResizeMode.NoResize,
            Content = content
        };
        var completed = false;
        window.Closing += (_, args) =>
        {
            if (completed) return;
            args.Cancel = true;
            cancellation.Cancel();
        };
        var previousShutdownMode = ShutdownMode;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            window.Show();
            var progress = new Progress<int>(value =>
            {
                if (completed) return;
                bar.IsIndeterminate = false;
                bar.Value = value;
                label.Text = $"Preparando actualización… {value}%";
            });
            await Task.Run(() => updater.ApplyIfAvailableAsync(progress, cancellation.Token), cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or
            OperationCanceledException or HttpRequestException or CryptographicException or JsonException or FormatException or
            ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or
            Velopack.Exceptions.AcquireLockFailedException or Velopack.Exceptions.ChecksumFailedException or
            Velopack.Exceptions.NotInstalledException)
        {
            MessageBox.Show(window, "No se pudo verificar o preparar la actualización. Se abrirá la versión instalada.",
                "ZL", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally
        {
            completed = true;
            window.Close();
            ShutdownMode = previousShutdownMode;
        }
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
            return new CatalogViewModel(catalogSource, lifetime.Token);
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
