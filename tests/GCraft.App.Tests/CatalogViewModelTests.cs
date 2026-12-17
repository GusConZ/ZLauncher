using System.IO;
using System.Net.Http;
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

    private sealed class Source : IServerCatalogSource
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
