using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GCraft.Core.Minecraft;
using GCraft.Minecraft.Installation;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class MinecraftInstallerTests : IDisposable
{
    private const string Version = "1.21.1";
    private const string Component = "java-runtime-delta";
    private const string Java = "runtime/windows-x64/" + Component;
    private const string Client = "versions/" + Version + "/" + Version;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly string root = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
    private readonly ECDsa signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly MemorySource source = new();
    private readonly IMinecraftInstaller installer;

    public MinecraftInstallerTests()
    {
        installer = new MinecraftInstaller(root, signer.ExportSubjectPublicKeyInfo(), source,
            new CmlLibVersionReader());
    }

    [Fact]
    public async Task InstallsVerifiedFilesAndPreservesAnExistingInstallation()
    {
        var reports = new List<InstallationProgress>();
        var data = Manifest();
        var result = await InstallAsync(data, reports.Add);
        Assert.Equal(Version, result.Version.Id);
        Assert.Equal(21, result.Version.JavaMajorVersion);
        Assert.Equal("javaw", await File.ReadAllTextAsync(result.JavaExecutable, Token));
        Assert.Equal("client", await File.ReadAllTextAsync(Path.Combine(result.Root, Client + ".jar"), Token));
        Assert.Equal(source.Files.Count, Directory.GetFiles(result.Root, "*", SearchOption.AllDirectories).Length);
        Assert.Equal(0, reports[0].Bytes);
        Assert.Equal(source.Files.Count, reports[^1].CompletedFiles);
        Assert.Equal(reports[^1].TotalBytes, reports[^1].Bytes);
        Assert.True(reports.Select(p => p.Bytes).SequenceEqual(reports.Select(p => p.Bytes).Order()));

        await Assert.ThrowsAsync<IOException>(() => InstallAsync(data));
        Assert.Equal(source.Files.Count, source.Requests);
        Assert.True(File.Exists(result.JavaExecutable));
    }

    [Fact]
    public async Task ExistingInstallationIsCheckedWithoutDownloadingOrReplacingAnything()
    {
        var data = Manifest();
        var result = await InstallAsync(data);
        var signature = signer.SignData(data, HashAlgorithmName.SHA256);
        var verifier = new MinecraftInstaller(root, signer.ExportSubjectPublicKeyInfo(), source,
            new CmlLibVersionReader(), verifyExisting: true);
        var reports = new List<InstallationProgress>();
        var second = await verifier.InstallAsync(data, signature, new Reporter(reports.Add), Token);
        Assert.Equal(result, second);
        Assert.All(reports, report => Assert.True(report.Verifying));
        Assert.Equal(source.Files.Count, reports[^1].CompletedFiles);

        await File.WriteAllTextAsync(result.JavaExecutable, "other", Token);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            verifier.InstallAsync(data, signature, cancellationToken: Token));
        Assert.Equal("other", await File.ReadAllTextAsync(result.JavaExecutable, Token));
        Assert.Equal(source.Files.Count, source.Requests);
    }

    [Fact]
    public async Task RejectsUntrustedSignatureBeforeAnyWrite()
    {
        var data = Manifest();
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var signature = other.SignData(data, HashAlgorithmName.SHA256);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            installer.InstallAsync(data, signature, cancellationToken: Token));
        Assert.False(Directory.Exists(root));
        Assert.Equal(0, source.Requests);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"schema":1,"schema":2}""")]
    [InlineData("""{"schema":2,"version":"1.21","javaMajor":21,"javaComponent":"java","files":[]}""")]
    [InlineData("""{"schema":1,"version":"1.21","javaMajor":21,"javaComponent":"java","files":[null]}""")]
    public async Task RejectsInvalidSignedManifest(string json)
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => InstallAsync(Encoding.UTF8.GetBytes(json)));
        Assert.False(Directory.Exists(root));
        Assert.Equal(0, source.Requests);
    }

    [Fact]
    public async Task RejectsEditedManifestEvenIfJsonIsStillValid()
    {
        var data = Manifest();
        var signature = signer.SignData(data, HashAlgorithmName.SHA256);
        byte[] edited = [.. data, (byte)' '];
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            installer.InstallAsync(edited, signature, cancellationToken: Token));
        Assert.Equal(0, source.Requests);
        Assert.False(Directory.Exists(root));
    }

    [Theory]
    [InlineData("assets/../other")]
    [InlineData("assets/CON.txt")]
    [InlineData("assets/entry:stream")]
    [InlineData("assets/a\\b")]
    [InlineData("assets/name.")]
    [InlineData("assets//abc")]
    [InlineData("C:/outside")]
    [InlineData("/absolute")]
    [InlineData("Config/local-profile.json")]
    [InlineData("libraries/LIB.jar")]
    public async Task RejectsUnsafeOrDuplicatePathsBeforeAnyDownload(string path)
    {
        source.Files.Add(path, "invalid");
        await Assert.ThrowsAsync<InvalidDataException>(() => InstallAsync(Manifest()));
        Assert.Equal(0, source.Requests);
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public async Task RejectsMissingJavaBeforeAnyDownload()
    {
        source.Files.Remove(Java + "/bin/javaw.exe");
        await Assert.ThrowsAsync<InvalidDataException>(() => InstallAsync(Manifest()));
        Assert.Equal(0, source.Requests);
    }

    [Fact]
    public async Task RejectsUnapprovedOriginBeforeAnyDownload()
    {
        var data = Manifest("https://example.invalid/");
        await Assert.ThrowsAsync<InvalidDataException>(() => InstallAsync(data));
        Assert.Equal(0, source.Requests);
    }

    [Theory]
    [InlineData("wrong!")]
    [InlineData("short")]
    [InlineData("oversized")]
    public async Task RejectsCorruptDownloadAndPreservesPreviousFiles(string received)
    {
        var data = Manifest();
        source.Files[Client + ".jar"] = received;
        var previous = Path.Combine(root, "Runtime", "previous");
        Directory.CreateDirectory(previous);
        var saved = Path.Combine(previous, "keep.txt");
        await File.WriteAllTextAsync(saved, "keep", Token);

        await Assert.ThrowsAsync<InvalidDataException>(() => InstallAsync(data));

        Assert.Equal("keep", await File.ReadAllTextAsync(saved, Token));
        Assert.Equal(previous, Assert.Single(Directory.GetDirectories(Path.Combine(root, "Runtime"))));
    }

    [Theory]
    [InlineData("version")]
    [InlineData("component")]
    [InlineData("major")]
    [InlineData("release")]
    [InlineData("malformed")]
    [InlineData("duplicate")]
    public async Task RejectsInconsistentVersionsBeforePublishing(string mismatch)
    {
        var descriptor = Client + ".json";
        source.Files[descriptor] = mismatch switch
        {
            "version" => source.Files[descriptor].Replace(Version, "1.20.1"),
            "component" => source.Files[descriptor].Replace(Component, "other-java"),
            "major" => source.Files[descriptor].Replace(":21", ":17"),
            _ => source.Files[descriptor]
        };
        if (mismatch == "release")
            source.Files[Java + "/release"] = "JAVA_VERSION=\"17.0.1\"";
        if (mismatch == "malformed")
            source.Files[Java + "/release"] = "JAVA_VERSION=\"21.bad";
        if (mismatch == "duplicate")
            source.Files[Java + "/release"] += "\nJAVA_VERSION=\"17\"";

        await Assert.ThrowsAsync<InvalidDataException>(() => InstallAsync(Manifest()));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(root, "Runtime")));
    }

    [Fact]
    public async Task NetworkFailureDoesNotPublishIncompleteFiles()
    {
        source.FailDownload = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => InstallAsync(Manifest()));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(root, "Runtime")));
    }

    [Fact]
    public async Task CancellationDuringDownloadDiscardsOnlyStaging()
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var data = Manifest();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => InstallAsync(data,
            p => { if (p.Bytes > 0) cancel.Cancel(); }, cancel.Token));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(root, "Runtime")));
    }

    private byte[] Manifest(string origin = "https://piston-data.mojang.com/") =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema = 1,
            version = Version,
            javaMajor = 21,
            javaComponent = Component,
            files = source.Files.Select(pair => new
            {
                path = pair.Key,
                url = origin + pair.Key,
                size = Encoding.UTF8.GetByteCount(pair.Value),
                sha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pair.Value)))
            })
        });

    private Task<MinecraftInstallation> InstallAsync(byte[] data,
        Action<InstallationProgress>? report = null, CancellationToken? token = null) =>
        installer.InstallAsync(data, signer.SignData(data, HashAlgorithmName.SHA256),
            report is null ? null : new Reporter(report), token ?? Token);

    private sealed class Reporter(Action<InstallationProgress> report) : IProgress<InstallationProgress>
    {
        public void Report(InstallationProgress value) => report(value);
    }

    private sealed class MemorySource : IInstallationSource
    {
        public Dictionary<string, string> Files { get; } = new()
        {
            [Client + ".json"] = """
                {"id":"1.21.1","type":"release","javaVersion":{"majorVersion":21,"component":"java-runtime-delta"}}
                """,
            [Client + ".jar"] = "client",
            [Java + "/release"] = "JAVA_VERSION=\"21.0.1\"",
            [Java + "/bin/javaw.exe"] = "javaw",
            [Java + "/bin/java.exe"] = "java",
            [Java + "/bin/server/jvm.dll"] = "jvm",
            ["libraries/lib.jar"] = "library",
            ["assets/indexes/1.json"] = "{}",
            ["assets/objects/aa/aa"] = "asset"
        };

        public int Requests { get; private set; }
        public bool FailDownload { get; set; }
        public bool IsAllowed(Uri source) => source.Host == "piston-data.mojang.com";

        public Task<Stream> OpenReadAsync(Uri source, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests++;
            if (FailDownload && Requests == 2)
                throw new HttpRequestException();
            var bytes = Encoding.UTF8.GetBytes(Files[source.AbsolutePath[1..]]);
            return Task.FromResult<Stream>(new MemoryStream(bytes));
        }
    }

    public void Dispose()
    {
        signer.Dispose();
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}
