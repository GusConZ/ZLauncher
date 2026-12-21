using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using GCraft.Core.Catalog;
using GCraft.Core.Instances;
using GCraft.Core.Minecraft;
using GCraft.Minecraft.Installation;

namespace GCraft.Minecraft.Modpacks;

internal sealed class PackInstaller(IInstallationSource source, SignedRuntimeFiles? profiles = null)
{
    private const string ForgeInstaller = "https://maven.minecraftforge.net/net/minecraftforge/forge/1.21.1-52.1.20/forge-1.21.1-52.1.20-installer.jar";
    private const string ForgeSha256 = "6b83521a70aaf5371af8c4c9f97d930d51ec4266ac6ec3bc975182fba2ef9f62";
    private const string NeoForgeInstaller = "https://maven.neoforged.net/releases/net/neoforged/neoforge/21.1.209/neoforge-21.1.209-installer.jar";
    private const string NeoForgeSha256 = "5252312784636b20421a43a75b11c39a65c7e75f9702c12f7dfc2d80eee15c40";

    internal async Task<LoaderRuntime> PrepareAsync(InstanceLocation location, ClientPack pack, string serverId,
        IProgress<InstallationProgress> progress, CancellationToken token, InstallationManifest? basePlan = null)
    {
        token.ThrowIfCancellationRequested();
        var installation = location.Installation;
        pack.Validate(installation.Version.Id, serverId);
        var loader = pack.Loader switch
        {
            "fabric" => "Fabric",
            "forge" => "Forge",
            "neoforge" => "NeoForge",
            _ => throw new InvalidDataException("Falta un preparador verificado para el cargador.")
        };
        var remoteUrl = pack.RuntimeProfiles?.Loader;
        SignedLoaderProfile? remote = null;
        if (remoteUrl is not null)
        {
            if (profiles is null || basePlan is null || installation.RuntimeProfileUrl != pack.RuntimeProfiles!.Installation)
                throw new InvalidDataException("La instalación no corresponde al perfil firmado.");
            remote = await SignedLoaderProfile.ReadAsync(profiles, remoteUrl, installation.Version.Id, pack, source, token);
        }
        (string Url, long Size, string Sha256, string Command)? executable = remote is null ? pack.Loader switch
        {
            "forge" => (ForgeInstaller, 9089841, ForgeSha256, "--installClient"),
            "neoforge" => (NeoForgeInstaller, 6953285, NeoForgeSha256, "--install-client"),
            _ => null
        } : remote.Installer is { } selected
            ? (selected.Url, selected.Size, selected.Sha256, pack.Loader == "forge" ? "--installClient" : "--install-client")
            : null;
        var libraries = remote?.Libraries ?? ReadBuiltInLibraries(loader);
        var home = PackFiles.Folder(installation.Root, "gcraft-loaders");
        var folder = remoteUrl is null ? $"{pack.Loader}-{pack.Version}" :
            $"{pack.Loader}-{remoteUrl.Substring(RuntimeProfiles.BaseUrl.Length, 64)}";
        var final = Path.Combine(home, folder);
        await using var guard = File.Open(Path.Combine(home, folder + ".lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        var previous = final + ".previous";
        if (Directory.Exists(previous) && !Directory.Exists(final)) Directory.Move(previous, final);
        var existing = Directory.Exists(final) ? PackFiles.Folder(final, "libraries") : null;
        var rebuild = existing is null;
        if (existing is not null)
            foreach (var generated in libraries.Where(l => l.Url.Length == 0))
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
            if (executable is { } tool && stage is not null)
                downloads.Add(new(tool.Url, Path.Combine(stage, "installer.jar"), tool.Size, tool.Sha256));
            await downloads.RunAsync(token);
            if (remote is null) await BaseLibrariesAsync(installation.Root, libRoot, token);
            else await CopyProfileLibrariesAsync(installation.Root, libRoot, basePlan!, token);
            if (executable is { } installer && stage is not null)
            {
                progress.Report(new(0, 0, 0, 0, Stage: $"Instalando {loader}", Phase: InstallationPhase.Installing));
                await RunInstallerAsync(installation, stage, loader, installer.Command, token);
            }
            foreach (var lib in libraries.Where(l => l.Url.Length == 0 || l.Runtime && stage is not null))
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
        await new ModSynchronizer(source).SynchronizeAsync(game, pack, progress, token, serverId, installation.Version.Id);
        return new LoaderRuntime(final, game, pack.Loader, libraries) { Profile = remote };
    }

    private static LoaderLibrary[] ReadBuiltInLibraries(string loader)
    {
        using var resource = typeof(PackInstaller).Assembly.GetManifestResourceStream(
            $"GCraft.Minecraft.Modpacks.{loader}.json") ?? throw new InvalidDataException("Falta el inventario.");
        return JsonSerializer.Deserialize<LoaderLibrary[]>(resource, new JsonSerializerOptions
            { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!;
    }

    private static async Task CopyProfileLibrariesAsync(string vanilla, string destination, InstallationManifest plan,
        CancellationToken token)
    {
        foreach (var item in plan.Files.Where(file => file.Path.StartsWith("libraries/", StringComparison.Ordinal)))
        {
            token.ThrowIfCancellationRequested();
            var target = LibraryPath(destination, item.Path["libraries/".Length..]);
            if (await PackFiles.MatchesAsync(target, item.Size, item.Sha256, token)) continue;
            var temporary = target + "." + Path.GetRandomFileName();
            try
            {
                await PackFiles.CopyVerifiedAsync(Path.Combine(vanilla, item.Path), temporary, item.Size, item.Sha256, token);
                File.Move(temporary, target, overwrite: true);
            }
            finally { File.Delete(temporary); }
        }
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

    private static async Task RunInstallerAsync(MinecraftInstallation installation, string root,
        string loader, string command, CancellationToken token)
    {
        var installer = Path.Combine(root, "installer.jar");
        var id = installation.Version.Id;
        var version = PackFiles.Folder(root, "versions", id);
        foreach (var file in new[] { id + ".jar", id + ".json" })
            File.Copy(Path.Combine(installation.Root, "versions", id, file), Path.Combine(version, file));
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
            "-jar", installer, "--offline", command, root })
            start.ArgumentList.Add(arg);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(6));
        token.ThrowIfCancellationRequested();
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"No se inició {loader}.");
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
            if (!token.IsCancellationRequested) throw new TimeoutException($"{loader} tardó demasiado.");
            throw;
        }
        finally { await Task.WhenAll(output, errors); }
        if (process.ExitCode != 0) throw new InvalidDataException($"El instalador de {loader} falló.");
    }
}
