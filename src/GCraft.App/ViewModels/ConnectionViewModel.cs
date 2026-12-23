using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Windows.Input;
using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;

namespace GCraft.App.ViewModels;

public sealed class ConnectionViewModel : INotifyPropertyChanged
{
    private readonly MainWindowViewModel main;
    private readonly IDirectConnectionService? service;
    private readonly CancellationToken lifetime;
    private readonly ActionCommand connect;
    private readonly ActionCommand playWithoutJoining;
    private readonly ActionCommand cancel;
    private CancellationTokenSource? operation;
    private IRunningGame? game;
    private bool refreshingCatalog;
    private bool creatingInstance;
    private bool installing;
    private string? message;
    private ServerAvailability? playAvailability;

    public ConnectionViewModel(MainWindowViewModel main, IDirectConnectionService? service, CancellationToken lifetime)
    {
        this.main = main;
        this.service = service;
        this.lifetime = lifetime;
        connect = new ActionCommand(() => IsGameRunning || CanStart(Request), PlayOrStop);
        playWithoutJoining = new ActionCommand(() => ShowPlayWithoutJoining && CanStart(Request),
            () => _ = PlayWithoutJoiningAsync());
        cancel = new ActionCommand(() => operation is { IsCancellationRequested: false }, Cancel);
        main.PropertyChanged += InputChanged;
        if (main.Catalog is { } catalog) catalog.PropertyChanged += InputChanged;
        if (main.Instances is { } instances) instances.PropertyChanged += InputChanged;
        if (main.Installation is { } installation) installation.PropertyChanged += InputChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public ICommand ConnectCommand => connect;
    public ICommand PlayWithoutJoiningCommand => playWithoutJoining;
    public ICommand CancelCommand => cancel;
    public bool IsBusy => operation is not null;
    public bool IsGameRunning => game is not null;
    public string PlayLabel => IsBusy ? "En ejecución" : IsGameRunning ? "Detener" :
        ShouldOfferAternosStart ? "Encender servidor" : playAvailability is null ? "_Jugar" : "Reintentar";
    public bool CanManage => !IsBusy;
    public bool ShowPlayWithoutJoining => !IsBusy && !IsGameRunning &&
        main.Catalog?.Selected is not null;
    public int? ProgressPercent { get; private set; }
    public bool IsProgressIndeterminate => ProgressPercent is null;
    public Task Running { get; private set; } = Task.CompletedTask;
    public string? Notice
    {
        get
        {
            if (IsBusy) return null;
            if (message is not null) return message;
            var request = Request;
            return !IsGameRunning && main.Catalog?.Selected is not null &&
                request.Requirement != ConnectionRequirement.RefreshCatalog && !CanStart(request) ? Status : null;
        }
    }

    private DirectConnection Request => main.UsesLocalProfile
        ? DirectConnection.ForLocalProfile(main.Catalog?.Current, main.Catalog?.Selected,
            main.Instances?.Active, main.Installation?.Verified, main.CurrentProfile)
        : new(main.Catalog?.Current, main.Catalog?.Selected, main.Instances?.Active,
            main.Installation?.Verified, main.CurrentProfile);

    private bool CanStart(DirectConnection request)
    {
        if (IsBusy || IsGameRunning || lifetime.IsCancellationRequested || service is null ||
            main.Catalog?.RefreshCommand.CanExecute(null) != true) return false;
        if (request.Requirement == ConnectionRequirement.RefreshCatalog &&
            request.Server is { } server && !server.IsExample() && request.Profile is not null)
            return !request.UsesLocalProfile || server.AcceptsLocalProfiles();
        return CanPrepare(request);
    }

    private bool CanPrepare(DirectConnection request)
    {
        if (request.Requirement == ConnectionRequirement.Ready) return true;
        if (request.Server?.Pack is null || request.Profile is null ||
            (NeedsInstallation(request, request.Server) &&
                main.Installation?.InstallCommand.CanExecute(null) != true)) return false;
        return request.Requirement == ConnectionRequirement.VerifiedInstallation ||
            request.Requirement == ConnectionRequirement.ActiveInstance && main.Instances?.CanPrepareForPlay == true;
    }

    private static bool NeedsInstallation(DirectConnection request, CatalogServer server) =>
        request.Installation?.Version.Id != server.MinecraftVersion ||
        request.Installation?.RuntimeProfileUrl != server.Pack?.RuntimeProfiles?.Installation;

    public string Status => message ?? (Request.Requirement switch
    {
        ConnectionRequirement.SelectServer => "Selecciona un servidor.",
        ConnectionRequirement.RefreshCatalog => "Actualiza el catálogo en línea antes de jugar.",
        ConnectionRequirement.ExampleServer => "Servidor ficticio. La conexión está desactivada.",
        ConnectionRequirement.LocalProfilesNotAllowed => "Este servidor no admite perfiles locales.",
        ConnectionRequirement.CompatibleVersion => "La versión seleccionada requiere una instancia compatible.",
        ConnectionRequirement.ActiveInstance when main.Catalog?.Selected?.Pack is not null =>
            main.Instances?.CanPrepareForPlay == true
                ? "Al jugar se preparará la instancia."
                : main.Instances?.Status ?? "No se pudo preparar la instancia.",
        ConnectionRequirement.ActiveInstance => "No hay una instancia activa para este servidor.",
        ConnectionRequirement.VerifiedInstallation when main.Catalog?.Selected?.Pack is not null =>
            "Al jugar se verificará o instalará Minecraft con el Java requerido.",
        ConnectionRequirement.VerifiedInstallation => "Instala o verifica Minecraft y Java.",
        ConnectionRequirement.AuthorizedProfile => "Se requiere un perfil autorizado para iniciar Minecraft.",
        _ => service is null ? "Inicio no disponible." : $"Instancia activa: {main.Instances?.Active?.Name}"
    });

    public Task ConnectAsync()
    {
        var request = Request;
        if (service is null || !CanStart(request)) return Task.CompletedTask;
        return Running = RunAsync(service, request, ShouldOfferAternosStart);
    }

    public Task PlayWithoutJoiningAsync()
    {
        var request = Request;
        if (service is null || !ShowPlayWithoutJoining || !CanStart(request)) return Task.CompletedTask;
        return Running = RunAsync(service, request, startRequested: false, joinServer: false);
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

    private bool ShouldOfferAternosStart => playAvailability == ServerAvailability.Offline &&
        main.AternosStartPrompt is not null && IsAternos(main.Catalog?.Selected);

    private static bool IsAternos(CatalogServer? server) =>
        server?.Host.EndsWith(".aternos.me", StringComparison.OrdinalIgnoreCase) == true;

    private async Task RunAsync(IDirectConnectionService launcher, DirectConnection request, bool startRequested,
        bool joinServer = true)
    {
        using var current = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        operation = current;
        playAvailability = null;
        message = "Actualizando…";
        Notify();
        var progress = new InstallationViewModel.UiProgress(p =>
        {
            if (operation != current || current.IsCancellationRequested) return;
            SetStatus(InstallationDisplay.Text(p), InstallationDisplay.Percent(p));
        });
        try
        {
            var catalog = main.Catalog!;
            var updated = await RefreshForPlayAsync(catalog, request, current.Token);
            if (updated is null) return;
            startRequested = startRequested && SameEndpoint(request.Server, updated.Server);
            request = updated;
            if (joinServer && request.Server is { } selected &&
                !await WaitForServerAsync(catalog, selected, startRequested, current.Token)) return;
            if (startRequested)
            {
                SetStatus("Actualizando…");
                updated = await RefreshForPlayAsync(catalog, request, current.Token);
                if (updated is null) return;
                if (!SameEndpoint(request.Server, updated.Server))
                {
                    message = "La dirección o versión del servidor cambió. Pulsa Jugar para consultar el destino nuevo.";
                    return;
                }
                request = updated;
            }
            SetStatus("Verificando…");
            if (request.Server is { Pack: not null } server)
            {
                if ((request.Instance?.ServerId != server.Id || request.Instance?.MinecraftVersion != server.MinecraftVersion)
                    && main.Instances is { } instances)
                {
                    creatingInstance = true;
                    SetStatus("Preparando la instalación…");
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
                if (NeedsInstallation(request, server) && main.Installation is { } installation)
                {
                    installing = true;
                    SetStatus("Preparando la instalación…");
                    await installation.InstallAsync(server, progress);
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
            game = await launcher.StartAsync(request with { JoinServer = joinServer }, progress, current.Token);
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
            ProgressPercent = null;
            Notify();
        }
        if (game is { } launched) _ = ObserveExitAsync(launched);
    }

    private async Task<DirectConnection?> RefreshForPlayAsync(CatalogViewModel catalog, DirectConnection request,
        CancellationToken token)
    {
        refreshingCatalog = true;
        try { await catalog.RefreshAsync(token); }
        finally { refreshingCatalog = false; }
        token.ThrowIfCancellationRequested();
        if (catalog.Current?.Origin is not (CatalogOrigin.Remote or CatalogOrigin.RemoteWithoutCache))
        {
            message = "No se pudo verificar el catálogo en línea. Vuelve a intentar.";
            return null;
        }
        var updated = Request;
        if (updated.Server?.Id != request.Server?.Id)
        {
            message = "El servidor seleccionado ya no está disponible en el catálogo actualizado.";
            return null;
        }
        if (CanPrepare(updated)) return updated;
        message = updated.Requirement == ConnectionRequirement.LocalProfilesNotAllowed
            ? "Este servidor no admite perfiles locales."
            : "El servidor actualizado no se puede preparar con el perfil o la instalación actual.";
        return null;
    }

    private static bool SameEndpoint(CatalogServer? first, CatalogServer? second) => first is not null &&
        second is not null && first.Host.Equals(second.Host, StringComparison.OrdinalIgnoreCase) &&
        first.Port == second.Port && first.MinecraftVersion == second.MinecraftVersion;

    private async Task<bool> WaitForServerAsync(CatalogViewModel catalog, CatalogServer server,
        bool startRequested, CancellationToken token)
    {
        SetStatus("Consultando servidor…");
        var status = await catalog.CheckPlayStatusAsync(server, token);
        token.ThrowIfCancellationRequested();
        if (status is null || status.Availability == ServerAvailability.Online) return true;

        playAvailability = status.Availability;
        if (status.Availability != ServerAvailability.Offline || !IsAternos(server) ||
            main.AternosStartPrompt is not { } prompt || !startRequested)
        {
            message = status.Availability == ServerAvailability.Offline
                ? "Servidor desconectado." : "Sin respuesta del servidor.";
            return false;
        }

        SetStatus("Esperando a que el servidor esté en línea…");
        var result = await prompt.WaitAsync(server, ct => ServerStartupMonitor.WaitAsync(
            queryToken => catalog.CheckOnceAsync(server, queryToken), TimeSpan.FromSeconds(6),
            TimeSpan.FromMinutes(10), ct), token);
        token.ThrowIfCancellationRequested();
        if (result == AternosStartResult.Ready)
        {
            playAvailability = null;
            return true;
        }
        if (result == AternosStartResult.TimedOut)
            playAvailability = ServerAvailability.NoResponse;
        message = result == AternosStartResult.TimedOut
            ? "Se agotó la espera del servidor." : "Encendido cancelado.";
        return false;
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
        if (sender == main.Catalog && args.PropertyName == nameof(CatalogViewModel.ServerStatuses)) return;
        if (sender == main.Catalog) main.LocalProfiles?.Bind(main.Catalog?.Current);
        if (refreshingCatalog && sender == main.Catalog) return;
        if ((creatingInstance && sender == main.Instances) || (installing && sender == main.Installation)) return;
        if (IsBusy) Cancel();
        else
        {
            message = null;
            playAvailability = null;
        }
        Notify();
    }

    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void SetStatus(string text, int? percent = null)
    {
        message = text;
        ProgressPercent = percent;
        Changed(nameof(Status));
        Changed(nameof(ProgressPercent));
        Changed(nameof(IsProgressIndeterminate));
    }

    private void Notify()
    {
        Changed(nameof(Status));
        Changed(nameof(Notice));
        Changed(nameof(IsBusy));
        Changed(nameof(ProgressPercent));
        Changed(nameof(IsProgressIndeterminate));
        Changed(nameof(IsGameRunning));
        Changed(nameof(PlayLabel));
        Changed(nameof(CanManage));
        Changed(nameof(ShowPlayWithoutJoining));
        connect.Refresh();
        playWithoutJoining.Refresh();
        cancel.Refresh();
    }
}
