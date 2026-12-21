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

    private sealed class FixtureSource(byte[] data, byte[] signature) : IInstallationSource
    {
        public byte[] Data { get; set; } = data;
        public bool IsAllowed(Uri source) => source.Scheme == "https";
        public Task<Stream> OpenReadAsync(Uri source, CancellationToken token) =>
            Task.FromResult<Stream>(new MemoryStream(source.AbsolutePath.EndsWith(".sig") ? signature : Data));
    }
}
