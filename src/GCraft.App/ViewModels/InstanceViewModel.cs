using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using GCraft.Core.Instances;

namespace GCraft.App.ViewModels;

public sealed class InstanceViewModel : INotifyPropertyChanged
{
    private readonly IInstanceManager manager;
    private readonly CancellationToken lifetime;
    private readonly InstanceCommand create;
    private readonly InstanceCommand select;
    private InstanceState state = new([], null);
    private GameInstance? selected;
    private string name = "";
    private string? error;
    private bool busy;

    public InstanceViewModel(IInstanceManager manager, CancellationToken lifetime)
    {
        this.manager = manager;
        this.lifetime = lifetime;
        create = new InstanceCommand(() => CanEdit && GameInstance.IsValidName(name) && !Duplicate, CreateAsync);
        select = new InstanceCommand(() => CanEdit && selected is not null && selected.Id != state.ActiveId, SelectAsync);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public ICommand CreateCommand => create;
    public ICommand SelectCommand => select;
    public IReadOnlyList<GameInstance> Items => state.Items;
    public GameInstance? Active => CanEdit && error is null ? state.Active : null;
    public bool CanEdit => !busy && !lifetime.IsCancellationRequested;
    public bool CanCreateDefault => CanEdit && error is null && state is { Items.Count: 0, Skipped: 0 };
    private bool Duplicate => Items.Any(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));

    public string NewName
    {
        get => name;
        set
        {
            if (!CanEdit || name == value) return;
            name = value;
            error = null;
            Changed(nameof(NewName));
            Refresh();
        }
    }

    public GameInstance? Selected
    {
        get => selected;
        set
        {
            if (!CanEdit || selected == value) return;
            selected = value;
            error = null;
            Changed(nameof(Selected));
            Refresh();
        }
    }

    public string Status
    {
        get
        {
            if (busy) return "Actualizando instancias…";
            if (error is not null) return error;
            if (Duplicate) return "Ya existe una instancia con ese nombre.";
            if (name.Length > 0 && !GameInstance.IsValidName(name))
                return "Usa hasta 48 letras, números, espacios interiores o guiones.";
            var text = state.Active is { } active
                ? $"Activa: {active.Name} · Minecraft {active.MinecraftVersion}"
                : "Crea una instancia o selecciona una existente.";
            return state.Skipped == 0 ? text : $"{text} · Instancias omitidas por errores: {state.Skipped}";
        }
    }

    public Task LoadAsync() => UpdateAsync(() => manager.LoadAsync(lifetime));

    internal Task CreateDefaultAsync(string instanceName, CancellationToken token) => CanCreateDefault
        ? UpdateAsync(() => manager.CreateAsync(instanceName, token), operation: token)
        : Task.CompletedTask;

    public Task CreateAsync() => create.CanExecute(null)
        ? UpdateAsync(() => manager.CreateAsync(name, lifetime), clearName: true)
        : Task.CompletedTask;

    public Task SelectAsync() => select.CanExecute(null) && selected is { } item
        ? UpdateAsync(() => manager.SelectAsync(item.Id, lifetime))
        : Task.CompletedTask;

    private async Task UpdateAsync(Func<Task<InstanceState>> update, bool clearName = false,
        CancellationToken operation = default)
    {
        if (!CanEdit) return;
        busy = true;
        error = null;
        Refresh();
        try
        {
            state = await update();
            selected = state.Active;
            if (clearName) name = "";
            Changed(nameof(Items));
            Changed(nameof(Selected));
            Changed(nameof(NewName));
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested || operation.IsCancellationRequested) { }
        catch (InvalidOperationException)
        {
            error = "Nombre duplicado o instancia no disponible para esta versión.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            error = "No se pudo actualizar la instancia. Revisa su carpeta y sus metadatos.";
        }
        finally
        {
            busy = false;
            Refresh();
        }
    }

    private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));

    private void Refresh()
    {
        Changed(nameof(Status));
        Changed(nameof(CanEdit));
        create.Refresh();
        select.Refresh();
    }

    private sealed class InstanceCommand(Func<bool> enabled, Func<Task> execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => enabled();
        public async void Execute(object? parameter)
        {
            if (enabled()) await execute();
        }
        public void Refresh() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
