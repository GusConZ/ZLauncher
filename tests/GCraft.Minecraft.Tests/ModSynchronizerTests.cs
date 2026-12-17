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

    public bool IsAllowed(Uri uri) => files.ContainsKey(uri.AbsoluteUri);
    public Task<Stream> OpenReadAsync(Uri uri, CancellationToken token)
    {
        transfers++;
        return Task.FromResult<Stream>(new MemoryStream(files[uri.AbsoluteUri]));
    }
    public void Dispose() => root.Delete(true);
}
