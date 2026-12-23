using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using GCraft.Core.Minecraft;
using GCraft.Core.Profiles;

namespace GCraft.App.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly ILocalProfileStore store;
    private readonly ILocalProfilePolicy policy;
    private readonly CancellationToken lifetime;
    private readonly Lazy<ConnectionViewModel> connection;
    private readonly ActionCommand save, change, microsoft, cancel, temporary;
    private CancellationTokenSource? signIn;
    private LocalProfileName? saved;
    private LocalProfileName? player;
    private string name = "";
    private string? error;
    private string? progress;
    private bool loadingProfile;
    private bool storageFailed;
    private bool initialized;

    public MainWindowViewModel(ILocalProfileStore store, ILocalProfilePolicy policy, CancellationToken lifetime,
        IDirectConnectionService? launcher = null)
    {
        this.store = store;
        this.policy = policy;
        this.lifetime = lifetime;
        save = new(() => PendingName is not null, () => _ = SaveAsync());
        temporary = new(() => storageFailed && PendingName is not null, () => _ = EnterAsync(PendingName!, false));
        change = new(() => HasPlayer && !lifetime.IsCancellationRequested, ChangeProfile);
        microsoft = new(() => CanEdit && ShowMicrosoft, () => _ = SignInAsync());
        cancel = new(() => IsSigningIn, () => signIn?.Cancel());
        connection = new(() => new ConnectionViewModel(this, launcher, lifetime));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public string Title => "ZL";
    public string LauncherVersion { get; } = typeof(MainWindowViewModel).Assembly.GetName().Version?.ToString(3) ?? "";
    public InstallationViewModel? Installation { get; init; }
    public InstanceViewModel? Instances { get; init; }
    public CatalogViewModel? Catalog { get; init; }
    public IAternosStartPrompt? AternosStartPrompt { get; init; }
    public IMicrosoftSignIn? Microsoft { get; init; }
    public CatalogLocalProfiles? LocalProfiles { get; init; }
    public bool UsesLocalProfile => LocalProfiles is not null && !IsOfficial;
    public bool ShowCatalog => !UsesLocalProfile || Catalog?.Configured == true;
    public ConnectionViewModel Connection => connection.Value;
    public ICommand SaveCommand => save;
    public ICommand ContinueWithoutSavingCommand => temporary;
    public ICommand ChangeProfileCommand => change;
    public ICommand MicrosoftCommand => microsoft;
    public ICommand CancelSignInCommand => cancel;
    public bool ShowMicrosoft => Microsoft is not null;
    public bool IsSigningIn => signIn is not null;
    internal bool IsProfileBusy => loadingProfile || progress is not null;
    public bool HasPlayer => player is not null;
    public bool ShowPrompt => !HasPlayer && !loadingProfile;
    public bool CanEdit => ShowPrompt && progress is null && !lifetime.IsCancellationRequested;
    public bool CanContinueWithoutSaving => storageFailed && ShowPrompt;
    public string PlayerName => player?.Value ?? "";
    public string Mode => IsOfficial ? "Microsoft" : "Modo offline";
    public bool IsOfficial { get; private set; }

    public string Name
    {
        get => name;
        set
        {
            if (!CanEdit || value == name) return;
            name = value;
            error = null;
            Refresh();
        }
    }

    public LocalProfile? CurrentProfile => player is not null && !lifetime.IsCancellationRequested
        ? LocalProfile.CreateIfAllowed(player, policy)
        : null;

    public string Status => progress ?? error ?? (name.Length > 0 && !LocalProfileName.TryCreate(name, out _)
        ? "Revisa la longitud y los caracteres del nombre."
        : "");

    public Task LoadAsync() => CanEdit ? UpdateAsync(null) : Task.CompletedTask;
    private LocalProfileName? PendingName => CanEdit && LocalProfileName.TryCreate(name, out var candidate)
        ? candidate : null;
    public Task SaveAsync() => PendingName is { } candidate ? UpdateAsync(candidate) : Task.CompletedTask;

    private async Task UpdateAsync(LocalProfileName? candidate)
    {
        loadingProfile = candidate is null;
        progress = "Preparando el perfil…";
        error = null;
        Refresh();
        try
        {
            if (candidate is null)
            {
                saved = await Task.Run(() => store.LoadAsync(lifetime), lifetime);
                name = saved?.Value ?? "";
            }
            else if (candidate.Value != saved?.Value)
            {
                await Task.Run(() => store.SaveAsync(candidate, lifetime), lifetime);
                saved = candidate;
            }
            storageFailed = false;
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (InvalidDataException)
        {
            error = "El archivo de perfil es incompatible o está dañado. Se conservó sin cambios.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = "No se pudo acceder al perfil. Revisa los permisos de la carpeta de configuración.";
        }
        loadingProfile = false;
        progress = null;
        storageFailed = error is not null;
        if (!storageFailed && !lifetime.IsCancellationRequested && (candidate ?? saved) is { } selected)
            await EnterAsync(selected, false);
        else Refresh();
    }

    public async Task SignInAsync()
    {
        if (!CanEdit || Microsoft is null) return;
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        signIn = attempt;
        error = null;
        progress = "Abriendo el navegador…";
        Refresh();
        var stages = new Progress<SignInStage>(stage =>
        {
            if (signIn != attempt || attempt.IsCancellationRequested) return;
            progress = stage switch
            {
                SignInStage.Xbox => "Verificando Xbox…",
                SignInStage.Ownership => "Verificando la licencia…",
                SignInStage.Profile => "Consultando el perfil de Minecraft…",
                _ => "Continúa en el navegador."
            };
            Refresh();
        });
        LocalProfileName? verified = null;
        try
        {
            var result = await Microsoft.SignInAsync(stages, attempt.Token);
            attempt.Token.ThrowIfCancellationRequested();
            if (!policy.Allows(result)) throw new InvalidOperationException();
            verified = result;
        }
        catch (OperationCanceledException)
        {
            error = "Inicio de sesión cancelado.";
        }
        catch (InvalidOperationException)
        {
            error = "No se pudo verificar la cuenta de Minecraft. Vuelve a intentarlo.";
        }
        finally
        {
            signIn = null;
            progress = null;
        }
        if (verified is not null) await EnterAsync(verified, true);
        else
        {
            Microsoft.SignOut();
            Refresh();
        }
    }

    private async Task EnterAsync(LocalProfileName selected, bool official)
    {
        if (lifetime.IsCancellationRequested) return;
        player = selected;
        IsOfficial = official;
        LocalProfiles?.Select(official ? null : selected);
        error = null;
        Refresh();
        if (initialized) return;
        initialized = true;
        await Task.WhenAll(Instances?.LoadAsync() ?? Task.CompletedTask,
            Catalog?.RefreshAsync() ?? Task.CompletedTask);
    }

    private void ChangeProfile()
    {
        LocalProfiles?.Select(null);
        if (IsOfficial) Microsoft?.SignOut();
        player = null;
        IsOfficial = false;
        Refresh();
    }

    private void Refresh()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        save.Refresh();
        temporary.Refresh();
        change.Refresh();
        microsoft.Refresh();
        cancel.Refresh();
    }
}
