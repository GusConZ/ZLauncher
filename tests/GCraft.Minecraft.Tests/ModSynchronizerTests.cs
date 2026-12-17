using System.Security.Cryptography;
using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;
using GCraft.Minecraft.Modpacks;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class ModSynchronizerTests : IInstallationSource, IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("gcraft-sync-");
    private readonly Progress<InstallationProgress> progress = new();
    private readonly Dictionary<string, byte[]> files = [];
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private int transfers;
    private string Mods => Path.Combine(root.FullName, "mods");

    private ClientMod Mod(string name, params byte[] bytes)
    {
        var url = "https://cdn.modrinth.com/data/Test/versions/ABC/" + name;
        files[url] = bytes;
        return new(name, url, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    private Task Sync(params ClientMod[] mods) => new ModSynchronizer(this)
        .SynchronizeAsync(root.FullName, new("fabric", "0.20.1", mods), progress, Token);

    [Fact]
    public async Task OnlyDownloadsMissingOrChangedAndArchivesPreviousSet()
    {
        var a = Mod("a.jar", 1, 2);
        var b = Mod("b.jar", 3, 4);
        await Sync(a, b);
        await Sync(a, b);
        Assert.Equal(2, transfers);
        File.WriteAllText(Path.Combine(Mods, "mine.txt"), "personal");
        await Sync(a, Mod("c.jar", 5));
        Assert.Equal(3, transfers);
        Assert.True(File.Exists(Path.Combine(Mods, "a.jar")));
        Assert.False(File.Exists(Path.Combine(Mods, "b.jar")));
        var backup = Assert.Single(root.GetDirectories(".gcraft-backup-*"));
        Assert.Equal("personal", File.ReadAllText(Path.Combine(backup.FullName, "mine.txt")));
        File.WriteAllBytes(Path.Combine(Mods, "a.jar"), [9, 9]);
        await Sync(a, Mod("c.jar", 5));
        Assert.Equal(4, transfers);
        Assert.Equal(files[a.Url], File.ReadAllBytes(Path.Combine(Mods, "a.jar")));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task BadLengthOrHashCannotReplaceActiveSet(int size)
    {
        var a = Mod("a.jar", 1, 2);
        await Sync(a);
        var b = Mod("b.jar", 3, 4);
        files[b.Url] = new byte[size];
        await Assert.ThrowsAsync<InvalidDataException>(() => Sync(b));
        Assert.Equal("a.jar", Path.GetFileName(Assert.Single(Directory.GetFiles(Mods))));
        Assert.Empty(root.GetDirectories(".gcraft-stage-*"));
    }

    [Fact]
    public async Task RecoversInterruptedRenameThenHandlesCancellation()
    {
        var a = Mod("a.jar", 1);
        await Sync(a);
        Directory.Move(Mods, Path.Combine(root.FullName, ".gcraft-previous"));
        await Sync(a);
        Assert.Equal(1, transfers);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ModSynchronizer(this)
            .SynchronizeAsync(root.FullName, new("forge", "52.1.20", [a]), progress, cancelled.Token));
        Assert.True(File.Exists(Path.Combine(Mods, "a.jar")));
    }

    private ClientMod Config(params byte[] bytes)
    {
        const string url = "https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/modpacks/arkeology/configs/client.json";
        files[url] = bytes;
        return new("client.json", url, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    [Fact]
    public async Task UpdatesDefaultsRepairsZipAndKeepsLocalChanges()
    {
        var zip = Mod("textures.zip", 1, 2);
        var pack = new ClientPack("fabric", "0.20.1", [])
        {
            Configs = [Config(3)], ResourcePacks = [zip], ShaderPacks = [Mod("light.zip", 4)]
        };
        var sync = new ModSynchronizer(this);
        Task Apply() => sync.SynchronizeAsync(root.FullName, pack, progress, Token, "arkeology");
        await Apply();
        var settings = Path.Combine(root.FullName, "config", "client.json");
        var resource = Path.Combine(root.FullName, "resourcepacks", zip.File);
        Assert.True(File.Exists(Path.Combine(root.FullName, "shaderpacks", "light.zip")));
        File.WriteAllBytes(resource, [9, 9]);
        pack = pack with { Configs = [Config(5)] };
        await Apply();
        Assert.Equal(files[zip.Url], File.ReadAllBytes(resource));
        Assert.Equal(new byte[] { 5 }, File.ReadAllBytes(settings));
        File.WriteAllText(settings, "personal");
        pack = pack with { Configs = [Config(6)] };
        await Apply();
        Assert.Equal("personal", File.ReadAllText(settings));
        Assert.Equal(5, transfers);
    }

    [Fact]
    public async Task DoesNotClaimExistingPersonalFiles()
    {
        var dir = root.CreateSubdirectory("config");
        var path = Path.Combine(dir.FullName, "client.json");
        File.WriteAllText(path, "mine");
        await new ModSynchronizer(this).SynchronizeAsync(root.FullName,
            new("fabric", "0.20.1", []) { Configs = [Config(5)] }, progress, Token, "arkeology");
        Assert.Equal("mine", File.ReadAllText(path));
        Assert.Equal(0, transfers);
    }

    [Fact]
    public async Task CommitFailureRollsBackDefaultsAndKeepsPreviousMods()
    {
        await Sync(Mod("previous.jar", 1));
        Directory.CreateDirectory(Path.Combine(root.FullName, "shaderpacks", "blocked.zip"));
        var pack = new ClientPack("fabric", "0.20.1", [Mod("next.jar", 2)])
        {
            Configs = [Config(3)], ShaderPacks = [Mod("blocked.zip", 4)]
        };
        await Assert.ThrowsAnyAsync<IOException>(() => new ModSynchronizer(this)
            .SynchronizeAsync(root.FullName, pack, progress, Token, "arkeology"));
        Assert.False(File.Exists(Path.Combine(root.FullName, "config", "client.json")));
        Assert.True(File.Exists(Path.Combine(Mods, "previous.jar")));
    }

    public bool IsAllowed(Uri uri) => files.ContainsKey(uri.AbsoluteUri);
    public Task<Stream> OpenReadAsync(Uri uri, CancellationToken token)
    {
        Interlocked.Increment(ref transfers);
        return Task.FromResult<Stream>(new MemoryStream(files[uri.AbsoluteUri]));
    }
    public void Dispose() => root.Delete(true);
}
