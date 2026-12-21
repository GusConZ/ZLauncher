using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Windows.Input;
using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;

namespace GCraft.App.ViewModels;

public sealed class InstallationViewModel : INotifyPropertyChanged
{
    private readonly IVanillaInstaller? installer;
    private readonly CancellationToken lifetime;
    private readonly ActionCommand install;
    private readonly ActionCommand cancel;
    private CancellationTokenSource? operation;
    private InstallationProgress? progress;

    public InstallationViewModel(IVanillaInstaller? installer, CancellationToken lifetime)
    {
        this.installer = installer;
        this.lifetime = lifetime;
        install = new ActionCommand(() => installer is not null && !IsBusy && !lifetime.IsCancellationRequested,
            () => _ = InstallAsync());
        cancel = new ActionCommand(() => operation is { IsCancellationRequested: false }, Cancel);
        Status = installer is null ? "Instalación no disponible." : "Listo para instalar";
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public ICommand InstallCommand => install;
    public MinecraftInstallation? Verified { get; private set; }
    public ICommand CancelCommand => cancel;
    public bool IsBusy => operation is not null;
    public bool IsIndeterminate => IsBusy && progress is not { TotalBytes: > 0 };
    public string Status { get; private set; }
    public string ButtonText { get; private set; } = "Instalar";
    public double Percent => progress is { TotalBytes: > 0 } p ? 100d * p.Bytes / p.TotalBytes : 0;
    public string Details => progress is { TotalBytes: > 0 } p
        ? $"{p.Bytes / 1048576d:N1} / {p.TotalBytes / 1048576d:N1} MiB   ·   {p.CompletedFiles:N0} / {p.TotalFiles:N0} archivos"
        : "";
    public Task Running { get; private set; } = Task.CompletedTask;

    public Task InstallAsync(string version = MinecraftCompatibility.DefaultVersion)
    {
        if (installer is null || !install.CanExecute(null)) return Task.CompletedTask;
        return Running = RunAsync((progress, token) => installer.InstallAsync(version, progress, token));
    }

    public Task InstallAsync(CatalogServer server, IProgress<InstallationProgress>? playProgress = null)
    {
        if (installer is null || !install.CanExecute(null)) return Task.CompletedTask;
        return Running = RunAsync((progress, token) => installer.InstallAsync(server, progress, token), playProgress);
    }

    private async Task RunAsync(Func<IProgress<InstallationProgress>, CancellationToken, Task<MinecraftInstallation>> prepare,
        IProgress<InstallationProgress>? playProgress = null)
    {
        using var current = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        operation = current;
        Verified = null;
        progress = null;
        Status = "Validando los manifiestos oficiales…";
        Refresh();
        var reporter = new UiProgress(value =>
        {
            if (operation != current || current.IsCancellationRequested) return;
            progress = value;
            Status = value.TotalBytes == 0 ? "Validando los manifiestos oficiales…" :
                value.Verifying ? "Verificando la instalación…" : "Descargando Minecraft y Java…";
            Changed();
            playProgress?.Report(value);
        });
        try
        {
            var result = await prepare(reporter, current.Token);
            current.Token.ThrowIfCancellationRequested();
            Verified = result;
            progress = reporter.Latest;
            Status = $"Minecraft {result.Version.Id} y Java {result.Version.JavaMajorVersion} verificados";
            ButtonText = "Verificar de nuevo";
        }
        catch (OperationCanceledException) when (current.IsCancellationRequested)
        {
            Status = "Instalación cancelada";
            progress = null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TimeoutException or OperationCanceledException)
        {
            Status = "Descarga interrumpida. Comprueba la conexión y vuelve a intentarlo.";
        }
        catch (InvalidDataException)
        {
            Status = "Los archivos no superaron la verificación. Se conservó la instalación anterior.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = "No se pudo acceder a la carpeta de prueba. Revisa los permisos y el espacio disponible.";
        }
        finally
        {
            operation = null;
            Refresh();
        }
    }

    public void Cancel()
    {
        if (operation is not { IsCancellationRequested: false } current) return;
        Status = "Cancelando la instalación…";
        current.Cancel();
        Refresh();
    }

    private void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    // Limitar la frecuencia de mensajes al Dispatcher en descargas y lecturas de caché.
    internal sealed class UiProgress(Action<InstallationProgress> update) : IProgress<InstallationProgress>
    {
        private readonly SynchronizationContext? context = SynchronizationContext.Current;
        private long nextUpdate;
        public InstallationProgress? Latest { get; private set; }

        public void Report(InstallationProgress value)
        {
            Latest = value;
            var now = Environment.TickCount64;
            if (value.TotalBytes > 0 && value.CompletedFiles < value.TotalFiles && now < nextUpdate) return;
            nextUpdate = now + 100;
            // Sin Dispatcher, encolar en el pool permitiría sobrescribir el resultado final.
            if (context is null || context == SynchronizationContext.Current)
                update(value);
            else
                context.Post(_ => update(value), null);
        }
    }

    private void Refresh()
    {
        Changed();
        install.Refresh();
        cancel.Refresh();
    }
}
