using System.Security.Cryptography;
using System.Text;
using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;
using GCraft.Minecraft.Installation;
using GCraft.Minecraft.Modpacks;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class SignedRuntimeFilesTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RequiresTheExactProfileBytesAndTrustedSignature()
    {
        using var publisher = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var data = Encoding.UTF8.GetBytes("""{"schema":1}""");
        var url = RuntimeProfiles.BaseUrl + Convert.ToHexStringLower(SHA256.HashData(data)) + ".json";
        var signature = publisher.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        var source = new FixtureSource(data, signature);
        var reader = new SignedRuntimeFiles(source, Convert.ToBase64String(publisher.ExportSubjectPublicKeyInfo()));
        var untrusted = new SignedRuntimeFiles(source, Convert.ToBase64String(other.ExportSubjectPublicKeyInfo()));
        Assert.Equal(data, (await reader.ReadAsync(url, 1024, Token)).Data);
        await Assert.ThrowsAsync<InvalidDataException>(() => untrusted.ReadAsync(url, 1024, Token));
        await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadAsync(url.Replace("GusConZ", "elsewhere"), 1024, Token));
        source.Data = Encoding.UTF8.GetBytes("""{"schema":2}""");
        await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadAsync(url, 1024, Token));
    }

    [Fact]
    public void ProfileCannotAddAJavaAgentOrUseAnUnapprovedInstaller()
    {
        var hash = new string('a', 64);
        var urls = new RuntimeProfiles(RuntimeProfiles.BaseUrl + hash + ".json", RuntimeProfiles.BaseUrl + hash + ".json");
        var pack = new ClientPack("fabric", "0.20.1", []) { RuntimeProfiles = urls };
        var source = new FixtureSource([], []);
        var library = new LoaderLibrary("net.fabricmc:fabric-loader:0.20.1",
            "net/fabricmc/fabric-loader/0.20.1/fabric-loader-0.20.1.jar", 1, hash,
            "https://maven.fabricmc.net/net/fabricmc/fabric-loader/0.20.1/fabric-loader-0.20.1.jar", true);
        var profile = new SignedLoaderProfile(1, "26.2", "fabric", "0.20.1",
            "net.fabricmc.loader.impl.launch.knot.KnotClient", [], [], [library], null);
        pack.Validate("26.2");
        profile.Validate("26.2", pack, source);
        Assert.Throws<InvalidDataException>(() =>
            (profile with { JvmArguments = ["-javaagent:other.jar"] }).Validate("26.2", pack, source));
        Assert.Throws<InvalidDataException>(() => (profile with
        {
            Installer = new LoaderExecutable("https://maven.fabricmc.net/unrelated.jar", 1, hash)
        }).Validate("26.2", pack, source));
        Assert.Throws<InvalidDataException>(() => (profile with { Version = "0.20.2" }).Validate("26.2", pack, source));
    }

    [Theory]
    [InlineData("fabric", "0.20.2", "net.fabricmc.loader.impl.launch.knot.KnotClient",
        "net/fabricmc/fabric-loader/0.20.2/fabric-loader-0.20.2.jar", "https://maven.fabricmc.net/", null)]
    [InlineData("forge", "52.1.21", "net.minecraftforge.bootstrap.ForgeBootstrap",
        "net/minecraftforge/forge/1.21.1-52.1.21/forge-1.21.1-52.1.21-universal.jar", "https://maven.minecraftforge.net/",
        "https://maven.minecraftforge.net/net/minecraftforge/forge/1.21.1-52.1.21/forge-1.21.1-52.1.21-installer.jar")]
    [InlineData("neoforge", "21.1.210", "cpw.mods.bootstraplauncher.BootstrapLauncher",
        "net/neoforged/neoforge/21.1.210/neoforge-21.1.210-universal.jar", "https://maven.neoforged.net/releases/",
        "https://maven.neoforged.net/releases/net/neoforged/neoforge/21.1.210/neoforge-21.1.210-installer.jar")]
    public async Task Minecraft1211AcceptsOtherLoaderVersionsOnlyWithASignedProfile(string loader, string version,
        string mainClass, string path, string origin, string? installerUrl)
    {
        const string minecraft = "1.21.1";
        var hash = new string('a', 64);
        var library = new LoaderLibrary($"test:{loader}:{version}", path, 1, hash, origin + path, true);
        var profile = new SignedLoaderProfile(1, minecraft, loader, version, mainClass, [], [], [library],
            installerUrl is null ? null : new LoaderExecutable(installerUrl, 1, hash));
        var data = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(profile, System.Text.Json.JsonSerializerOptions.Web);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var source = new FixtureSource(data, key.SignData(data, HashAlgorithmName.SHA256));
        var reader = new SignedRuntimeFiles(source, Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
        var url = RuntimeProfiles.BaseUrl + Convert.ToHexStringLower(SHA256.HashData(data)) + ".json";
        var pack = new ClientPack(loader, version, []);
        Assert.False(pack.Supports(minecraft));
        var signedPack = pack with { RuntimeProfiles = new(RuntimeProfiles.BaseUrl + hash + ".json", url) };
        signedPack.Validate(minecraft);
        Assert.Equal(version, (await SignedLoaderProfile.ReadAsync(reader, url, minecraft, signedPack, source, Token)).Version);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            SignedLoaderProfile.ReadAsync(reader, url, minecraft, signedPack with { Version = version + ".1" }, source, Token));
    }

    private sealed class FixtureSource(byte[] data, byte[] signature) : IInstallationSource
    {
        public byte[] Data { get; set; } = data;
        public bool IsAllowed(Uri source) => source.Scheme == "https";
        public Task<Stream> OpenReadAsync(Uri source, CancellationToken token) =>
            Task.FromResult<Stream>(new MemoryStream(source.AbsolutePath.EndsWith(".sig") ? signature : Data));
    }
}
