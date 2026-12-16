using GCraft.Core.Instances;
using GCraft.Infrastructure.Instances;
using Xunit;

namespace GCraft.Infrastructure.Tests;

public sealed class JsonInstanceStoreTests : IDisposable
{
    private readonly string root = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly GameInstance first = new(Guid.NewGuid(), "Exploración", "1.21.1");
    private readonly GameInstance second = new(Guid.NewGuid(), "Construcción", "1.21.1");

    [Fact]
    public async Task LoadingEmptyStoreDoesNotCreateDirectories()
    {
        var state = await new JsonInstanceStore(root).LoadAsync(Token);
        Assert.Empty(state.Items);
        Assert.Null(state.Active);
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public async Task IsolatesPersonalDataAndRestoresSelection()
    {
        var store = new JsonInstanceStore(root);
        await store.CreateAsync(first, Token);
        await store.CreateAsync(second, Token);
        var a = store.GetGameDirectory(first.Id);
        var b = store.GetGameDirectory(second.Id);
        Assert.Equal(Path.Combine(root, "Instances", first.Id.ToString("N"), "game"), a);
        Assert.NotEqual(a, b);
        await store.SaveActiveAsync(first.Id, Token);
        foreach (var folder in new[] { "saves", "screenshots", "resourcepacks", "config", "logs" })
        {
            await File.WriteAllTextAsync(Path.Combine(a, folder, "test.txt"), "a", Token);
            Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(b, folder)));
        }

        await store.SaveActiveAsync(second.Id, Token);
        var restored = await new JsonInstanceStore(root).LoadAsync(Token);
        Assert.Equal(second, restored.Active);
        Assert.Equal(2, restored.Items.Count);
        Assert.Equal("a", await File.ReadAllTextAsync(Path.Combine(a, "saves", "test.txt"), Token));
        Assert.False(Directory.Exists(Path.Combine(root, "Runtime")));
    }

    [Fact]
    public async Task NeverOverwritesExistingFolder()
    {
        var store = new JsonInstanceStore(root);
        var folder = Directory.CreateDirectory(Path.Combine(root, "Instances", first.Id.ToString("N")));
        var personal = Path.Combine(folder.FullName, "personal.txt");
        await File.WriteAllTextAsync(personal, "original", Token);
        await Assert.ThrowsAsync<IOException>(() => store.CreateAsync(first, Token));
        Assert.Equal("original", await File.ReadAllTextAsync(personal, Token));
        Assert.Single(folder.GetFiles());
    }

    [Theory]
    [InlineData("broken")]
    [InlineData("foreignId")]
    [InlineData("fileInsteadOfFolder")]
    [InlineData("oversized")]
    public async Task IgnoresInvalidEntryAndKeepsOtherInstances(string failure)
    {
        var store = new JsonInstanceStore(root);
        await store.CreateAsync(first, Token);
        await store.CreateAsync(second, Token);
        await store.SaveActiveAsync(first.Id, Token);
        var folder = Path.Combine(root, "Instances", first.Id.ToString("N"));
        var metadata = Path.Combine(folder, "instance.json");
        if (failure == "fileInsteadOfFolder")
        {
            var path = Path.Combine(folder, "game", "logs");
            Directory.Delete(path);
            await File.WriteAllTextAsync(path, "file", Token);
        }
        else
        {
            var data = failure switch
            {
                "foreignId" => await File.ReadAllTextAsync(
                    Path.Combine(root, "Instances", second.Id.ToString("N"), "instance.json"), Token),
                "oversized" => new string('x', 4097),
                _ => "{"
            };
            await File.WriteAllTextAsync(metadata, data, Token);
        }

        var state = await store.LoadAsync(Token);
        Assert.Equal(second, Assert.Single(state.Items));
        Assert.Null(state.Active);
        Assert.Equal(1, state.Skipped);
        Assert.True(File.Exists(metadata));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.SaveActiveAsync(first.Id, Token));
    }

    [Fact]
    public async Task PreservesUnrecognizedSelection()
    {
        var store = new JsonInstanceStore(root);
        await store.CreateAsync(first, Token);
        var file = Path.Combine(root, "Instances", "active.json");
        await File.WriteAllTextAsync(file, """{"schema":99,"id":"unknown"}""", Token);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.SaveActiveAsync(first.Id, Token));
        Assert.Contains("unknown", await File.ReadAllTextAsync(file, Token));
    }

    [Fact]
    public async Task RejectsTraversalAndEmptyId()
    {
        var store = new JsonInstanceStore(root);
        await Assert.ThrowsAsync<InvalidDataException>(() => store.CreateAsync(first with { Name = "../test" }, Token));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.CreateAsync(first with { Id = Guid.Empty }, Token));
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public async Task CancellationKeepsSelectionAndDoesNotCreateAnotherInstance()
    {
        var store = new JsonInstanceStore(root);
        await store.CreateAsync(first, Token);
        await store.SaveActiveAsync(first.Id, Token);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.CreateAsync(second, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.SaveActiveAsync(second.Id, cancellation.Token));
        var state = await store.LoadAsync(Token);
        Assert.Equal(first, state.Active);
        Assert.Single(state.Items);
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }
}
