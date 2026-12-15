using System.IO;
using System.Windows;
using GCraft.App.ViewModels;
using GCraft.App.Views;
using GCraft.Core.Profiles;
using GCraft.Infrastructure.Profiles;

namespace GCraft.App;

public partial class App : Application
{
    private readonly CancellationTokenSource lifetime = new();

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

        var store = new JsonLocalProfileStore(Path.Combine(local, "GCraft"));
        var model = new MainWindowViewModel(store, new UnconfiguredPolicy(), lifetime.Token);
        var window = new MainWindow { DataContext = model };
        window.Show();
        await model.LoadAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        lifetime.Cancel();
        lifetime.Dispose();
        base.OnExit(e);
    }

    // Aún no se ha definido una fuente de autorización para el entorno.
    private sealed class UnconfiguredPolicy : ILocalProfilePolicy
    {
        public bool Allows(LocalProfileName name) => false;
    }
}
