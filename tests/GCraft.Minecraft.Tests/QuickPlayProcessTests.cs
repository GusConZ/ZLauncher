using System.Text.Json;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.Version;
using GCraft.Core.Catalog;
using GCraft.Minecraft.Launch;
using GCraft.Minecraft.Modpacks;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class QuickPlayProcessTests
{
    private const string Descriptor = """
        {
          "id":"1.21.1", "type":"release", "mainClass":"test.Main",
          "javaVersion":{"component":"java-runtime-delta","majorVersion":21},
          "assetIndex":{"id":"17","url":"https://assets.test/index.json","size":1,"totalSize":1,"sha1":"test"},
          "libraries":[],
          "arguments":{
            "jvm":["-cp","${classpath}"],
            "game":["--gameDir","${game_directory}",
              {"rules":[{"action":"allow","features":{"is_quick_play_multiplayer":true}}],
               "value":["--quickPlayMultiplayer","${quickPlayMultiplayer}"]}]
          }
        }
        """;

    private static readonly MinecraftPath Paths = new(Path.Combine(AppContext.BaseDirectory, "game folder"));
    private static readonly string Java = Path.Combine(AppContext.BaseDirectory, "javaw.exe");

    private static MSession Sample() => new() { Username = "Prueba", UUID = Guid.Empty.ToString("N"),
        AccessToken = Guid.NewGuid().ToString("N") };

    [Theory]
    [InlineData("norte.test", 25565)]
    [InlineData("192.0.2.1", 25566)]
    public void BuildsOneQuickPlayArgumentWithoutStartingJava(string host, int port)
    {
        using var document = JsonDocument.Parse(Descriptor);
        using var version = new JsonVersion(document, new JsonVersionParserOptions { SkipError = false });
        var server = new CatalogServer("sur", "Sur", host, port, "1.21.1");
        // Datos efímeros de prueba. Este descriptor no incluye argumentos de identidad.
        var sample = Sample();
        using var process = QuickPlayProcess.BuildProcess(Paths, Java, version, server, sample);
        var info = process.StartInfo;
        Assert.False(info.UseShellExecute);
        Assert.Equal(Java, info.FileName);
        Assert.Equal(Paths.BasePath, info.WorkingDirectory);
        Assert.Contains($"--gameDir \"{Paths.BasePath}\"", info.Arguments);
        Assert.Contains($"--quickPlayMultiplayer {host}:{port}", info.Arguments);
        Assert.Equal(2, info.Arguments.Split("--quickPlayMultiplayer").Length);
        Assert.DoesNotContain("--server ", info.Arguments);
        Assert.DoesNotContain("--port ", info.Arguments);
    }

    [Fact]
    public void BuildsFabricMenuLaunchWithoutQuickPlay()
    {
        var runtime = new LoaderRuntime("fabric", "game", "fabric", []);
        using var document = runtime.Merge(System.Text.Encoding.UTF8.GetBytes(Descriptor));
        using var version = new JsonVersion(document, new JsonVersionParserOptions { SkipError = false });
        var server = new CatalogServer("sur", "Sur", "sur.test", 25565, "1.21.1");
        using var process = QuickPlayProcess.BuildProcess(Paths, Java, version, server, Sample(), joinServer: false);

        Assert.Contains("net.fabricmc.loader.impl.launch.knot.KnotClient", process.StartInfo.Arguments);
        Assert.DoesNotContain("--quickPlayMultiplayer", process.StartInfo.Arguments);
        Assert.DoesNotContain(server.Host, process.StartInfo.Arguments);
    }

    [Fact]
    public void FabricUsesKnotClientAndPreservesTheSingleJvmProperty()
    {
        var runtime = new LoaderRuntime("fabric", "game", "fabric", []);
        using var document = runtime.Merge(System.Text.Encoding.UTF8.GetBytes(Descriptor));
        using var version = new JsonVersion(document, new JsonVersionParserOptions { SkipError = false });
        var server = new CatalogServer("sur", "Sur", "sur.test", 25565, "1.21.1");
        using var process = QuickPlayProcess.BuildProcess(Paths, Java, version, server, Sample());
        var args = process.StartInfo.Arguments;
        Assert.Contains("net.fabricmc.loader.impl.launch.knot.KnotClient", args);
        Assert.Contains("\"-DFabricMcEmu= net.minecraft.client.main.Main \"", args);
        Assert.DoesNotContain("forge_client", args);
    }

    [Fact]
    public void ForgeUsesItsOwnBootstrapAndClientTarget()
    {
        var runtime = new LoaderRuntime("forge", "game", "forge", []);
        using var document = runtime.Merge(System.Text.Encoding.UTF8.GetBytes(Descriptor));
        using var version = new JsonVersion(document, new JsonVersionParserOptions { SkipError = false });
        var server = new CatalogServer("sur", "Sur", "sur.test", 25565, "1.21.1");
        using var process = QuickPlayProcess.BuildProcess(Paths, Java, version, server, Sample());
        Assert.Contains("net.minecraftforge.bootstrap.ForgeBootstrap", process.StartInfo.Arguments);
        Assert.Contains("--launchTarget forge_client", process.StartInfo.Arguments);
        Assert.DoesNotContain("KnotClient", process.StartInfo.Arguments);
    }

    [Fact]
    public void NeoForgeUsesOfficialBootstrapModulesAndClientTarget()
    {
        var runtime = new LoaderRuntime(Path.Combine(AppContext.BaseDirectory, "neo runtime"), "game", "neoforge", []);
        using var document = runtime.Merge(System.Text.Encoding.UTF8.GetBytes(Descriptor));
        using var version = new JsonVersion(document, new JsonVersionParserOptions { SkipError = false });
        var server = new CatalogServer("sur", "Sur", "sur.test", 25565, "1.21.1");
        using var process = QuickPlayProcess.BuildProcess(Paths, Java, version, server, Sample());
        Assert.Contains("cpw.mods.bootstraplauncher.BootstrapLauncher", process.StartInfo.Arguments);
        Assert.Contains("--launchTarget forgeclient", process.StartInfo.Arguments);
        Assert.Contains("--fml.neoForgeVersion 21.1.209", process.StartInfo.Arguments);
        Assert.Contains("bootstraplauncher-2.0.2.jar", process.StartInfo.Arguments);
        Assert.DoesNotContain("${library_directory}", process.StartInfo.Arguments);
    }

    [Fact]
    public void RejectsConflictingNativePathWithoutReplacingIt()
    {
        using var document = JsonDocument.Parse(Descriptor);
        using var version = new JsonVersion(document, new JsonVersionParserOptions { SkipError = false });
        var server = new CatalogServer("sur", "Sur", "sur.test", 25566, "1.21.1");
        var game = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N")));
        var conflict = Path.Combine(game.FullName, "natives");
        try
        {
            File.WriteAllText(conflict, "conservar");
            Assert.Throws<InvalidDataException>(() =>
                QuickPlayProcess.BuildProcess(new MinecraftPath(game.FullName), Java, version, server, new MSession()));
            Assert.Equal("conservar", File.ReadAllText(conflict));
        }
        finally
        {
            File.Delete(conflict);
            game.Delete();
        }
    }

    [Fact]
    public void RejectsDescriptorWithoutQuickPlay()
    {
        using var document = JsonDocument.Parse(Descriptor.Replace("--quickPlayMultiplayer", "--unavailable"));
        using var version = new JsonVersion(document, new JsonVersionParserOptions { SkipError = false });
        var server = new CatalogServer("sur", "Sur", "sur.test", 25566, "1.21.1");
        Assert.Throws<InvalidDataException>(() => QuickPlayProcess.BuildProcess(Paths, Java, version, server, new MSession()));
    }
}
