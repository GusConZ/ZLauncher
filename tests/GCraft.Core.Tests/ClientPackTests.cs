using GCraft.Core.Catalog;
using Xunit;

namespace GCraft.Core.Tests;

public sealed class ClientPackTests
{
    private static readonly ClientMod Mod = new("test-1.jar", "https://cdn.modrinth.com/data/Ab/versions/Cd/test-1.jar",
        100, new string('a', 64));

    [Theory]
    [InlineData("fabric", "0.20.1")]
    [InlineData("forge", "52.1.20")]
    public void OnlyPinnedVersionsAndExactFiles(string loader, string version)
    {
        var pack = new ClientPack(loader, version, [Mod]);
        pack.Validate("1.21.1");
        Assert.Throws<InvalidDataException>(() => pack.Validate("1.20.1"));
        Assert.Throws<InvalidDataException>(() => (pack with { Version = "latest" }).Validate("1.21.1"));
        Assert.Throws<InvalidDataException>(() => (pack with { Mods = [Mod, Mod] }).Validate("1.21.1"));
    }

    [Theory]
    [InlineData("../other.jar")]
    [InlineData("NUL.jar")]
    [InlineData("COM1.jar")]
    [InlineData("test.ps1")]
    [InlineData("test.jar:evil.jar")]
    public void RejectsDangerousFileNames(string file)
    {
        var pack = new ClientPack("fabric", "0.20.1", [Mod with { File = file, Url = Mod.Url.Replace(Mod.File, file) }]);
        Assert.Throws<InvalidDataException>(() => pack.Validate("1.21.1"));
    }

    [Theory]
    [InlineData("test.jar")]
    [InlineData("../test.zip")]
    [InlineData("nul.zip")]
    [InlineData("test.exe")]
    public void RejectsUnsafeExtraFiles(string file)
    {
        var item = Mod with { File = file, Url = Mod.Url.Replace(Mod.File, file) };
        var pack = new ClientPack("fabric", "0.20.1", []) { ShaderPacks = [item] };
        Assert.Throws<InvalidDataException>(() => pack.Validate("1.21.1"));
    }

    [Fact]
    public void ConfigRequiresCatalogOrigin()
    {
        var file = Mod with { File = "test.json", Url = Mod.Url.Replace(Mod.File, "test.json") };
        var pack = new ClientPack("fabric", "0.20.1", []) { Configs = [file] };
        Assert.Throws<InvalidDataException>(() => pack.Validate("1.21.1"));
    }

    [Fact]
    public void RejectsUntrustedOriginsOversizedDownloadsAndInvalidDigests()
    {
        foreach (var invalid in new[] { Mod with { Size = 0 }, Mod with { Size = long.MaxValue },
            Mod with { Sha256 = "not-a-digest" }, Mod with { Url = Mod.Url.Replace("https:", "http:") },
            Mod with { Url = Mod.Url.Replace(".com/", ".com.evil/") }, Mod with { Url = Mod.Url + "?test" } })
            Assert.Throws<InvalidDataException>(() => new ClientPack("forge", "52.1.20", [invalid]).Validate("1.21.1"));
    }
}
