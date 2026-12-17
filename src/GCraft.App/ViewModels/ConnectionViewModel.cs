using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Windows.Input;
using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;
using GCraft.Core.Profiles;

namespace GCraft.App.ViewModels;

public sealed class ConnectionViewModel : INotifyPropertyChanged
{
    private readonly MainWindowViewModel main;
    private readonly IDirectConnectionService? service;
    private readonly CancellationToken lifetime;
    private readonly ActionCommand connect;
    private readonly ActionCommand cancel;
    private CancellationTokenSource? operation;
    private IRunningGame? game;
    private bool refreshingCatalog;
    private bool creatingInstance;
    private bool installing;
    private string? message;

    public ConnectionViewModel(MainWindowViewModel main, IDirectConnectionService? service, CancellationToken lifetime)
    {
        this.main = main;
        this.service = service;
        this.lifetime = lifetime;
        connect = new ActionCommand(() => IsGameRunning || CanStart(Request), PlayOrStop);
        cancel = new ActionCommand(() => operation is { IsCancellationRequested: false }, Cancel);
        main.PropertyChanged += InputChanged;
        if (main.Catalog is { } catalog) catalog.PropertyChanged += InputChanged;
        if (main.Instances is { } instances) instances.PropertyChanged += InputChanged;
        if (main.Installation is { } installation) installation.PropertyChanged += InputChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public ICommand ConnectCommand => connect;
    public ICommand CancelCommand => cancel;
    public bool IsBusy => operation is not null;
    public bool IsGameRunning => game is not null;
    public string PlayLabel => IsBusy ? "En ejecución" : IsGameRunning ? "Detener" : "_Jugar";
    public bool CanManage => !IsBusy;
    public Task Running { get; private set; } = Task.CompletedTask;
    public string? Notice => IsBusy ? null : message ??
        (!IsGameRunning && main.Catalog?.Selected is not null && !CanStart(Request) ? Status : null);

    private DirectConnection Request => main.UseArkeology
        ? DirectConnection.ForArkeology(main.Catalog?.Current, main.Catalog?.Selected,
            main.Instances?.Active, main.Installation?.Verified, main.CurrentProfile)
        : new(main.Catalog?.Current, main.Catalog?.Selected, main.Instances?.Active,
            main.Installation?.Verified, main.CurrentProfile);

    private bool CanStart(DirectConnection request)
    {
        if (IsBusy || IsGameRunning || lifetime.IsCancellationRequested || service is null ||
            main.Catalog?.RefreshCommand.CanExecute(null) != true) return false;
        if (request.Requirement == ConnectionRequirement.RefreshCatalog &&
            request.Server is { } server && !server.IsExample() && request.Profile is not null)
            return !request.IsArkeology || (server.Id == ArkeologyProfile.ServerId && server.Pack is not null);
        return CanPrepare(request);
    }

    private bool CanPrepare(DirectConnection request)
    {
        if (request.Requirement == ConnectionRequirement.Ready) return true;
        if (request.Server?.Pack is null || request.Profile is null ||
            (request.Installation is null && main.Installation?.InstallCommand.CanExecute(null) != true)) return false;
        return request.Requirement == ConnectionRequirement.VerifiedInstallation ||
            request.Requirement == ConnectionRequirement.ActiveInstance && main.Instances?.CanPrepareForPlay == true;
    }

    public string Status => message ?? (Request.Requirement switch
    {
        ConnectionRequirement.SelectServer => "Selecciona un servidor.",
        ConnectionRequirement.RefreshCatalog => "Actualiza el catálogo en línea antes de jugar.",
        ConnectionRequirement.ExampleServer => "Servidor ficticio. La conexión está desactivada.",
        ConnectionRequirement.CompatibleVersion => "Se requiere Minecraft 1.21.1 con Java 21 en una instancia compatible.",
        ConnectionRequirement.ActiveInstance when main.Catalog?.Selected?.Pack is not null =>
            main.Instances?.CanPrepareForPlay == true
                ? "Al jugar se preparará la instancia."
                : main.Instances?.Status ?? "No se pudo preparar la instancia.",
        ConnectionRequirement.ActiveInstance => "No hay una instancia activa para este servidor.",
        ConnectionRequirement.VerifiedInstallation when main.Catalog?.Selected?.Pack is not null =>
            "Al jugar se verificará o instalará Minecraft con Java 21.",
        ConnectionRequirement.VerifiedInstallation => "Instala o verifica Minecraft y Java.",
        ConnectionRequirement.AuthorizedProfile => "Se requiere un perfil autorizado para iniciar Minecraft.",
        _ => service is null ? "Inicio no disponible." : $"Instancia activa: {main.Instances?.Active?.Name}"
    });

    public Task ConnectAsync()
    {
        var request = Request;
        if (service is null || !CanStart(request)) return Task.CompletedTask;
        return Running = RunAsync(service, request);
    }

    private void PlayOrStop()
    {
        if (game is not { } running)
        {
            _ = ConnectAsync();
            return;
        }

        try
        {
            message = running.RequestClose() ? null : "Minecraft aún no admite el cierre. Intenta de nuevo en unos segundos.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            message = "No se pudo cerrar Minecraft desde ZL.";
        }
        Notify();
    }

    private async Task RunAsync(IDirectConnectionService launcher, DirectConnection request)
    {
        using var current = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        operation = current;
        message = "Actualizando el catálogo…";
        Notify();
        var progress = new InstallationViewModel.UiProgress(p =>
        {
            if (operation != current || current.IsCancellationRequested || p.TotalFiles <= 0) return;
            message = $"{p.Stage ?? "Verificando archivos"}… {p.CompletedFiles} de {p.TotalFiles}";
            if (p.BytesPerSecond > 0 && p.Bytes < p.TotalBytes)
            {
                var seconds = Math.Ceiling((p.TotalBytes - p.Bytes) / p.BytesPerSecond);
                var speed = p.BytesPerSecond >= 1048576
                    ? $"{p.BytesPerSecond / 1048576:N1} MiB/s" : $"{p.BytesPerSecond / 1024:N1} KiB/s";
                message += $" · {speed} · ~{seconds:N0} s restantes";
            }
            Changed(nameof(Status));
        });
        try
        {
            var catalog = main.Catalog!;
            refreshingCatalog = true;
            await catalog.RefreshAsync(current.Token);
            refreshingCatalog = false;
            current.Token.ThrowIfCancellationRequested();
            if (catalog.Current?.Origin is not (CatalogOrigin.Remote or CatalogOrigin.RemoteWithoutCache))
            {
                message = "No se pudo verificar el catálogo en línea. Vuelve a intentar.";
                return;
            }

            var updated = Request;
            if (updated.Server?.Id != request.Server?.Id)
            {
                message = "El servidor seleccionado ya no está disponible en el catálogo actualizado.";
                return;
            }
            request = updated;
            if (!CanPrepare(request))
            {
                message = "El servidor actualizado no se puede preparar con el perfil o la instalación actual.";
                return;
            }
            message = "Verificando la instalación…";
            Changed(nameof(Status));
            if (request.Server is { Pack: not null } server)
            {
                if (request.Instance?.ServerId != server.Id && main.Instances is { } instances)
                {
                    creatingInstance = true;
                    message = "Preparando la instancia del modpack…";
                    Changed(nameof(Status));
                    await instances.PrepareForPlayAsync(server, current.Token);
                    creatingInstance = false;
                    current.Token.ThrowIfCancellationRequested();
                    if (instances.Active is null)
                    {
                        message = instances.Status;
                        return;
                    }
                    request = request with { Instance = instances.Active };
                }
                if (request.Installation is null && main.Installation is { } installation)
                {
                    installing = true;
                    message = "Preparando Minecraft y Java…";
                    Changed(nameof(Status));
                    await installation.InstallAsync();
                    installing = false;
                    current.Token.ThrowIfCancellationRequested();
                    if (installation.Verified is null)
                    {
                        message = installation.Status;
                        return;
                    }
                    request = request with { Installation = installation.Verified };
                }
                if (request.Requirement != ConnectionRequirement.Ready ||
                    request.Instance != main.Instances?.Active || request.Installation != main.Installation?.Verified ||
                    !ReferenceEquals(request.Profile?.Name, main.CurrentProfile?.Name))
                    throw new InvalidOperationException();
            }
            current.Token.ThrowIfCancellationRequested();
            game = await launcher.StartAsync(request, progress, current.Token);
            message = null;
        }
        catch (OperationCanceledException) when (current.IsCancellationRequested)
        {
            message = "Inicio cancelado.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TimeoutException or OperationCanceledException)
        {
            message = "Descarga interrumpida. Revisa la conexión y vuelve a intentarlo.";
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            message = "No se pudo preparar el juego. Revisa la instancia, el cargador y el paquete de mods.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or ArgumentException)
        {
            message = "No se pudo iniciar Minecraft. Revisa la autorización, la sesión y la instancia activa.";
        }
        finally
        {
            installing = creatingInstance = refreshingCatalog = false;
            operation = null;
            Notify();
        }
        if (game is { } launched) _ = ObserveExitAsync(launched);
    }

    private async Task ObserveExitAsync(IRunningGame launched)
    {
        try
        {
            await launched.WaitForExitAsync(lifetime);
            message = null;
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            message = "No se pudo comprobar si Minecraft sigue abierto.";
        }
        finally
        {
            game = null;
            launched.Dispose();
            Notify();
        }
    }

    public void Cancel()
    {
        if (operation is not { IsCancellationRequested: false } current) return;
        current.Cancel();
        if (installing) main.Installation?.Cancel();
        cancel.Refresh();
    }

    private void InputChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (sender == main.Catalog) main.Arkeology?.Bind(main.Catalog?.Current);
        if (refreshingCatalog && sender == main.Catalog) return;
        if ((creatingInstance && sender == main.Instances) || (installing && sender == main.Installation)) return;
        if (IsBusy) Cancel();
        else message = null;
        Notify();
    }

    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void Notify()
    {
        Changed(nameof(Status));
        Changed(nameof(Notice));
        Changed(nameof(IsBusy));
        Changed(nameof(IsGameRunning));
        Changed(nameof(PlayLabel));
        Changed(nameof(CanManage));
        connect.Refresh();
        cancel.Refresh();
    }
}
