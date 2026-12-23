using System.IO;
using System.Net.Http;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GCraft.App.ViewModels;
using GCraft.Core.Catalog;
using Xunit;

namespace GCraft.App.Tests;

public sealed class CatalogViewModelTests
{
    private static readonly CatalogServer North = new("norte", "Norte", "norte.test", 25565, "1.21.1");
    private static readonly CatalogServer South = North with { Id = "sur", Name = "Sur", Host = "sur.test" };
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MissingConfigurationDisablesNetworkActions()
    {
        var model = new CatalogViewModel(null, Token);
        await model.RefreshAsync();
        Assert.False(model.RefreshCommand.CanExecute(null));
        Assert.False(model.CancelCommand.CanExecute(null));
        Assert.Contains("URL", model.Status);
        Assert.Empty(model.Servers);
    }

    [Fact]
    public async Task RefreshKeepsIdAndUpdatesDetailsThenClearsAnEmptyList()
    {
        var source = new Source();
        var model = new CatalogViewModel(source, Token);
        await model.RefreshAsync();
        Assert.Equal(North, model.Selected);
        model.Selected = South;
        source.Result = new(new ServerCatalog([North, South with { Port = 24444 }]), CatalogOrigin.Cache);
        await model.RefreshAsync();
        Assert.Contains("sur.test:24444", model.Details);
        Assert.Contains("Copia local", model.Status);
        source.Result = new(new ServerCatalog([]), CatalogOrigin.Remote);
        await model.RefreshAsync();
        Assert.Null(model.Selected);
        Assert.False(model.HasServers);
        Assert.Empty(model.Details);
    }

    [Fact]
    public async Task FailedRefreshKeepsPreviousListWithoutDisclosingExceptions()
    {
        var source = new Source();
        var model = new CatalogViewModel(source, Token);
        await model.RefreshAsync();
        model.Selected = South;
        foreach (var error in new Exception[] { new InvalidDataException("interno"), new HttpRequestException("interno") })
        {
            source.Error = error;
            await model.RefreshAsync();
            Assert.Equal(South, model.Selected);
            Assert.DoesNotContain("interno", model.Status);
            Assert.Contains("anterior", model.Status);
            Assert.True(model.RefreshCommand.CanExecute(null));
        }
    }

    [Fact]
    public async Task SupportsCancellationAndPreventsConcurrentLoads()
    {
        var source = new Source { Block = true };
        var model = new CatalogViewModel(source, Token);
        var pending = model.RefreshAsync();
        Assert.True(model.IsBusy);
        Assert.True(model.CancelCommand.CanExecute(null));
        Assert.False(model.RefreshCommand.CanExecute(null));
        await model.RefreshAsync();
        Assert.Equal(1, source.Calls);
        model.CancelCommand.Execute(null);
        await pending;
        Assert.Contains("cancelada", model.Status);
        Assert.False(model.IsBusy);
        source.Block = false;
        await model.RefreshAsync();
        Assert.Equal(North, model.Selected);
    }

    [Fact]
    public async Task HidesExamplesAndSelectsArkeology()
    {
        var arkeology = new CatalogServer("arkeology", "Arkeology", "arkeology.aternos.me", 34929, "1.21.1");
        var source = new Source
        {
            Result = new(new ServerCatalog([North with { Host = "norte.example.org" },
                arkeology, South with { Host = "sur.example.org" }]), CatalogOrigin.Remote)
        };
        var model = new CatalogViewModel(source, Token);
        await model.RefreshAsync();
        Assert.Equal(arkeology, Assert.Single(model.Servers));
        Assert.Equal(arkeology, model.Selected);
    }

    [Fact]
    public async Task RefreshChecksServerStatusInBackgroundOnceAndKeepsTheCurrentEndpoint()
    {
        var catalog = new Source();
        var source = new PendingStatusSource();
        var model = new CatalogViewModel(catalog, Token, statusSource: source);

        await model.RefreshAsync();
        Assert.False(model.IsBusy);
        Assert.Equal(2, source.Requests.Count);
        var oldCard = model.ServerStatuses[North.Id];
        Assert.True(oldCard.IsChecking);
        Assert.Equal("Consultando…", oldCard.Label);
        source.Response.SetResult(new(ServerAvailability.Online, 2, 10));
        await model.StatusChecks.WaitAsync(Token);
        Assert.Equal("En línea · 2/10", oldCard.Label);
        Assert.True(oldCard.IsOnline);
        Assert.False(oldCard.IsChecking);

        var changed = North with { Port = 25566 };
        catalog.Result = new(new ServerCatalog([changed]), CatalogOrigin.Remote);
        source.Response = new();
        await model.RefreshAsync();
        Assert.Equal(new[] { North, South, changed }, source.Requests);
        var card = model.ServerStatuses[North.Id];
        Assert.NotSame(oldCard, card);
        Assert.Equal("Consultando…", card.Label);
        source.Response.SetResult(new(ServerAvailability.Offline));
        await model.StatusChecks.WaitAsync(Token);
        Assert.Equal("Desconectado", card.Label);
        Assert.False(card.IsOnline);

        source.Response = new();
        await model.RefreshAsync();
        Assert.True(card.IsChecking);
        source.Response.SetResult(new(ServerAvailability.NoResponse));
        await model.StatusChecks.WaitAsync(Token);
        Assert.Equal("Sin respuesta", card.Label);
        Assert.False(card.IsChecking);
        Assert.Equal(6, source.Requests.Count);
    }

    [Fact]
    public async Task RefreshRecoversFromTransientFailuresOnTheThirdAttempt()
    {
        var catalog = new Source { Result = new(new ServerCatalog([North]), CatalogOrigin.Remote) };
        var source = new RetryStatusSource();
        var model = new CatalogViewModel(catalog, Token, statusSource: source);

        await model.RefreshAsync();
        await model.StatusChecks.WaitAsync(Token);

        Assert.Equal(3, source.Requests);
        Assert.Equal("En línea · 2/20", model.ServerStatuses[North.Id].Label);
        Assert.False(model.ServerStatuses[North.Id].IsChecking);
    }

    private sealed class RetryStatusSource : IServerStatusSource
    {
        public int Requests { get; private set; }

        public Task<ServerStatus> QueryAsync(CatalogServer server, CancellationToken token) => ++Requests switch
        {
            1 => Task.FromException<ServerStatus>(new IOException("Fallo transitorio")),
            2 => Task.FromResult(new ServerStatus(ServerAvailability.NoResponse)),
            _ => Task.FromResult(new ServerStatus(ServerAvailability.Online, 2, 20))
        };
    }

    private sealed class PendingStatusSource : IServerStatusSource
    {
        public List<CatalogServer> Requests { get; } = [];
        public TaskCompletionSource<ServerStatus> Response { get; set; } = new();

        public Task<ServerStatus> QueryAsync(CatalogServer server, CancellationToken token)
        {
            Requests.Add(server);
            return Response.Task.WaitAsync(token);
        }
    }

    [Fact]
    public async Task RefreshShowsOnlyAvailableIconsAndReusesUnchangedImages()
    {
        var image = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 0, 0, 0, 255 }, 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        var source = new IconSource(stream.ToArray());
        var model = new CatalogViewModel(source, Token);

        await model.RefreshAsync();
        var icon = Assert.Single(model.ServerIcons);
        Assert.Equal(North.Id, icon.Key);
        Assert.True(icon.Value.IsFrozen);
        await model.RefreshAsync();
        Assert.Same(icon.Value, model.ServerIcons[North.Id]);
        Assert.Equal(1, source.Downloads);

        source.Hash = new string('b', 64);
        source.IconError = new HttpRequestException("Icono no disponible");
        await model.RefreshAsync();
        Assert.Equal(2, source.Downloads);
        Assert.Empty(model.ServerIcons);
        Assert.Equal(new[] { North, South }, model.Servers);
    }

    private sealed class IconSource(byte[] bytes) : Source, IServerIconSource
    {
        public string Hash { get; set; } = new('a', 64);
        public Exception? IconError { get; set; }
        public int Downloads { get; private set; }

        public Task<IReadOnlyDictionary<string, CatalogIcon>> LoadIconIndexAsync(CancellationToken token) =>
            Task.FromResult<IReadOnlyDictionary<string, CatalogIcon>>(new Dictionary<string, CatalogIcon>
            {
                [North.Id] = new($"https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/servers/{North.Id}/icon.png",
                    bytes.Length, Hash)
            });

        public Task<byte[]> LoadIconAsync(string serverId, CatalogIcon icon, CancellationToken token)
        {
            Downloads++;
            return IconError is null ? Task.FromResult(bytes) : Task.FromException<byte[]>(IconError);
        }
    }

    private class Source : IServerCatalogSource
    {
        public CatalogResult Result { get; set; } = new(new ServerCatalog([North, South]), CatalogOrigin.Remote);
        public Exception? Error { get; set; }
        public bool Block { get; set; }
        public int Calls { get; private set; }

        public async Task<CatalogResult> LoadAsync(IProgress<CatalogStage> progress, CancellationToken token)
        {
            Calls++;
            if (Block) await Task.Delay(Timeout.Infinite, token);
            if (Error is not null) throw Error;
            return Result;
        }
    }
}
