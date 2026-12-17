using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Windows.Input;
using GCraft.Core.Catalog;

namespace GCraft.App.ViewModels;

public sealed class CatalogViewModel : INotifyPropertyChanged
{
    private readonly IServerCatalogSource? source;
    private readonly CancellationToken lifetime;
    private readonly ActionCommand refresh;
    private readonly ActionCommand cancel;
    private CancellationTokenSource? operation;
    private CatalogServer? selected;

    public CatalogViewModel(IServerCatalogSource? source, CancellationToken lifetime, bool invalidConfig = false)
    {
        this.source = source;
        Configured = source is not null || invalidConfig;
        this.lifetime = lifetime;
        refresh = new ActionCommand(() => source is not null && !IsBusy && !lifetime.IsCancellationRequested,
            () => _ = RefreshAsync());
        cancel = new ActionCommand(() => operation is { IsCancellationRequested: false }, Cancel);
        Status = source is not null ? "Listo para consultar el catálogo." : invalidConfig
            ? "Revisa la URL y la clave pública del catálogo."
            : "Faltan la URL y la clave pública. Consulta la configuración del catálogo en el README.";
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public bool Configured { get; }
    public ICommand RefreshCommand => refresh;
    public ICommand CancelCommand => cancel;
    public Task Running { get; private set; } = Task.CompletedTask;
    public bool IsBusy => operation is not null;
    public CatalogResult? Current { get; private set; }
    public string Status { get; private set; }
    public string? Notice => !IsBusy && HasServers && Current?.Origin == CatalogOrigin.Remote ? null : Status;
    public IReadOnlyList<CatalogServer> Servers { get; private set; } = [];
    public bool HasServers => Servers.Count > 0;

    public CatalogServer? Selected
    {
        get => selected;
        set
        {
            if (value == selected || (value is not null && !Servers.Contains(value))) return;
            selected = value;
            Changed(nameof(Selected));
            Changed(nameof(Details));
        }
    }

    public string Details => Selected is { } item
        ? $"{item.Host}:{item.Port}   ·   Minecraft {item.MinecraftVersion}" +
          (item.Pack is { } pack ? $"\n{(pack.Loader == "fabric" ? "Fabric" : "Forge")} {pack.Version}   ·   " +
              (pack.Mods.Count == 1 ? pack.Mods[0].File : $"{pack.Mods.Count} mods") : "") : "";

    public Task RefreshAsync() => RefreshAsync(CancellationToken.None);

    internal Task RefreshAsync(CancellationToken token)
    {
        if (source is null || !refresh.CanExecute(null)) return Task.CompletedTask;
        return Running = RunAsync(source, token);
    }

    private async Task RunAsync(IServerCatalogSource service, CancellationToken token)
    {
        using var current = CancellationTokenSource.CreateLinkedTokenSource(lifetime, token);
        operation = current;
        Current = null;
        Status = "Descargando catálogo…";
        NotifyState();
        var progress = new Progress<CatalogStage>(stage =>
        {
            if (operation != current || current.IsCancellationRequested) return;
            Status = stage switch
            {
                CatalogStage.DownloadingSignature => "Descargando firma…",
                CatalogStage.Verifying => "Comprobando firma y servidores…",
                CatalogStage.ReadingCache => "Verificando copia local…",
                _ => "Descargando catálogo…"
            };
            Changed(nameof(Status));
            Changed(nameof(Notice));
        });

        try
        {
            var result = await service.LoadAsync(progress, current.Token);
            current.Token.ThrowIfCancellationRequested();
            Current = result;
            var previousId = selected?.Id;
            Servers = result.Catalog.Servers.Where(server => !server.IsExample()).ToArray();
            Changed(nameof(Servers));
            Changed(nameof(HasServers));
            Selected = Servers.FirstOrDefault(s => s.Id == previousId) ??
                Servers.FirstOrDefault(s => s.Id == "arkeology") ?? Servers.FirstOrDefault();
            Status = result.Origin switch
            {
                CatalogOrigin.Cache => "Catálogo remoto inaccesible. Copia local verificada, posiblemente desactualizada.",
                CatalogOrigin.RemoteWithoutCache => "Catálogo verificado. No se pudo guardar la copia local.",
                _ => "Catálogo verificado."
            };
            Status += HasServers ? $" Servidores en la lista: {Servers.Count}." : " Sin servidores.";
        }
        catch (OperationCanceledException) when (current.IsCancellationRequested)
        {
            Status = "Consulta cancelada." + Previous;
        }
        catch (InvalidDataException)
        {
            Status = "No se pudo validar la firma o el contenido del catálogo." + Previous;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or TimeoutException
            or IOException or UnauthorizedAccessException)
        {
            Status = "No se pudo cargar el catálogo. Revisa la conexión y vuelve a intentarlo." + Previous;
        }
        finally
        {
            operation = null;
            NotifyState();
        }
    }

    private string Previous => HasServers ? " Se mantiene la lista anterior." : "";

    public void Cancel()
    {
        if (operation is not { IsCancellationRequested: false } current) return;
        current.Cancel();
        cancel.Refresh();
    }

    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void NotifyState()
    {
        Changed(nameof(Status));
        Changed(nameof(Notice));
        Changed(nameof(IsBusy));
        refresh.Refresh();
        cancel.Refresh();
    }
}
