using System.Net;
using System.Security.Cryptography;
using System.Text;
using GCraft.Core.Catalog;
using GCraft.Infrastructure.Catalog;
using Xunit;

namespace GCraft.Infrastructure.Tests;

public sealed class RemoteServerCatalogTests : IDisposable
{
    private const string Url = "https://raw.githubusercontent.com/example/servers/main/catalog.json";
    private const string Document = """
        {"schema":1,"servers":[{"id":"sur","name":"Sur","host":"sur.example.org","port":25565,"minecraftVersion":"1.21.1"}]}
        """;
    private readonly string root = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly Recorder progress = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private string PublicKey => Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
    private string CacheFile => Directory.GetFiles(Path.Combine(root, "Cache"), "catalog-*.bin").Single();

    private RemoteServerCatalog Open(Transport transport, string url = Url, TimeSpan? timeout = null) =>
        new(root, url, PublicKey, transport, timeout ?? TimeSpan.FromSeconds(5));

    private Transport Signed(string json = Document)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        return new Transport
        {
            Bytes = bytes,
            Signature = key.SignData(bytes, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation)
        };
    }

    [Fact]
    public async Task IconIndexRequiresAValidSignature()
    {
        var transport = Signed("""
            {"schema":1,"icons":{"arkeology":{
            "url":"https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/servers/arkeology/icon.jpg",
            "size":3,"sha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}}}
            """);
        using var service = Open(transport);
        var index = await service.LoadIconIndexAsync(Token);
        Assert.Equal(3, index["arkeology"].Size);
        Assert.Contains(Url.Replace("catalog.json", "server-icons.json.sig"), transport.Requests);
        transport.Bytes = [.. transport.Bytes, (byte)' '];
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadIconIndexAsync(Token));
    }

    [Fact]
    public async Task IconDownloadChecksServerPathSizeAndHash()
    {
        byte[] bytes = [1, 2, 3];
        var icon = new CatalogIcon(
            "https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/servers/arkeology/icon.jpg",
            bytes.Length, Convert.ToHexString(SHA256.HashData(bytes)));
        var transport = new Transport { Bytes = bytes };
        using var service = Open(transport);
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadIconAsync("sur", icon, Token));
        Assert.Empty(transport.Requests);
        Assert.Equal(bytes, await service.LoadIconAsync("arkeology", icon, Token));
        transport.Bytes = [1, 2, 4];
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadIconAsync("arkeology", icon, Token));
        transport.Bytes = [1, 2];
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadIconAsync("arkeology", icon, Token));
    }

    [Fact]
    public async Task SignedPackRecognizesOptionalExtras()
    {
        var json = """
            {"schema":2,"servers":[{"id":"arkeology","name":"Sur","host":"sur.test","port":34929,
            "minecraftVersion":"1.21.1","pack":{"loader":"fabric","version":"0.20.1","mods":[],
            "configs":[{"file":"test.json","url":"https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/configs/test.json",
            "size":3,"sha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}],
            "resourcePacks":[],"shaderPacks":[]}}]}
            """;
        var transport = Signed(json);
        using var service = Open(transport);
        var result = await service.LoadAsync(progress, Token);
        Assert.Equal("test.json", Assert.Single(Assert.Single(result.Catalog.Servers).Pack!.Configs).File);
        transport.Bytes = Encoding.UTF8.GetBytes(json.Replace("test.json", "other.json"));
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadAsync(progress, Token));
    }

    [Fact]
    public async Task LocalAuthorizationAndReleaseNamespaceAreCoveredByTheCatalogSignature()
    {
        var hash = new string('a', 64);
        var url = $"{CatalogReleaseAssets.BaseUrl}otra-zona-{new string('1', 32)}/bundles-{hash}.zip";
        var json = $$$"""
            {"schema":2,"servers":[{"id":"otra-zona","name":"Otra zona","host":"otra.test","port":25565,
            "minecraftVersion":"1.21.1","allowLocalProfiles":true,"pack":{"loader":"vanilla","version":null,
            "mods":[],"useReleaseAssets":true,"bundles":[{"file":"extras.zip","url":"{{{url}}}","size":30,"sha256":"{{{hash}}}"}]}}]}
            """;
        var transport = Signed(json);
        using var service = Open(transport);
        var server = Assert.Single((await service.LoadAsync(progress, Token)).Catalog.Servers);
        Assert.True(server.AcceptsLocalProfiles());
        Assert.Equal(url, Assert.Single(server.Pack!.Bundles).Url);

        transport.Bytes = Encoding.UTF8.GetBytes(json.Replace("\"allowLocalProfiles\":true", "\"allowLocalProfiles\":false"));
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadAsync(progress, Token));
        using var mixedPack = Open(Signed(json.Replace("/otra-zona-", "/arkeology-")));
        await Assert.ThrowsAsync<InvalidDataException>(() => mixedPack.LoadAsync(progress, Token));
    }

    [Fact]
    public async Task SignatureCoversReleaseBundlesAndOldCatalogsMayOmitThem()
    {
        const string prior = """
            {"schema":2,"servers":[{"id":"arkeology","name":"Arkeology","host":"sur.test","port":34929,
            "minecraftVersion":"1.21.1","pack":{"loader":"fabric","version":"0.20.1","mods":[],"useReleaseAssets":true}}]}
            """;
        var digest = new string('a', 64);
        var url = $"{CatalogReleaseAssets.BaseUrl}arkeology-{new string('1', 32)}/bundles-{digest}.zip";
        var updated = prior.Replace("\"useReleaseAssets\":true",
            $$""" "useReleaseAssets":true,"bundles":[{"file":"defaults.zip","url":"{{url}}","size":40,"sha256":"{{digest}}"}] """);

        using var legacy = Open(Signed(prior));
        Assert.Empty(Assert.Single((await legacy.LoadAsync(progress, Token)).Catalog.Servers).Pack!.Bundles);
        var transport = Signed(updated);
        using var service = Open(transport);
        var pack = Assert.Single((await service.LoadAsync(progress, Token)).Catalog.Servers).Pack!;
        Assert.Equal(url, Assert.Single(pack.Bundles).Url);
        transport.Bytes = Encoding.UTF8.GetBytes(updated.Replace("defaults.zip", "changed.zip"));
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadAsync(progress, Token));
    }

    [Fact]
    public async Task SignatureCoversLoaderAndModListAndCacheKeepsThem()
    {
        var json = """
            {"schema":2,"servers":[{"id":"arkeology","name":"Sur","host":"sur.test","port":34929,
            "minecraftVersion":"1.21.1","pack":{"loader":"fabric","version":"0.20.1","mods":[
            {"file":"test.jar","url":"https://cdn.modrinth.com/data/a/versions/b/test.jar","size":3,
            "sha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}]}}]}
            """;
        var transport = Signed(json);
        using var service = Open(transport);
        var result = await service.LoadAsync(progress, Token);
        Assert.Equal("test.jar", Assert.Single(Assert.Single(result.Catalog.Servers).Pack!.Mods).File);
        transport.Bytes = Encoding.UTF8.GetBytes(json.Replace("34929", "34930"));
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadAsync(progress, Token));
        transport.Bytes = Encoding.UTF8.GetBytes(json.Replace("test.jar", "otro.jar"));
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadAsync(progress, Token));
        using var incompatible = Open(Signed(json.Replace("0.20.1", "0.20.0")));
        await Assert.ThrowsAsync<InvalidDataException>(() => incompatible.LoadAsync(progress, Token));
        using var offline = Open(new Transport { Status = HttpStatusCode.ServiceUnavailable });
        var cached = await offline.LoadAsync(progress, Token);
        Assert.Equal(CatalogOrigin.Cache, cached.Origin);
        Assert.Equal("test.jar", Assert.Single(Assert.Single(cached.Catalog.Servers).Pack!.Mods).File);
    }

    [Fact]
    public async Task DownloadsOnlyConfiguredPairAndVerifiesBeforeSaving()
    {
        var transport = Signed();
        using var service = Open(transport);
        var result = await service.LoadAsync(progress, Token);
        Assert.Equal(CatalogOrigin.Remote, result.Origin);
        Assert.Equal("Sur", Assert.Single(result.Catalog.Servers).Name);
        Assert.Equal([Url, Url + ".sig"], transport.Requests);
        Assert.Equal([CatalogStage.Downloading, CatalogStage.DownloadingSignature, CatalogStage.Verifying], progress.Stages);
        Assert.True(File.Exists(CacheFile));
    }

    [Fact]
    public async Task StartsSignatureRequestWhileTheCatalogResponseIsPending()
    {
        var transport = Signed();
        transport.WaitForSignature = true;
        using var service = Open(transport);

        var result = await service.LoadAsync(progress, Token);

        Assert.Equal(CatalogOrigin.Remote, result.Origin);
        Assert.Equal([Url, Url + ".sig"], transport.Requests);
    }

    [Theory]
    [InlineData("http://raw.githubusercontent.com/org/repo/main/test.json")]
    [InlineData("https://raw.githubusercontent.com.other.org/org/repo/main/test.json")]
    [InlineData("https://raw.githubusercontent.com@other.org/org/repo/main/test.json")]
    [InlineData("https://raw.githubusercontent.com:8080/org/repo/main/test.json")]
    [InlineData("https://raw.githubusercontent.com/org/repo/../test.json")]
    [InlineData("https://raw.githubusercontent.com/org/repo/%2e%2e/test.json")]
    [InlineData(Url + "?test.json")]
    [InlineData(Url + "#test.json")]
    public void RejectsUntrustedOriginsAndAmbiguousPaths(string url) =>
        Assert.Throws<InvalidDataException>(() => new RemoteServerCatalog(root, url, PublicKey));

    [Fact]
    public void RequiresPublicKeyFromExpectedCurve()
    {
        using var wrong = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        Assert.Throws<InvalidDataException>(() => new RemoteServerCatalog(root, Url, "invalid"));
        Assert.Throws<InvalidDataException>(() => new RemoteServerCatalog(root, Url,
            Convert.ToBase64String(wrong.ExportSubjectPublicKeyInfo())));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"schema":2,"servers":[]}""")]
    [InlineData("""{"schema":1,"schema":1,"servers":[]}""")]
    [InlineData("""{"schema":1,"servers":[],"command":"anything"}""")]
    [InlineData("""{"schema":1,"servers":null}""")]
    [InlineData("""{"schema":1,"servers":[null]}""")]
    [InlineData("""{"schema":1,"servers":[{}]}""")]
    [InlineData("""{"schema":1,"servers":[{"id":"s","name":null,"host":"s.example.org","port":25565,"minecraftVersion":"1.21.1"}]}""")]
    public async Task InvalidSignedDocumentsAreNotCached(string json)
    {
        using var service = Open(Signed(json));
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadAsync(progress, Token));
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public async Task InvalidSignaturePreservesCacheAndOfflineReadVerifiesItAgain()
    {
        var transport = Signed();
        using var service = Open(transport);
        await service.LoadAsync(progress, Token);
        var previous = await File.ReadAllBytesAsync(CacheFile, Token);
        transport.Signature[0] ^= 1;
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadAsync(progress, Token));
        Assert.Equal(previous, await File.ReadAllBytesAsync(CacheFile, Token));

        using var offline = Open(new Transport { Status = HttpStatusCode.ServiceUnavailable });
        var result = await offline.LoadAsync(progress, Token);
        Assert.Equal(CatalogOrigin.Cache, result.Origin);
        Assert.Equal("sur", Assert.Single(result.Catalog.Servers).Id);
        previous[1] ^= 1;
        await File.WriteAllBytesAsync(CacheFile, previous, Token);
        await Assert.ThrowsAsync<InvalidDataException>(() => offline.LoadAsync(progress, Token));
    }

    [Fact]
    public async Task SignedExampleReplacesCacheAndIsBoundToTheConfiguredKey()
    {
        using var original = Open(Signed());
        await original.LoadAsync(progress, Token);
        var example = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "catalog.example.json"), Token);
        using var updated = Open(Signed(example));
        var result = await updated.LoadAsync(progress, Token);
        Assert.Equal(2, result.Catalog.Servers.Count);
        using var offline = Open(new Transport { Status = HttpStatusCode.ServiceUnavailable });
        var cached = await offline.LoadAsync(progress, Token);
        Assert.Equal(result.Catalog.Servers, cached.Catalog.Servers);
        Assert.Single(Directory.GetFiles(Path.Combine(root, "Cache")));

        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var otherKey = Convert.ToBase64String(other.ExportSubjectPublicKeyInfo());
        using var changed = new RemoteServerCatalog(root, Url, otherKey, Signed(example), TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<InvalidDataException>(() => changed.LoadAsync(progress, Token));
        using var missing = new RemoteServerCatalog(root, Url, otherKey,
            new Transport { Status = HttpStatusCode.NotFound }, TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<HttpRequestException>(() => missing.LoadAsync(progress, Token));
    }

    [Fact]
    public async Task UnavailableCacheDoesNotDiscardVerifiedRemoteData()
    {
        Directory.CreateDirectory(root);
        await File.WriteAllTextAsync(Path.Combine(root, "Cache"), "preservar", Token);
        using var service = Open(Signed());
        var result = await service.LoadAsync(progress, Token);
        Assert.Equal(CatalogOrigin.RemoteWithoutCache, result.Origin);
        Assert.Equal("preservar", await File.ReadAllTextAsync(Path.Combine(root, "Cache"), Token));
    }

    [Fact]
    public async Task RedirectsCannotSelectAnotherOriginOrUseAnotherCatalogCache()
    {
        using var service = Open(Signed());
        await service.LoadAsync(progress, Token);
        var redirect = new Transport { Status = HttpStatusCode.Redirect };
        using var other = Open(redirect, Url.Replace("catalog.json", "other.json"));
        await Assert.ThrowsAsync<HttpRequestException>(() => other.LoadAsync(progress, Token));
        Assert.Equal(2, redirect.Requests.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectsOversizedPayloadsEvenWithoutContentLength(bool signature)
    {
        var transport = Signed();
        if (signature) transport.Signature = new byte[65];
        else transport.Bytes = new byte[256 * 1024 + 1];
        transport.Chunked = true;
        using var service = Open(transport);
        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadAsync(progress, Token));
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public async Task TimeoutUsesCacheButExplicitCancellationDoesNot()
    {
        using var service = Open(Signed());
        await service.LoadAsync(progress, Token);
        var transport = new Transport { Stall = true };
        using var timeout = Open(transport, timeout: TimeSpan.FromMilliseconds(100));
        Assert.Equal(CatalogOrigin.Cache, (await timeout.LoadAsync(progress, Token)).Origin);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var waiting = new Transport { Stall = true };
        using var cancellable = Open(waiting);
        var pending = cancellable.LoadAsync(progress, stop.Token);
        await waiting.Started.Task.WaitAsync(TimeSpan.FromSeconds(4), Token);
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(CatalogStage.DownloadingSignature, progress.Stages.Last());
    }

    public void Dispose()
    {
        key.Dispose();
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }

    private sealed class Recorder : IProgress<CatalogStage>
    {
        public List<CatalogStage> Stages { get; } = [];
        public void Report(CatalogStage value) => Stages.Add(value);
    }

    private sealed class Transport : HttpMessageHandler
    {
        public byte[] Bytes { get; set; } = [];
        public byte[] Signature { get; set; } = [];
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;
        public bool Chunked { get; set; }
        public bool Stall { get; init; }
        public bool WaitForSignature { get; set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private TaskCompletionSource SignatureRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<string> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var url = request.RequestUri!.AbsoluteUri;
            Requests.Add(url);
            Started.TrySetResult();
            if (Stall) await Task.Delay(Timeout.Infinite, token);
            var isSignature = url.EndsWith(".sig", StringComparison.Ordinal);
            if (isSignature) SignatureRequested.TrySetResult();
            if (WaitForSignature && !isSignature) await SignatureRequested.Task.WaitAsync(token);
            var payload = isSignature ? Signature : Bytes;
            var response = new HttpResponseMessage(Status) { Content = new ByteArrayContent(payload) };
            if (Chunked) response.Content.Headers.ContentLength = null;
            if (Status == HttpStatusCode.Redirect) response.Headers.Location = new Uri("https://other.example.org/");
            return response;
        }
    }
}
