using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GCraft.Core.Catalog;

namespace GCraft.App.ViewModels;

public sealed class CatalogViewModel : INotifyPropertyChanged
{
    private const int StatusAttempts = 3;
    private static readonly TimeSpan StatusRetryDelay = TimeSpan.FromMilliseconds(350);
    private readonly IServerCatalogSource? source;
    private readonly IServerStatusSource? statusSource;
    private readonly CancellationToken lifetime;
    private readonly ActionCommand refresh;
    private readonly ActionCommand cancel;
    private CancellationTokenSource? operation;
    private CancellationTokenSource? statusQuery;
    private CatalogServer? selected;
    private Dictionary<string, ImageSource> iconCache = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyDictionary<string, CatalogIcon> iconIndex = new Dictionary<string, CatalogIcon>();

    public CatalogViewModel(IServerCatalogSource? source, CancellationToken lifetime, bool invalidConfig = false,
        IServerStatusSource? statusSource = null)
    {
        this.source = source;
        this.statusSource = statusSource;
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
    public Task StatusChecks { get; private set; } = Task.CompletedTask;
    public bool IsBusy => operation is not null;
    public CatalogResult? Current { get; private set; }
    public string Status { get; private set; }
    public string? Notice => IsBusy ? "Actualizando…" :
        HasServers && Current?.Origin == CatalogOrigin.Remote ? null : Status;
    public IReadOnlyList<CatalogServer> Servers { get; private set; } = [];
    public IReadOnlyDictionary<string, ImageSource> ServerIcons { get; private set; } =
        new Dictionary<string, ImageSource>(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, ServerStatusCard> ServerStatuses { get; private set; } =
        new Dictionary<string, ServerStatusCard>(StringComparer.Ordinal);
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
          (item.Pack is { } pack ? $"\n{LoaderLabel(pack)}   ·   " +
              (pack.Mods.Count == 1 ? pack.Mods[0].File : $"{pack.Mods.Count} mods") : "") : "";

    private static string LoaderLabel(ClientPack pack) => pack.Loader switch
    {
        "fabric" => $"Fabric {pack.Version}",
        "forge" => $"Forge {pack.Version}",
        "neoforge" => $"NeoForge {pack.Version}",
        _ => "Vanilla"
    };

    public Task RefreshAsync() => RefreshAsync(CancellationToken.None, refreshPresentation: true);

    internal async Task<ServerStatus?> CheckPlayStatusAsync(CatalogServer server, CancellationToken token) =>
        statusSource is { } source ? await QueryStatusAsync(source, server, token) : null;

    internal Task<ServerStatus> CheckOnceAsync(CatalogServer server, CancellationToken token) =>
        statusSource is { } source ? QueryOnceAsync(source, server, token) :
            Task.FromResult(new ServerStatus(ServerAvailability.NoResponse));

    internal Task RefreshAsync(CancellationToken token, bool refreshPresentation = false)
    {
        if (source is null || !refresh.CanExecute(null)) return Task.CompletedTask;
        return Running = RunAsync(source, token, refreshPresentation);
    }

    private async Task RunAsync(IServerCatalogSource service, CancellationToken token, bool refreshPresentation)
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
            var servers = result.Catalog.Servers.Where(server => !server.IsExample()).ToArray();
            if (refreshPresentation && service is IServerIconSource iconSource)
                await LoadIconsAsync(servers, result.Origin == CatalogOrigin.Cache ? null : iconSource, current.Token);
            current.Token.ThrowIfCancellationRequested();
            Current = result;
            var previousId = selected?.Id;
            Servers = servers;
            Changed(nameof(Servers));
            Changed(nameof(HasServers));
            Selected = Servers.FirstOrDefault(s => s.Id == previousId) ??
                Servers.FirstOrDefault(s => s.Id == CatalogServer.ArkeologyId) ?? Servers.FirstOrDefault();
            if (statusSource is { } statusService)
            {
                BindStatusCards(servers);
                if (refreshPresentation) StatusChecks = RefreshStatusesAsync(servers, statusService);
            }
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

    private void BindStatusCards(CatalogServer[] servers)
    {
        var cards = servers.ToDictionary(server => server.Id, server =>
            ServerStatuses.TryGetValue(server.Id, out var card) && card.Matches(server)
                ? card : new ServerStatusCard(server), StringComparer.Ordinal);
        ServerStatuses = cards;
        Changed(nameof(ServerStatuses));
    }

    private async Task RefreshStatusesAsync(CatalogServer[] servers, IServerStatusSource service)
    {
        statusQuery?.Cancel();
        using var cycle = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        statusQuery = cycle;
        using var slots = new SemaphoreSlim(8);
        var cards = ServerStatuses;
        try
        {
            await Task.WhenAll(servers.Select(server => CheckAsync(server, cards[server.Id])));
        }
        finally
        {
            if (statusQuery == cycle) statusQuery = null;
        }

        async Task CheckAsync(CatalogServer server, ServerStatusCard card)
        {
            card.Begin();
            ServerStatus? result = null;
            try
            {
                await slots.WaitAsync(cycle.Token);
                try { result = await QueryStatusAsync(service, server, cycle.Token); }
                finally { slots.Release(); }
            }
            catch (OperationCanceledException) when (cycle.IsCancellationRequested) { }
            finally
            {
                if (statusQuery == cycle) card.Complete(cycle.IsCancellationRequested ? null : result);
            }
        }
    }

    private static async Task<ServerStatus> QueryStatusAsync(IServerStatusSource source, CatalogServer server,
        CancellationToken token)
    {
        for (var attempt = 1; attempt <= StatusAttempts; attempt++)
        {
            var result = await QueryOnceAsync(source, server, token);
            if (result.Availability != ServerAvailability.NoResponse || attempt == StatusAttempts) return result;
            await Task.Delay(StatusRetryDelay, token);
        }
        return new(ServerAvailability.NoResponse);
    }

    private static async Task<ServerStatus> QueryOnceAsync(IServerStatusSource source, CatalogServer server,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try { return await source.QueryAsync(server, token); }
        catch (Exception error) when (!token.IsCancellationRequested &&
            error is IOException or InvalidDataException or SocketException or TimeoutException or OperationCanceledException)
        {
            return new(ServerAvailability.NoResponse);
        }
    }

    private async Task LoadIconsAsync(CatalogServer[] servers, IServerIconSource? iconSource, CancellationToken token)
    {
        var loaded = new ImageSource?[servers.Length];
        var existing = iconCache;
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(8));
        var descriptors = iconIndex;
        if (iconSource is not null)
        {
            try { descriptors = await iconSource.LoadIconIndexAsync(budget.Token); }
            catch (Exception ex) when (CanIgnoreIconFailure(ex, token)) { }
        }
        await Parallel.ForEachAsync(Enumerable.Range(0, servers.Length),
            new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = token },
            async (index, ct) =>
            {
                var server = servers[index];
                if (!descriptors.TryGetValue(server.Id, out var icon) || !icon.IsValidFor(server.Id)) return;
                if (existing.TryGetValue(icon.Sha256, out var cached))
                {
                    loaded[index] = cached;
                    return;
                }
                if (iconSource is null || budget.IsCancellationRequested) return;
                try
                {
                    loaded[index] = DecodeIcon(await iconSource.LoadIconAsync(server.Id, icon, budget.Token));
                }
                catch (Exception ex) when (CanIgnoreIconFailure(ex, ct))
                {
                    // Una imagen opcional nunca impide usar el servidor.
                }
            });

        token.ThrowIfCancellationRequested();
        var visible = new Dictionary<string, ImageSource>(StringComparer.Ordinal);
        var reusable = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < loaded.Length; index++)
        {
            if (loaded[index] is not { } image) continue;
            visible.Add(servers[index].Id, image);
            reusable.TryAdd(descriptors[servers[index].Id].Sha256, image);
        }
        iconIndex = descriptors;
        iconCache = reusable;
        ServerIcons = visible;
        Changed(nameof(ServerIcons));
    }

    private static bool CanIgnoreIconFailure(Exception error, CancellationToken token) =>
        !token.IsCancellationRequested &&
        error is IOException or InvalidDataException or HttpRequestException or OperationCanceledException or
            TimeoutException or FormatException or NotSupportedException or ArgumentException or COMException;

    private static BitmapImage DecodeIcon(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10 }) &&
            !bytes.AsSpan().StartsWith(new byte[] { 0xff, 0xd8, 0xff }))
            throw new InvalidDataException("Se requiere un PNG o JPG válido.");
        using var stream = new MemoryStream(bytes, writable: false);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        var frame = decoder.Frames.Count == 1 ? decoder.Frames[0] : null;
        if (frame is not { PixelWidth: > 0 and <= 512, PixelHeight: > 0 and <= 512 })
            throw new InvalidDataException("El icono supera las dimensiones admitidas.");
        var width = Math.Min(72, frame.PixelWidth);
        stream.Position = 0;
        var image = new BitmapImage();
        image.BeginInit();
        image.StreamSource = stream;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = width;
        image.EndInit();
        image.Freeze();
        return image;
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
