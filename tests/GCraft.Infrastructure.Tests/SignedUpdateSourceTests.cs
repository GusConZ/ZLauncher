using System.Security.Cryptography;
using System.Text.Json;
using System.Net;
using GCraft.Infrastructure.Updates;
using Velopack;
using Velopack.Locators;
using Xunit;

namespace GCraft.Infrastructure.Tests;

public sealed class SignedUpdateSourceTests : IDisposable
{
    private const string Name = "ZLauncher-0.12.1-win-x64-full.nupkg";
    private static readonly byte[] Package = [1, 2, 3, 4];
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("zl-feed-");
    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private string Index => Path.Combine(root.FullName, "releases.win-x64.json");
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private SignedUpdateSource Create(string file = Name)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Assets = new[] { new { PackageId = "ZLauncher", Version = "0.12.1", Type = "Full",
                FileName = file, Size = Package.Length, SHA256 = Convert.ToHexString(SHA256.HashData(Package)) } }
        });
        WriteSignedIndex(data);
        File.WriteAllBytes(Path.Combine(root.FullName, Name), Package);
        return new SignedUpdateSource(root.FullName, Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()), Token);
    }

    private void WriteSignedIndex(byte[] data)
    {
        File.WriteAllBytes(Index, data);
        File.WriteAllBytes(Index + ".sig",
            key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }

    [Fact]
    public async Task AcceptsSignedFeedAndCopiesOnlyTheVerifiedPackage()
    {
        var source = Create();
        var asset = Assert.Single((await ReadAsync(source)).Assets);
        var stage = Path.Combine(root.FullName, "stage.tmp");

        await source.DownloadReleaseEntry(null!, asset, stage, _ => { }, Token);
        await SignedUpdateSource.VerifyStagedAsync(root.FullName, asset, Token);

        Assert.Equal(Package, File.ReadAllBytes(stage));
    }

    [Theory]
    [InlineData("0.12.1", false)]
    [InlineData("0.12.0", true)]
    public async Task UpdateNotifiesOnlyForANewerSignedReleaseAndWaitsBeforeDownloading(string installed, bool newer)
    {
        Create();
        var packages = root.CreateSubdirectory("installed-packages").FullName;
        var locator = new TestVelopackLocator("ZLauncher", installed, packages, root.FullName, root.FullName,
            Path.Combine(root.FullName, "unused.exe"), channel: "win-x64");
        var updater = new VelopackLauncherUpdater(root.FullName,
            Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()), locator);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var offered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var operation = updater.ApplyIfAvailableAsync(async token =>
        {
            offered.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        }, new Progress<int>(), cancellation.Token);

        if (newer)
        {
            Assert.Same(offered.Task, await Task.WhenAny(offered.Task, operation).WaitAsync(TimeSpan.FromSeconds(10), Token));
            Assert.False(operation.IsCompleted);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        }
        else
        {
            await operation;
            Assert.False(offered.Task.IsCompleted);
        }
        Assert.Empty(Directory.EnumerateFiles(packages, "*.nupkg"));
    }

    [Fact]
    public async Task ReadsSignedReleaseThroughGitHubAndItsAssetCdn()
    {
        Create();
        using var handler = new GitHubHandler(root.FullName);
        using var client = new HttpClient(handler);
        var source = new SignedUpdateSource(new GitHubReleaseFiles("GusConZ/ZLauncher", client),
            Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()), Token);
        var asset = Assert.Single((await ReadAsync(source)).Assets);
        var stage = Path.Combine(root.FullName, "github.tmp");
        await source.DownloadReleaseEntry(null!, asset, stage, _ => { }, Token);

        Assert.Equal(Package, File.ReadAllBytes(stage));
        Assert.Equal(9, handler.Requests);
    }

    [Theory]
    [InlineData("https://external.test/file")]
    [InlineData("https://github.com/other/ZLauncher/releases/download/v0.12.1/releases.win-x64.json")]
    [InlineData("http://release-assets.githubusercontent.com/file")]
    public async Task RejectsRedirectsOutsideTheExpectedRelease(string address)
    {
        using var client = new HttpClient(new GitHubHandler(root.FullName, address));
        var source = new SignedUpdateSource(new GitHubReleaseFiles("GusConZ/ZLauncher", client),
            Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()), Token);
        await Assert.ThrowsAsync<InvalidDataException>(() => ReadAsync(source));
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

    [Theory]
    [InlineData("\"Assets\":", "\"Assets\":[],\"Assets\":")]
    [InlineData("\"Size\":4", "\"size\":1,\"Size\":4")]
    public async Task RejectsAmbiguousPropertiesEvenWhenSigned(string original, string replacement)
    {
        var source = Create();
        var json = File.ReadAllText(Index).Replace(original, replacement, StringComparison.Ordinal);
        WriteSignedIndex(System.Text.Encoding.UTF8.GetBytes(json));

        await Assert.ThrowsAsync<InvalidDataException>(() => ReadAsync(source));
    }

    [Theory]
    [InlineData("ZLauncher-0.12.2-win-x64-full.nupkg")]
    [InlineData("ZLauncher-0.12.1-win-arm64-full.nupkg")]
    public async Task RequiresPackageNameToMatchSignedVersionAndChannel(string file)
    {
        var source = Create(file);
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
            SignedUpdateSource.VerifyStagedAsync(root.FullName, asset, Token));
    }

    private static Task<VelopackAssetFeed> ReadAsync(SignedUpdateSource source) =>
        source.GetReleaseFeed(null!, "ZLauncher", "win-x64");

    private sealed class GitHubHandler(string folder, string? invalidRedirect = null) : HttpMessageHandler
    {
        internal int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var uri = request.RequestUri!;
            var name = uri.Segments[^1];
            if (uri.Host == "release-assets.githubusercontent.com")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(File.ReadAllBytes(Path.Combine(folder, name)))
                });

            var target = invalidRedirect ?? (uri.AbsolutePath.Contains("/latest/", StringComparison.Ordinal)
                ? $"https://github.com/GusConZ/ZLauncher/releases/download/v0.12.1/{name}"
                : $"https://release-assets.githubusercontent.com/assets/{name}?token=fixture");
            var redirect = new HttpResponseMessage(HttpStatusCode.Found);
            redirect.Headers.Location = new Uri(target);
            return Task.FromResult(redirect);
        }
    }

    public void Dispose()
    {
        key.Dispose();
        root.Delete(recursive: true);
    }
}
