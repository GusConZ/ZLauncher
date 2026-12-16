using System.IO;
using System.Windows;
using GCraft.App.ViewModels;
using GCraft.App.Views;
using GCraft.Core.Profiles;
using GCraft.Infrastructure.Catalog;
using GCraft.Infrastructure.Downloads;
using GCraft.Infrastructure.Instances;
using GCraft.Infrastructure.Profiles;
using GCraft.Minecraft.Installation;
using GCraft.Minecraft.Instances;

namespace GCraft.App;

public partial class App : Application
{
    private readonly CancellationTokenSource lifetime = new();
    private MojangFileSource? source;
    private RemoteServerCatalog? catalogSource;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(local))
        {
            MessageBox.Show("No se encontró la carpeta de datos locales.", "GCraft Launcher");
            Shutdown(1);
            return;
        }

        var dataRoot = Path.Combine(local, "GCraft");
        var store = new JsonLocalProfileStore(dataRoot);
        var instances = new InstanceViewModel(new InstanceManager(new JsonInstanceStore(dataRoot)), lifetime.Token);
        var installation = CreateInstallation();
        var catalog = CreateCatalog(dataRoot);
        var model = new MainWindowViewModel(store, new UnconfiguredPolicy(), lifetime.Token)
        {
            Installation = installation,
            Instances = instances,
            Catalog = catalog
        };
        var window = new MainWindow { DataContext = model };
        var closing = false;
        window.Closing += async (_, args) =>
        {
            if (!installation.IsBusy && !catalog.IsBusy) return;
            args.Cancel = true;
            if (closing) return;
            closing = true;
            window.IsEnabled = false;
            installation.Cancel();
            catalog.Cancel();
            await Task.WhenAll(installation.Running, catalog.Running);
            window.Close();
        };
        window.Show();
        await Task.WhenAll(model.LoadAsync(), instances.LoadAsync(), catalog.RefreshAsync());
    }

    private CatalogViewModel CreateCatalog(string dataRoot)
    {
        var url = Environment.GetEnvironmentVariable("GCRAFT_CATALOG_URL");
        var key = Environment.GetEnvironmentVariable("GCRAFT_CATALOG_PUBLIC_KEY");
        if (string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(key))
            return new CatalogViewModel(null, lifetime.Token);
        try
        {
            catalogSource = new RemoteServerCatalog(dataRoot, url ?? "", key ?? "");
            return new CatalogViewModel(catalogSource, lifetime.Token);
        }
        catch (InvalidDataException)
        {
            return new CatalogViewModel(null, lifetime.Token, invalidConfig: true);
        }
    }

    private InstallationViewModel CreateInstallation()
    {
        try
        {
            var root = IntegrationDirectory.Find();
            source = new MojangFileSource(Path.Combine(root, "objects"));
            return new InstallationViewModel(new Vanilla1211Installer(root, source), lifetime.Token);
        }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or
            IOException or UnauthorizedAccessException)
        {
            return new InstallationViewModel(null, lifetime.Token);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        lifetime.Cancel();
        source?.Dispose();
        catalogSource?.Dispose();
        lifetime.Dispose();
        base.OnExit(e);
    }

    // Aún no se ha definido una fuente de autorización para el entorno.
    private sealed class UnconfiguredPolicy : ILocalProfilePolicy
    {
        public bool Allows(LocalProfileName name) => false;
    }
}
