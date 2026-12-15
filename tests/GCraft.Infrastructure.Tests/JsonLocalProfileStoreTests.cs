using System.Text.Json;
using GCraft.Core.Profiles;
using GCraft.Infrastructure.Profiles;
using Xunit;

namespace GCraft.Infrastructure.Tests;

public sealed class JsonLocalProfileStoreTests : IDisposable
{
    private readonly string root = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
    private string Config => Path.Combine(root, "Config");
    private string ProfileFile => Path.Combine(Config, "local-profile.json");
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MissingProfileDoesNotCreateFiles()
    {
        Assert.Null(await new JsonLocalProfileStore(root).LoadAsync(Token));
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public async Task SavesOnlyNameAndSchemaAndReplacesExistingName()
    {
        var store = new JsonLocalProfileStore(root);
        await store.SaveAsync(Name("Player_1"), Token);
        Assert.Equal("Player_1", (await new JsonLocalProfileStore(root).LoadAsync(Token))?.Value);

        await store.SaveAsync(Name("Player_2"), Token);
        using var json = JsonDocument.Parse(await File.ReadAllBytesAsync(ProfileFile, Token));
        Assert.Equal(2, json.RootElement.EnumerateObject().Count());
        Assert.Equal(1, json.RootElement.GetProperty("version").GetInt32());
        Assert.Equal("Player_2", json.RootElement.GetProperty("name").GetString());
        Assert.Single(Directory.GetFiles(Config));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"version":2,"name":"Player_1"}""")]
    [InlineData("""{"version":1,"name":"../other"}""")]
    [InlineData("""{"version":1,"name":"Player_1","authorized":true}""")]
    [InlineData("""{"version":1,"name":"Player_1","name":"Player_2"}""")]
    public async Task RefusesToReadOrOverwriteInvalidConfig(string content)
    {
        Directory.CreateDirectory(Config);
        await File.WriteAllTextAsync(ProfileFile, content, Token);
        var store = new JsonLocalProfileStore(root);

        await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadAsync(Token));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.SaveAsync(Name("Player_3"), Token));

        Assert.Equal(content, await File.ReadAllTextAsync(ProfileFile, Token));
    }

    [Fact]
    public async Task RejectsOversizedConfig()
    {
        Directory.CreateDirectory(Config);
        var content = """{"version":1,"name":"Player_1"}""".PadRight(1025);
        await File.WriteAllTextAsync(ProfileFile, content, Token);
        await Assert.ThrowsAsync<InvalidDataException>(() => new JsonLocalProfileStore(root).LoadAsync(Token));
    }

    [Fact]
    public async Task CancellationPreservesSavedName()
    {
        var store = new JsonLocalProfileStore(root);
        await store.SaveAsync(Name("Player_1"), Token);
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.LoadAsync(source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.SaveAsync(Name("Player_2"), source.Token));

        Assert.Equal("Player_1", (await store.LoadAsync(Token))?.Value);
    }

    private static LocalProfileName Name(string value)
    {
        Assert.True(LocalProfileName.TryCreate(value, out var name));
        return name;
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}
