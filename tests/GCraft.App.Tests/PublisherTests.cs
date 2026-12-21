using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GCraft.Publisher;
using Xunit;

namespace GCraft.App.Tests;

public sealed class PublisherTests : IDisposable
{
    private readonly string workspace = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("fabric", "0.20.1")]
    [InlineData("vanilla", "")]
    public async Task PreparesSignedCatalogAndIconAndOnlyStagesChanges(string loader, string version)
    {
        var catalog = Directory.CreateDirectory(Path.Combine(workspace, "catalog")).FullName;
        var instance = Directory.CreateDirectory(Path.Combine(workspace, "minecraft")).FullName;
        var keyFile = Path.Combine(workspace, "publisher.dpapi");
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var keyBytes = key.ExportPkcs8PrivateKey();
        try
        {
            File.WriteAllBytes(keyFile, ProtectedData.Protect(keyBytes, null, DataProtectionScope.CurrentUser));
        }
        finally { CryptographicOperations.ZeroMemory(keyBytes); }
        var publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        var starting = JsonSerializer.SerializeToUtf8Bytes(new { schema = 1, servers = Array.Empty<object>() });
        File.WriteAllBytes(Path.Combine(catalog, "catalog.json"), starting);
        File.WriteAllBytes(Path.Combine(catalog, "catalog.json.sig"), key.SignData(starting, HashAlgorithmName.SHA256));

        Directory.CreateDirectory(Path.Combine(instance, "config", "nested"));
        Directory.CreateDirectory(Path.Combine(instance, "mods"));
        File.WriteAllText(Path.Combine(instance, "config", "nested", "settings.json5"), "{}");
        if (loader == "fabric")
            File.WriteAllText(Path.Combine(instance, "mods", "example.jar"), "Contenido de prueba sin ejecutar");
        File.WriteAllText(Path.Combine(instance, "config", "secret.txt"), "excluido");
        File.WriteAllText(Path.Combine(instance, ".zlauncherignore"), "config/**/secret.txt\n");
        File.WriteAllText(Path.Combine(instance, "PublicarModpack.exe"), "excluido");
        File.WriteAllText(Path.Combine(instance, "options.txt"), "control");
        new PublisherSettings("prueba").Save(instance);
        WritePng(Path.Combine(instance, "icon.png"));

        var publisher = new PublisherCatalog(publicKey);
        var progress = new Progress<string>();
        var server = PublisherCatalog.NewServer("prueba", "Prueba", "minecraft.test:25000", "1.21.1",
            loader, version, "", "", true);
        var plan = await publisher.PrepareAsync(publisher.Read(catalog, ""), server, true, instance,
            keyFile, Path.Combine(workspace, "first"), progress, Token);
        Assert.Contains("servers/prueba/icon.png", plan.Paths);
        Assert.Equal(loader == "fabric" ? 3 : 2, plan.Assets.Count);
        var zipped = plan.Assets.Where(asset => asset.EndsWith(".zip", StringComparison.Ordinal)).SelectMany(asset =>
        {
            using var archive = ZipFile.OpenRead(asset);
            return archive.Entries.Select(entry => entry.FullName).ToArray();
        }).Order(StringComparer.Ordinal);
        Assert.Equal(new[] { "config/nested/settings.json5", "options.txt" }, zipped);

        Apply(plan);
        var result = publisher.Read(catalog, "");
        Assert.True(Assert.Single(result.Servers).AcceptsLocalProfiles());
        Assert.Equal(25000, result.Servers[0].Port);
        Assert.Equal(PublisherCatalog.Hash(File.ReadAllBytes(Path.Combine(instance, "icon.png"))), result.Icons["prueba"].Sha256);
        var unchanged = await publisher.PrepareAsync(result, result.Servers[0], false, instance,
            keyFile, Path.Combine(workspace, "same"), progress, Token);
        Assert.False(unchanged.HasChanges);
        Assert.Empty(unchanged.Assets);

        File.AppendAllText(Path.Combine(instance, "config", "nested", "settings.json5"), "\n");
        var changed = await publisher.PrepareAsync(result, result.Servers[0], false, instance,
            keyFile, Path.Combine(workspace, "changed"), progress, Token);
        Assert.Single(changed.Assets);
        Assert.DoesNotContain("server-icons.json", changed.Paths);
        Apply(changed);
        var updated = publisher.Read(catalog, "");
        Assert.Equal(result.Servers[0].Pack!.Mods.Select(mod => mod.Url), updated.Servers[0].Pack!.Mods.Select(mod => mod.Url));
    }

    [Fact]
    public void SettingsArePerInstanceAndUnsupportedPersonalFilesRequireExclusion()
    {
        var first = Directory.CreateDirectory(Path.Combine(workspace, "a")).FullName;
        var second = Directory.CreateDirectory(Path.Combine(workspace, "b")).FullName;
        new PublisherSettings("prueba").Save(first);
        Assert.Equal("prueba", PublisherSettings.Load(first).ServerId);
        Assert.Null(PublisherSettings.Load(second).ServerId);
        Assert.Throws<InvalidDataException>(() => new InstanceFiles(second).Scan(Token));
        File.WriteAllText(Path.Combine(first, "servers.dat"), "personal");
        File.WriteAllText(Path.Combine(first, ".zlauncherignore"), "# prueba\n");
        File.WriteAllText(Path.Combine(first, "publisher.dpapi"), "clave de prueba");
        var error = Assert.Throws<InvalidDataException>(() => new InstanceFiles(first).Scan(Token));
        Assert.Contains("servers.dat", error.Message);
        Assert.Contains("publisher.dpapi", error.Message);
        File.WriteAllText(Path.Combine(first, ".zlauncherignore"), "/servers.dat\n*.dpapi\n");
        Assert.Empty(new InstanceFiles(first).Scan(Token).Files);
    }

    private static void Apply(Publication publication)
    {
        foreach (var relative in publication.Paths)
        {
            var path = Path.Combine(publication.Catalog, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(Path.Combine(publication.Staging, relative), path, true);
        }
    }

    private static void WritePng(string destination)
    {
        var bitmap = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 0, 0, 0, 255 }, 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(destination);
        encoder.Save(file);
    }

    public void Dispose()
    {
        if (Directory.Exists(workspace)) Directory.Delete(workspace, recursive: true);
    }
}
