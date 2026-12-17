using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using GCraft.Core.Catalog;
using GCraft.Core.Instances;
using GCraft.Core.Minecraft;
using GCraft.Minecraft.Installation;

namespace GCraft.Minecraft.Modpacks;

internal sealed class PackInstaller(IInstallationSource source)
{
    private const string ForgeInstaller = "https://maven.minecraftforge.net/net/minecraftforge/forge/1.21.1-52.1.20/forge-1.21.1-52.1.20-installer.jar";
    private const string ForgeSha256 = "6b83521a70aaf5371af8c4c9f97d930d51ec4266ac6ec3bc975182fba2ef9f62";

    internal async Task<LoaderRuntime> PrepareAsync(InstanceLocation location, ClientPack pack, string serverId,
        IProgress<InstallationProgress> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var installation = location.Installation;
        pack.Validate(installation.Version.Id, serverId);
        var loader = pack.Loader == "fabric" ? "Fabric" : "Forge";
        using var resource = typeof(PackInstaller).Assembly.GetManifestResourceStream(
            $"GCraft.Minecraft.Modpacks.{loader}.json") ?? throw new InvalidDataException("Falta el inventario.");
        var libraries = JsonSerializer.Deserialize<LoaderLibrary[]>(resource, new JsonSerializerOptions
            { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!;
        var home = PackFiles.Folder(installation.Root, "gcraft-loaders");
        var folder = $"{pack.Loader}-{pack.Version}";
        var final = Path.Combine(home, folder);
        await using var guard = File.Open(Path.Combine(home, folder + ".lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        var previous = final + ".previous";
        if (Directory.Exists(previous) && !Directory.Exists(final)) Directory.Move(previous, final);
        var existing = Directory.Exists(final) ? PackFiles.Folder(final, "libraries") : null;
        var rebuild = existing is null;
        if (existing is not null)
            foreach (var generated in libraries.Where(l => l.Runtime && l.Url.Length == 0))
                if (!await PackFiles.MatchesAsync(LibraryPath(existing, generated.Path), generated.Size, generated.Sha256, token))
                    rebuild = true;
        var stage = rebuild ? PackFiles.Folder(home, Guid.NewGuid().ToString("N")) : null;
        var downloads = new PackDownloads(source, PackFiles.Folder(home, folder + ".downloads"), progress,
            $"Descargando {loader}");
        try
        {
            var root = stage ?? final;
            var libRoot = PackFiles.Folder(root, "libraries");
            var title = $"Preparando {loader} {pack.Version}";
            var done = 0;
            var total = libraries.Count(l => l.Url.Length != 0);
            progress.Report(new(0, total, 0, 0, false, title));
            foreach (var lib in libraries.Where(l => l.Url.Length != 0))
            {
                token.ThrowIfCancellationRequested();
                var path = LibraryPath(libRoot, lib.Path);
                var original = existing is null ? null : LibraryPath(existing, lib.Path);
                if (original is not null && await PackFiles.MatchesAsync(original, lib.Size, lib.Sha256, token))
                {
                    if (rebuild) await PackFiles.CopyVerifiedAsync(original, path, lib.Size, lib.Sha256, token);
                }
                else downloads.Add(new(lib.Url, path, lib.Size, lib.Sha256));
                progress.Report(new(++done, total, 0, 0, false, title));
            }
            if (pack.Loader == "forge" && stage is not null)
                downloads.Add(new(ForgeInstaller, Path.Combine(stage, "installer.jar"), 9089841, ForgeSha256));
            await downloads.RunAsync(token);
            await BaseLibrariesAsync(installation.Root, libRoot, token);
            if (pack.Loader == "forge" && stage is not null)
            {
                progress.Report(new(0, 1, 0, 0, false, "Instalando Forge"));
                await InstallForgeAsync(installation, stage, token);
            }
            foreach (var lib in libraries.Where(l => l.Runtime && (stage is not null || l.Url.Length == 0)))
                if (!await PackFiles.MatchesAsync(LibraryPath(libRoot, lib.Path), lib.Size, lib.Sha256, token))
                    throw new InvalidDataException("El cargador no superó la comprobación de integridad.");
            token.ThrowIfCancellationRequested();
            if (stage is not null)
            {
                if (Directory.Exists(previous)) Directory.Move(previous, previous + "." + Guid.NewGuid().ToString("N"));
                if (Directory.Exists(final)) Directory.Move(final, previous);
                try { Directory.Move(stage, final); }
                catch
                {
                    if (Directory.Exists(previous) && !Directory.Exists(final)) Directory.Move(previous, final);
                    throw;
                }
            }
            downloads.ClearCompleted();
        }
        finally
        {
            if (stage is not null && Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }

        var game = PackFiles.Folder(location.GameDirectory, "gcraft", pack.Loader);
        await new ModSynchronizer(source).SynchronizeAsync(game, pack, progress, token, serverId);
        return new LoaderRuntime(final, game, pack.Loader, libraries);
    }

    private static string LibraryPath(string root, string relative)
    {
        var parts = relative.Split('/');
        return Path.Combine(PackFiles.Folder(root, parts[..^1]), parts[^1]);
    }

    private static async Task BaseLibrariesAsync(string vanilla, string destination, CancellationToken token)
    {
        var descriptor = Path.Combine(vanilla, "versions", "1.21.1", "1.21.1.json");
        var data = await File.ReadAllBytesAsync(descriptor, token);
        if (Convert.ToHexStringLower(SHA256.HashData(data)) != VanillaManifest.VersionSha256)
            throw new InvalidDataException("Descriptor base modificado.");

        using var json = JsonDocument.Parse(data);
        using var reader = new StreamReader(typeof(PackInstaller).Assembly.GetManifestResourceStream(
            "GCraft.Minecraft.Installation.Vanilla1211.sha256")!);
        var hashes = new Dictionary<string, string>();
        while (await reader.ReadLineAsync(token) is { } line)
            hashes[line[..40]] = line[41..];
        foreach (var lib in json.RootElement.GetProperty("libraries").EnumerateArray())
        {
            if (lib.TryGetProperty("rules", out var rules) && !rules.EnumerateArray().Any(rule =>
                rule.GetProperty("action").GetString() == "allow" &&
                rule.GetProperty("os").GetProperty("name").GetString() == "windows")) continue;
            var artifact = lib.GetProperty("downloads").GetProperty("artifact");
            var relative = artifact.GetProperty("path").GetString()!;
            var target = LibraryPath(destination, relative);
            var size = artifact.GetProperty("size").GetInt64();
            var hash = hashes[artifact.GetProperty("sha1").GetString()!];
            if (await PackFiles.MatchesAsync(target, size, hash, token)) continue;
            var temp = target + "." + Guid.NewGuid().ToString("N");
            try
            {
                await PackFiles.CopyVerifiedAsync(Path.Combine(vanilla, "libraries", relative), temp, size, hash, token);
                File.Move(temp, target, overwrite: true);
            }
            finally { File.Delete(temp); }
        }
    }

    private static async Task InstallForgeAsync(MinecraftInstallation installation, string root, CancellationToken token)
    {
        var installer = Path.Combine(root, "installer.jar");
        var version = PackFiles.Folder(root, "versions", "1.21.1");
        foreach (var file in new[] { "1.21.1.jar", "1.21.1.json" })
            File.Copy(Path.Combine(installation.Root, "versions", "1.21.1", file), Path.Combine(version, file));
        await File.WriteAllTextAsync(Path.Combine(root, "launcher_profiles.json"), "{\"profiles\":{}}", token);
        var java = Path.Combine(Path.GetDirectoryName(installation.JavaExecutable)!, "java.exe");
        var start = new ProcessStartInfo(java)
        {
            WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        var tmp = PackFiles.Folder(root, "tmp");
        foreach (var key in new[] { "APPDATA", "LOCALAPPDATA", "USERPROFILE", "TEMP", "TMP" })
            start.Environment[key] = tmp;
        foreach (var key in new[] { "JAVA_TOOL_OPTIONS", "_JAVA_OPTIONS", "JDK_JAVA_OPTIONS", "CLASSPATH" })
            start.Environment.Remove(key);
        foreach (var arg in new[] { "-Duser.home=" + root, "-Djava.io.tmpdir=" + tmp, "-Djava.awt.headless=true",
            "-jar", installer, "--offline", "--installClient", root })
            start.ArgumentList.Add(arg);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(6));
        token.ThrowIfCancellationRequested();
        using var process = Process.Start(start) ?? throw new InvalidOperationException("No se inició Forge.");
        var output = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
        var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
        try
        {
            await process.WaitForExitAsync(deadline.Token);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            if (!token.IsCancellationRequested) throw new TimeoutException("Forge tardó demasiado.");
            throw;
        }
        finally { await Task.WhenAll(output, errors); }
        if (process.ExitCode != 0) throw new InvalidDataException("El instalador de Forge falló.");
    }
}
