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
    public void ConfigFolderMatchesTheCatalogEntry()
    {
        var file = new ClientMod("client.toml",
            "https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/modpacks/otro-modpack/configs/client.toml",
            40, new string('b', 64));
        var pack = new ClientPack("fabric", "0.20.1", []) { Configs = [file] };
        var server = new CatalogServer("otro-modpack", "Otro modpack", "otro.test", 25565, "1.21.1") { Pack = pack };
        Assert.Single(new ServerCatalog([server]).Servers);
        Assert.Throws<InvalidDataException>(() => new ServerCatalog([server with { Id = "arkeology" }]));
        Assert.Throws<InvalidDataException>(() => pack.Validate("1.21.1"));
    }

    [Fact]
    public void GitHubResourcePackMustBelongToTheServerAndUseTheResourcePacksFolder()
    {
        const string url = "https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/modpacks/arkeology/resourcepacks/pack.zip";
        var pack = new ClientPack("fabric", "0.20.1", []) { ResourcePacks = [new("pack.zip", url, 100, new string('a', 64))] };
        pack.Validate("1.21.1", "arkeology");

        Assert.Throws<InvalidDataException>(() => pack.Validate("1.21.1", "otro"));
        Assert.Throws<InvalidDataException>(() =>
            (pack with { ShaderPacks = pack.ResourcePacks, ResourcePacks = [] }).Validate("1.21.1", "arkeology"));
        Assert.Throws<InvalidDataException>(() => (pack with
        {
            ResourcePacks = [pack.ResourcePacks[0] with { Url = url.Replace("/resourcepacks/", "/configs/") }]
        }).Validate("1.21.1", "arkeology"));
    }

    [Fact]
    public void ReleaseAssetsAreBoundToTheirServerAndSignedCategoryAndHash()
    {
        var tag = new string('1', 32);
        var digest = new string('a', 64);
        var settings = new ClientMod("MyShader.zip.txt",
            $"{CatalogReleaseAssets.BaseUrl}arkeology-{tag}/shaderpacks-{digest}.txt", 20, digest);
        var mod = Mod with { Url = $"{CatalogReleaseAssets.BaseUrl}arkeology-{tag}/mods-{digest}.jar" };
        var pack = new ClientPack("fabric", "0.20.1", [mod]) { UseReleaseAssets = true, ShaderPacks = [settings] };
        pack.Validate("1.21.1", "arkeology");
        Assert.Throws<InvalidDataException>(() => pack.Validate("1.21.1", "otro"));
        var other = pack with
        {
            Mods = [mod with { Url = mod.Url.Replace("/arkeology-", "/otra-zona-") }],
            ShaderPacks = [settings with { Url = settings.Url.Replace("/arkeology-", "/otra-zona-") }]
        };
        other.Validate("1.21.1", "otra-zona");
        Assert.Throws<InvalidDataException>(() => other.Validate("1.21.1", "arkeology"));
        Assert.Throws<InvalidDataException>(() => other.Validate("1.21.1"));
        Assert.False(CatalogReleaseAssets.IsAssetUrl(mod.Url.Replace("/arkeology-", "/otro--")));
        Assert.Throws<InvalidDataException>(() => (pack with { Mods = [Mod] }).Validate("1.21.1", "arkeology"));
        Assert.Throws<InvalidDataException>(() => (pack with { Configs = [settings] }).Validate("1.21.1", "arkeology"));
        Assert.Throws<InvalidDataException>(() =>
            (pack with { Mods = [mod with { Sha256 = new string('b', 64) }] }).Validate("1.21.1", "arkeology"));
    }

    [Fact]
    public void ReleaseConfigsPreserveNestedJson5PathsButRejectEscapesAndFileDirectoryCollisions()
    {
        var digest = new string('a', 64);
        var url = $"{CatalogReleaseAssets.BaseUrl}arkeology-{new string('1', 32)}/configs-{digest}.json5";
        var file = new ClientMod("yosbr/config/capes.json5", url, 20, digest);
        var pack = new ClientPack("fabric", "0.20.1", []) { UseReleaseAssets = true, Configs = [file] };
        pack.Validate("1.21.1", "arkeology");

        foreach (var path in new[] { "../capes.json5", "/capes.json5", "a//capes.json5", "a/COM1/capes.json5", "a./capes.json5" })
            Assert.Throws<InvalidDataException>(() =>
                (pack with { Configs = [file with { File = path }] }).Validate("1.21.1", "arkeology"));
        Assert.Throws<InvalidDataException>(() =>
            (pack with { Configs = [file, file with { File = file.File + "/nested.json5" }] })
                .Validate("1.21.1", "arkeology"));
    }

    [Fact]
    public void ReleaseSnapshotAllowsExactRootOptionsAndShaderNamesWithSpaces()
    {
        var tag = new string('1', 32);
        var digest = new string('a', 64);
        var prefix = $"{CatalogReleaseAssets.BaseUrl}arkeology-{tag}/";
        var options = new ClientMod("options.txt", prefix + $"root-{digest}.txt", 20, digest);
        var shader = new ClientMod("Mellow v3.5.1.zip", prefix + $"shaderpacks-{digest}.zip", 20, digest);
        var pack = new ClientPack("fabric", "0.20.1", []) { UseReleaseAssets = true, Options = options, ShaderPacks = [shader] };
        pack.Validate("1.21.1", "arkeology");
        Assert.Throws<InvalidDataException>(() =>
            (pack with { Options = options with { File = "servers.dat" } }).Validate("1.21.1", "arkeology"));
        Assert.Throws<InvalidDataException>(() =>
            (pack with { ShaderPacks = [shader with { File = "NUL .zip" }] }).Validate("1.21.1", "arkeology"));
    }

    [Fact]
    public void CatalogSelectsOnlyVerifiedRuntimeCombinations()
    {
        new ClientPack("vanilla", null, []).Validate("1.21");
        new ClientPack("vanilla", null, []).Validate("1.21.1");
        new ClientPack("neoforge", "21.1.209", []).Validate("1.21.1");
        Assert.Throws<InvalidDataException>(() => new ClientPack("vanilla", null, [Mod]).Validate("1.21"));
        Assert.Throws<InvalidDataException>(() => new ClientPack("vanilla", "1.21", []).Validate("1.21"));
        Assert.Throws<InvalidDataException>(() => new ClientPack("neoforge", "21.1.209", []).Validate("1.21"));
        Assert.Throws<InvalidDataException>(() => new ClientPack("neoforge", "21.1.210", []).Validate("1.21.1"));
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
