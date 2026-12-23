using System.ComponentModel;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Input;
using GCraft.Core.Catalog;

namespace GCraft.Publisher;

internal sealed class PublisherViewModel : INotifyPropertyChanged
{
    private readonly string workRoot;
    private CancellationTokenSource? operation;
    private Snapshot? snapshot;
    private Publication? preview;
    private string? work;
    private ServerOption? target;
    private string keyFile = "";

    internal PublisherViewModel(string root, string workRoot)
    {
        Instance = Path.GetFullPath(root);
        this.workRoot = Path.GetFullPath(workRoot);
        Load = new UiAction(LoadAsync, () => !IsBusy);
        Prepare = new UiAction(PrepareAsync, () => CanPrepare);
        RemoveServer = new UiAction(PrepareRemovalAsync, () => CanEdit && snapshot is not null && Target?.Server is not null);
        Publish = new UiAction(PublishAsync, () => CanPublish);
        Cancel = new UiAction(() => { operation?.Cancel(); return Task.CompletedTask; },
            () => operation is { IsCancellationRequested: false });
        LoadKeyPreference();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public ICommand Load { get; }
    public ICommand Prepare { get; }
    public ICommand RemoveServer { get; }
    public ICommand Publish { get; }
    public ICommand Cancel { get; }
    public string Instance { get; private set; }
    public IReadOnlyList<ServerOption> Servers { get; private set; } = [];
    public ServerOption? Target
    {
        get => target;
        set
        {
            if (Equals(target, value)) return;
            target = value;
            preview = null;
            Review = "";
            Notify();
        }
    }
    public bool IsBusy => operation is not null;
    public bool CanEdit => !IsBusy && preview is null;
    public bool CanChangeLocation => !IsBusy;
    public bool IsNew => Target is { Server: null };
    public bool CanPrepare => CanEdit && snapshot is not null && (IsNew || Target?.Server?.Pack is not null);
    public bool CanPublish => !IsBusy && preview is { HasChanges: true };
    public bool CanDiscard => !IsBusy && preview is not null;
    public string Status { get; private set; } = "Carga el catálogo para elegir el destino.";
    public string Review { get; private set; } = "";
    public string KeyLabel => keyFile.Length == 0 ? "Clave de firma sin seleccionar" : "Clave seleccionada para esta cuenta de Windows";
    public string Id { get; set; } = "";
    public string ServerName { get; set; } = "";
    public string Address { get; set; } = "";
    public string Minecraft { get; set; } = "1.21.1";
    public string[] Loaders { get; } = ["vanilla", "fabric", "forge", "neoforge"];
    public string Loader { get; set; } = "fabric";
    public string LoaderVersion { get; set; } = "";
    public string InstallationProfile { get; set; } = "";
    public string LoaderProfile { get; set; } = "";
    public bool AllowLocal { get; set; }
    internal Func<Publication, bool>? ConfirmPublication { get; set; }

    internal Task InitializeAsync() => LoadAsync();

    internal async Task ChangeInstanceAsync(string root)
    {
        if (IsBusy) return;
        Instance = Path.GetFullPath(root);
        await LoadAsync();
    }

    internal void SelectKey(string path)
    {
        keyFile = Path.GetFullPath(path);
        var file = Path.Combine(workRoot, "publisher-key-path.txt");
        try
        {
            InstanceFiles.CheckLocal(Directory.CreateDirectory(workRoot));
            if (File.Exists(file)) InstanceFiles.CheckLocal(new FileInfo(file));
            File.WriteAllText(file, keyFile);
            Status = "Clave seleccionada.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = "Clave seleccionada para esta sesión. Windows no permitió guardar su ubicación.";
        }
        Notify();
    }

    internal void Discard()
    {
        if (IsBusy) return;
        if (preview is { } plan && work is not null) DeleteStage(work, plan.Staging);
        preview = null;
        Review = "";
        Status = "Puedes elegir el destino y preparar una vista previa nueva.";
        Notify();
    }

    internal void CancelOnClose() => operation?.Cancel();

    internal void CleanUp()
    {
        if (work is null) return;
        DeleteStage(workRoot, work);
        work = null;
    }

    private Task LoadAsync() => RunAsync("Cargando el catálogo firmado...", async token =>
    {
        CleanUp();
        snapshot = null;
        preview = null;
        Servers = [];
        Review = "";
        Target = null;
        InstanceFiles.CheckLocal(new DirectoryInfo(Instance));
        if ((workRoot + Path.DirectorySeparatorChar).StartsWith(
                Instance.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Selecciona la carpeta minecraft de la instancia.");
        InstanceFiles.CheckLocal(Directory.CreateDirectory(workRoot));
        work = Directory.CreateDirectory(Path.Combine(workRoot, Guid.NewGuid().ToString("N"))).FullName;
        var github = new GitHubPublication(work, Instance);
        snapshot = await github.FetchAsync(Path.Combine(work, "catalog"), token);
        Servers = snapshot.Servers.Where(server => !server.IsExample())
            .Select(server => new ServerOption(server.Name, server)).Append(new("Nuevo servidor…", null)).ToArray();
        var saved = PublisherSettings.Load(Instance).ServerId;
        Target = Servers.FirstOrDefault(option => option.Server?.Id == saved && option.Server is not null);
        Status = Target is null ? "Selecciona el servidor del catálogo." : "Destino recuperado.";
    });

    private Task PrepareAsync()
    {
        if (snapshot is not { } current || work is null || Target is not { } option) return Task.CompletedTask;
        return RunAsync("Revisando la instancia...", async token =>
        {
            var version = LoaderVersion.Trim();
            if (IsNew && version.Length == 0 && Minecraft.Trim() == "1.21.1")
                version = Loader switch { "fabric" => "0.20.1", "forge" => "52.1.20", "neoforge" => "21.1.209", _ => "" };
            var server = option.Server ?? PublisherCatalog.NewServer(Id, ServerName, Address, Minecraft, Loader,
                version, InstallationProfile.Trim(), LoaderProfile.Trim(), AllowLocal);
            var stage = Path.Combine(work, Guid.NewGuid().ToString("N"));
            var progress = MakeProgress(token);
            var prepared = await Task.Run(() => new PublisherCatalog().PrepareAsync(current, server, option.Server is null,
                Instance, keyFile, stage, progress, token), token);
            preview = prepared;
            Review = string.Join(Environment.NewLine, prepared.Review);
            if (option.Server is not null) Remember(server.Id);
            Status = prepared.HasChanges
                ? $"Vista previa lista. {prepared.Assets.Count} archivos nuevos o modificados en Releases."
                : "Sin cambios respecto al catálogo firmado.";
        });
    }

    private Task PrepareRemovalAsync()
    {
        if (snapshot is not { } current || work is null || Target?.Server is not { } server) return Task.CompletedTask;
        var stage = Path.Combine(work, Guid.NewGuid().ToString("N"));
        return RunAsync("Preparando la retirada del servidor...", async token =>
        {
            var prepared = await Task.Run(() => new PublisherCatalog().PrepareRemoval(current, server.Id,
                keyFile, stage, token), token);
            preview = prepared;
            Review = string.Join(Environment.NewLine, prepared.Review);
            Status = "Retirada preparada y firmada. Revisa la vista previa antes de publicar.";
        });
    }

    private Task PublishAsync()
    {
        if (!CanPublish || snapshot is not { } current || preview is not { } plan || work is null ||
            ConfirmPublication?.Invoke(plan) != true) return Task.CompletedTask;
        return RunAsync("Preparando la publicación...", async token =>
        {
            preview = null;
            var github = new GitHubPublication(work, Instance);
            var progress = MakeProgress(token);
            await Task.Run(() => github.PublishAsync(current, plan, progress, token), token);
            if (plan.RemovedServerName is null) Remember(plan.Server);
            Status = plan.RemovedServerName is { } removed
                ? $"{removed} se retiró de GCraft.Catalog. Pulsa Actualizar en ZL."
                : "Publicado en GCraft.Catalog. Ya puedes pulsar Actualizar en ZL.";
            snapshot = null;
            CleanUp();
        });
    }

    private async Task RunAsync(string status, Func<CancellationToken, Task> action)
    {
        if (IsBusy) return;
        using var current = new CancellationTokenSource();
        operation = current;
        Status = status;
        Notify();
        try { await action(current.Token); }
        catch (OperationCanceledException) { Status = "Operación cancelada."; }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        { Status = $"Falta un archivo o directorio de la instancia, la clave o el perfil publicado. {ex.Message}"; }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or
                                  InvalidOperationException or ArgumentException or FormatException or NotSupportedException)
        { Status = ex.Message; }
        catch (Exception ex) when (ex is CryptographicException or JsonException or KeyNotFoundException or
                                  System.Runtime.InteropServices.COMException or System.Text.RegularExpressions.RegexMatchTimeoutException or
                                  System.ComponentModel.Win32Exception)
        { Status = "No se pudo leer o verificar un archivo, la clave o los datos del catálogo. Revisa la configuración."; }
        finally { operation = null; Notify(); }
    }

    private Progress<string> MakeProgress(CancellationToken token) => new(status =>
    {
        if (operation?.Token != token || token.IsCancellationRequested) return;
        Status = status;
        Notify();
    });

    private void Remember(string serverId)
    {
        try { new PublisherSettings(serverId).Save(Instance); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Review += Environment.NewLine + "No se pudo guardar el destino en esta carpeta."; }
    }

    private void LoadKeyPreference()
    {
        try
        {
            var file = Path.Combine(workRoot, "publisher-key-path.txt");
            if (File.Exists(file)) keyFile = Encoding.UTF8.GetString(InstanceFiles.ReadBounded(file, 8192));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { }
    }

    private static void DeleteStage(string parent, string directory)
    {
        var path = new DirectoryInfo(Path.GetFullPath(directory));
        if (!path.Exists || !Guid.TryParseExact(path.Name, "N", out _) ||
            !string.Equals(path.Parent?.FullName, Path.GetFullPath(parent), StringComparison.OrdinalIgnoreCase)) return;
        try { InstanceFiles.CheckLocal(path); path.Delete(recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { }
    }

    private void Notify()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        CommandManager.InvalidateRequerySuggested();
    }

    internal sealed record ServerOption(string Name, CatalogServer? Server);

    private sealed class UiAction(Func<Task> execute, Func<bool> canExecute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }
        public bool CanExecute(object? parameter) => canExecute();
        public async void Execute(object? parameter) => await execute();
    }
}
