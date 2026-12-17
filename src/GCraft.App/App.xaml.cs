using System.IO;
using System.Windows;
using GCraft.App.ViewModels;
using GCraft.App.Views;
using GCraft.Core.Profiles;
using GCraft.Infrastructure;
using GCraft.Infrastructure.Catalog;
using GCraft.Infrastructure.Downloads;
using GCraft.Infrastructure.Instances;
using GCraft.Infrastructure.Profiles;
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
        var installer = new Vanilla1211Installer(dataRoot, source);
        var installation = new InstallationViewModel(installer, lifetime.Token);
        var catalog = CreateCatalog(dataRoot);
        var arkeology = new ArkeologyProfile();
        var accounts = PlayerAccounts.Create(showMicrosoft: false, clientId: null, local: new ArkeologySessions(arkeology));
        var service = new DirectConnectionService(manager, installer, accounts, accounts, packSource);
        var model = new MainWindowViewModel(store, accounts, lifetime.Token, service)
        {
            Arkeology = arkeology,
            Installation = installation,
            Instances = instances,
            Catalog = catalog
        };
        var connection = model.Connection;
        var window = new MainWindow { DataContext = model };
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
            arkeology.Select(null);
            accounts.SignOut();
        };
        var loading = model.LoadAsync();
        window.Show();
        await loading;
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
