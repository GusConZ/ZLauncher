using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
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

    private ClientMod Bundle(string file, IEnumerable<(string Path, string Text)> entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (path, value) in entries)
            {
                using var writer = new StreamWriter(archive.CreateEntry(path).Open(), Encoding.UTF8);
                writer.Write(value);
            }
        var bytes = stream.ToArray();
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var url = $"{CatalogReleaseAssets.BaseUrl}arkeology-{new string('1', 32)}/bundles-{hash}.zip";
        files[url] = bytes;
        return new(file, url, bytes.Length, hash);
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
    public async Task ReleaseSnapshotUpdatesAndRemovesOnlyManagedUnmodifiedExtras()
    {
        ClientMod Asset(string category, string name, byte value)
        {
            byte[] bytes = [value];
            var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            var url = $"{CatalogReleaseAssets.BaseUrl}arkeology-{new string('1', 32)}/{category}-{hash}{Path.GetExtension(name)}";
            files[url] = bytes;
            return new(name, url, bytes.Length, hash);
        }

        var shader = Asset("shaderpacks", "test.zip", 1);
        var settings = Asset("shaderpacks", "test.zip.txt", 2);
        var textures = Asset("resourcepacks", "texture.zip", 3);
        var pack = new ClientPack("fabric", "0.20.1", [])
        {
            UseReleaseAssets = true, ShaderPacks = [shader, settings], ResourcePacks = [textures]
        };
        var sync = new ModSynchronizer(this);
        Task Apply(ClientPack snapshot) => sync.SynchronizeAsync(root.FullName, snapshot, progress, Token, "arkeology");
        await Apply(pack);
        var shaderFolder = Path.Combine(root.FullName, "shaderpacks");
        var settingsPath = Path.Combine(shaderFolder, settings.File);
        File.WriteAllText(settingsPath, "ajuste personal");
        File.WriteAllText(Path.Combine(shaderFolder, "otro.txt"), "archivo personal");
        await Apply(pack with { ShaderPacks = [Asset("shaderpacks", shader.File, 4)], ResourcePacks = [] });

        Assert.Equal("ajuste personal", File.ReadAllText(settingsPath));
        Assert.Equal("archivo personal", File.ReadAllText(Path.Combine(shaderFolder, "otro.txt")));
        Assert.False(File.Exists(Path.Combine(root.FullName, "resourcepacks", textures.File)));
        Assert.Equal(new byte[] { 4 }, File.ReadAllBytes(Path.Combine(shaderFolder, shader.File)));
        await Apply(pack with { ShaderPacks = [], ResourcePacks = [] });
        Assert.False(File.Exists(Path.Combine(shaderFolder, shader.File)));
        Assert.Equal(4, transfers);
    }

    [Fact]
    public async Task SyncsAndRemovesNestedReleaseConfigsWithoutFlatteningOrOverwritingEdits()
    {
        ClientMod ConfigAsset(string name, byte value)
        {
            byte[] bytes = [value];
            var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            var url = $"{CatalogReleaseAssets.BaseUrl}arkeology-{new string('1', 32)}/configs-{hash}.json5";
            files[url] = bytes;
            return new(name, url, bytes.Length, hash);
        }

        var pack = new ClientPack("fabric", "0.20.1", [])
        {
            UseReleaseAssets = true,
            Configs = [ConfigAsset("capes.json5", 1), ConfigAsset("yosbr/config/capes.json5", 2)]
        };
        var sync = new ModSynchronizer(this);
        Task Apply(ClientPack snapshot) => sync.SynchronizeAsync(root.FullName, snapshot, progress, Token, "arkeology");
        await Apply(pack);
        var first = Path.Combine(root.FullName, "config", "capes.json5");
        var second = Path.Combine(root.FullName, "config", "yosbr", "config", "capes.json5");

        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(first));
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(second));
        File.WriteAllText(first, "personal");
        await Apply(pack with { Configs = [ConfigAsset("yosbr/config/capes.json5", 3)] });
        Assert.Equal(new byte[] { 3 }, File.ReadAllBytes(second));
        await Apply(pack with { Configs = [] });
        Assert.Equal("personal", File.ReadAllText(first));
        Assert.False(File.Exists(second));
    }

    [Fact]
    public async Task AppliesExplicitRootOptionsWhenTheCatalogVersionChanges()
    {
        ClientMod Options(byte value)
        {
            byte[] bytes = [value];
            var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            var url = $"{CatalogReleaseAssets.BaseUrl}arkeology-{new string('1', 32)}/root-{hash}.txt";
            files[url] = bytes;
            return new("options.txt", url, bytes.Length, hash);
        }
        var path = Path.Combine(root.FullName, "options.txt");
        File.WriteAllText(path, "anterior");
        var pack = new ClientPack("fabric", "0.20.1", []) { UseReleaseAssets = true, Options = Options(1) };
        var sync = new ModSynchronizer(this);
        Task Apply(ClientPack snapshot) => sync.SynchronizeAsync(root.FullName, snapshot, progress, Token, "arkeology");
        await Apply(pack);
        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(path));
        File.WriteAllText(path, "ajuste local");
        await Apply(pack);
        Assert.Equal("ajuste local", File.ReadAllText(path));
        await Apply(pack with { Options = Options(2) });
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(path));
        Assert.Equal(2, transfers);
    }

    [Fact]
    public async Task InstallsMoreThan256BundledFilesWithTheirPathsAndReusesVerifiedArchives()
    {
        var entries = Enumerable.Range(0, 300).Select(i => ($"config/nested/{i:D3}.txt", i.ToString()));
        var defaults = Bundle("config.zip", entries);
        var extras = Bundle("extras.zip",
            [("emotes/Fast Turn.emotecraft", "demo"), ("TrashSlotSaveState.json", "{}"), ("options.txt", "keys")]);
        var pack = new ClientPack("fabric", "0.20.1", []) { UseReleaseAssets = true, Bundles = [defaults, extras] };
        var sync = new ModSynchronizer(this);
        Task Apply(ClientPack snapshot) => sync.SynchronizeAsync(root.FullName, snapshot, progress, Token, "arkeology");

        await Apply(pack);
        Assert.Equal(300, Directory.GetFiles(Path.Combine(root.FullName, "config", "nested")).Length);
        Assert.Equal("299", File.ReadAllText(Path.Combine(root.FullName, "config", "nested", "299.txt")));
        Assert.Equal("demo", File.ReadAllText(Path.Combine(root.FullName, "emotes", "Fast Turn.emotecraft")));
        Assert.Equal("{}", File.ReadAllText(Path.Combine(root.FullName, "TrashSlotSaveState.json")));
        Assert.Equal("keys", File.ReadAllText(Path.Combine(root.FullName, "options.txt")));

        await Apply(pack);
        Assert.Equal(2, transfers);
        File.WriteAllText(Path.Combine(root.FullName, "config", "nested", "001.txt"), "ajuste personal");
        await Apply(pack with { Bundles = [Bundle("config.zip", [("config/nested/000.txt", "nuevo")])] });
        Assert.Equal(3, transfers);
        Assert.Equal("nuevo", File.ReadAllText(Path.Combine(root.FullName, "config", "nested", "000.txt")));
        Assert.Equal("ajuste personal", File.ReadAllText(Path.Combine(root.FullName, "config", "nested", "001.txt")));
        Assert.False(File.Exists(Path.Combine(root.FullName, "config", "nested", "299.txt")));
        Assert.False(File.Exists(Path.Combine(root.FullName, "emotes", "Fast Turn.emotecraft")));
        Assert.False(File.Exists(Path.Combine(root.FullName, "TrashSlotSaveState.json")));
        Assert.Equal("keys", File.ReadAllText(Path.Combine(root.FullName, "options.txt")));
    }

    [Theory]
    [InlineData("../escape.txt")]
    [InlineData("/config/escape.txt")]
    [InlineData("config\\escape.txt")]
    [InlineData("config/AUX.txt")]
    [InlineData("logs/latest.log")]
    [InlineData("mods/indirect.jar")]
    [InlineData("extras/install.ps1")]
    public async Task RejectsUnsafePathsInSignedBundleBeforeApplyingFiles(string path)
    {
        var bundle = Bundle("extras.zip", [("config/valid.txt", "staged"), (path, "unsafe")]);
        var pack = new ClientPack("fabric", "0.20.1", []) { UseReleaseAssets = true, Bundles = [bundle] };
        await Assert.ThrowsAsync<InvalidDataException>(() => new ModSynchronizer(this)
            .SynchronizeAsync(root.FullName, pack, progress, Token, "arkeology"));
        Assert.False(File.Exists(Path.Combine(root.FullName, "config", "valid.txt")));
        Assert.Empty(root.GetDirectories(".gcraft-stage-*"));
    }

    [Fact]
    public async Task RejectsCaseInsensitiveDuplicatesAcrossSignedBundles()
    {
        var first = Bundle("first.zip", [("config/demo.txt", "one")]);
        var second = Bundle("second.zip", [("config/DEMO.txt", "two")]);
        var pack = new ClientPack("fabric", "0.20.1", []) { UseReleaseAssets = true, Bundles = [first, second] };
        await Assert.ThrowsAsync<InvalidDataException>(() => new ModSynchronizer(this)
            .SynchronizeAsync(root.FullName, pack, progress, Token, "arkeology"));
        Assert.False(File.Exists(Path.Combine(root.FullName, "config", "demo.txt")));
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
