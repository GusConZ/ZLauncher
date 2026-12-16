using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using GCraft.Core.Profiles;

namespace GCraft.App.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly ILocalProfileStore store;
    private readonly ILocalProfilePolicy policy;
    private readonly CancellationToken lifetime;
    private readonly SaveNameCommand saveCommand;
    private LocalProfileName? saved;
    private string name = "";
    private string? error;
    private bool busy;

    public MainWindowViewModel(ILocalProfileStore store, ILocalProfilePolicy policy, CancellationToken lifetime)
    {
        this.store = store;
        this.policy = policy;
        this.lifetime = lifetime;
        saveCommand = new SaveNameCommand(this);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public string Title => "GCraft Launcher";
    public InstallationViewModel? Installation { get; init; }
    public InstanceViewModel? Instances { get; init; }
    public CatalogViewModel? Catalog { get; init; }
    public ICommand SaveCommand => saveCommand;
    public bool CanEdit => !busy && !lifetime.IsCancellationRequested;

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

    public LocalProfile? CurrentProfile => CanEdit && error is null && saved is not null && saved.Value == name
        ? LocalProfile.CreateIfAllowed(saved, policy)
        : null;

    public string Status
    {
        get
        {
            if (busy) return "Procesando el perfil…";
            if (error is not null) return error;
            if (name.Length == 0) return "Escribe un nombre para guardarlo en este equipo.";
            if (!LocalProfileName.TryCreate(name, out _)) return "Revisa la longitud y los caracteres del nombre.";
            if (saved?.Value != name) return "Hay cambios sin guardar.";
            return CurrentProfile is null
                ? "Nombre guardado. El uso de perfiles locales requiere autorización en este entorno."
                : "Nombre guardado. Perfil local autorizado en este entorno.";
        }
    }

    public Task LoadAsync() => CanEdit ? UpdateAsync(null) : Task.CompletedTask;

    private LocalProfileName? PendingName =>
        CanEdit && name != saved?.Value && LocalProfileName.TryCreate(name, out var candidate)
            ? candidate
            : null;

    public Task SaveAsync() => PendingName is { } candidate ? UpdateAsync(candidate) : Task.CompletedTask;

    private async Task UpdateAsync(LocalProfileName? candidate)
    {
        busy = true;
        error = null;
        Refresh();
        try
        {
            if (candidate is null)
            {
                saved = await Task.Run(() => store.LoadAsync(lifetime), lifetime);
                name = saved?.Value ?? "";
            }
            else
            {
                await Task.Run(() => store.SaveAsync(candidate, lifetime), lifetime);
                saved = candidate;
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            // La ventana se está cerrando.
        }
        catch (InvalidDataException)
        {
            error = "El archivo de perfil es incompatible o está dañado. Se conservó sin cambios.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = "No se pudo acceder al perfil. Revisa los permisos de la carpeta de configuración.";
        }
        finally
        {
            busy = false;
            Refresh();
        }
    }

    private void Refresh()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        saveCommand.Refresh();
    }

    private sealed class SaveNameCommand(MainWindowViewModel model) : ICommand
    {
        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => model.PendingName is not null;
        public async void Execute(object? parameter) => await model.SaveAsync();
        public void Refresh() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
