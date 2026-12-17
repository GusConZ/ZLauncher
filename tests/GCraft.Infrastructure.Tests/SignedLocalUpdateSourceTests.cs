using System.Security.Cryptography;
using System.Text.Json;
using GCraft.Infrastructure.Updates;
using Velopack;
using Xunit;

namespace GCraft.Infrastructure.Tests;

public sealed class SignedLocalUpdateSourceTests : IDisposable
{
    private const string Name = "ZLauncher-0.12.1-win-x64-full.nupkg";
    private static readonly byte[] Package = [1, 2, 3, 4];
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("zl-feed-");
    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private string Index => Path.Combine(root.FullName, "releases.win-x64.json");
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private SignedLocalUpdateSource Create(string file = Name)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Assets = new[] { new { PackageId = "ZLauncher", Version = "0.12.1", Type = "Full",
                FileName = file, Size = Package.Length, SHA256 = Convert.ToHexString(SHA256.HashData(Package)) } }
        });
        File.WriteAllBytes(Index, data);
        File.WriteAllBytes(Index + ".sig",
            key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        File.WriteAllBytes(Path.Combine(root.FullName, Name), Package);
        return new SignedLocalUpdateSource(root.FullName, Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()), Token);
    }

    [Fact]
    public async Task AcceptsSignedFeedAndCopiesOnlyTheVerifiedPackage()
    {
        var source = Create();
        var asset = Assert.Single((await ReadAsync(source)).Assets);
        var stage = Path.Combine(root.FullName, "stage.tmp");

        await source.DownloadReleaseEntry(null!, asset, stage, _ => { }, Token);
        await SignedLocalUpdateSource.VerifyStagedAsync(root.FullName, asset, Token);

        Assert.Equal(Package, File.ReadAllBytes(stage));
    }

    [Fact]
    public async Task RejectsTamperedIndexEvenIfTheJsonIsStillValid()
    {
        var source = Create();
        File.AppendAllText(Index, " ");
        await Assert.ThrowsAsync<InvalidDataException>(() => ReadAsync(source));
    }

    [Fact]
    public async Task RejectsPathsOutsideTheFeedEvenWhenSigned()
    {
        var source = Create("../" + Name);
        await Assert.ThrowsAsync<InvalidDataException>(() => ReadAsync(source));
    }

    [Fact]
    public async Task DeletesATamperedDownloadAndRejectsITIfAlreadyStaged()
    {
        var source = Create();
        var asset = Assert.Single((await ReadAsync(source)).Assets);
        File.WriteAllBytes(Path.Combine(root.FullName, Name), [4, 3, 2, 1]);
        var stage = Path.Combine(root.FullName, "stage.tmp");
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            source.DownloadReleaseEntry(null!, asset, stage, _ => { }, Token));
        Assert.False(File.Exists(stage));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            SignedLocalUpdateSource.VerifyStagedAsync(root.FullName, asset, Token));
    }

    private static Task<VelopackAssetFeed> ReadAsync(SignedLocalUpdateSource source) =>
        source.GetReleaseFeed(null!, "ZLauncher", "win-x64");

    public void Dispose()
    {
        key.Dispose();
        root.Delete(recursive: true);
    }
}
