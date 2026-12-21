using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;

namespace GCraft.Minecraft.Modpacks;

internal sealed record BundleFile(string Path, long Size, string Sha256);

internal static class PackBundles
{
    private const int MaxEntries = 8192;
    private const long MaxFileBytes = 256L * 1024 * 1024;
    private const long MaxExpandedBytes = 2L * 1024 * 1024 * 1024;
    private static readonly HashSet<string> ProtectedRoots = new(StringComparer.OrdinalIgnoreCase)
    {
        "mods", "root", "assets", "libraries", "versions", "runtime", "natives", "saves", "screenshots",
        "logs", "crash-reports", "downloads", "server-resource-packs", "cache", "servers.dat", "servers.dat_old",
        "usercache.json", "usernamecache.json", "launcher_accounts.json", "launcher_profiles.json"
    };
    private static readonly HashSet<string> ExecutableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jar", ".exe", ".dll", ".bat", ".cmd", ".com", ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse",
        ".msi", ".scr", ".lnk", ".hta", ".cpl", ".reg"
    };

    internal static async Task<Dictionary<string, BundleFile>> PrepareAsync(string game, string stage,
        IReadOnlyList<ClientMod> bundles, IInstallationSource source, IProgress<InstallationProgress> progress,
        CancellationToken token)
    {
        var files = new Dictionary<string, BundleFile>(StringComparer.OrdinalIgnoreCase);
        if (bundles.Count == 0) return files;
        var cache = PackFiles.Folder(game, ".gcraft-bundles");
        var downloads = new PackDownloads(source, PackFiles.Folder(game, ".gcraft-downloads"), progress,
            "Descargando ZIP del modpack");
        foreach (var bundle in bundles)
        {
            var target = Path.Combine(cache, bundle.File);
            if (!await PackFiles.MatchesAsync(target, bundle.Size, bundle.Sha256, token))
                downloads.Add(new(bundle.Url, target, bundle.Size, bundle.Sha256));
        }
        await downloads.RunAsync(token);
        downloads.ClearCompleted();

        var unpacked = PackFiles.Folder(stage, "unpacked");
        var buffer = new byte[81920];
        long total = 0;
        foreach (var bundle in bundles)
        {
            token.ThrowIfCancellationRequested();
            var path = Path.Combine(cache, bundle.File);
            PackFiles.Check(path);
            await using var input = File.OpenRead(path);
            if (input.Length != bundle.Size ||
                !Convert.ToHexString(await SHA256.HashDataAsync(input, token))
                    .Equals(bundle.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("El ZIP ya no coincide con el catálogo firmado.");
            input.Position = 0;
            using var zip = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
            if (zip.Entries.Count == 0 || zip.Entries.Count > MaxEntries - files.Count)
                throw new InvalidDataException("Cantidad de archivos del ZIP fuera del límite.");
            foreach (var entry in zip.Entries)
            {
                token.ThrowIfCancellationRequested();
                var name = entry.FullName;
                if (!IsAllowedPath(name) || ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000 ||
                    (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0 ||
                    entry.Length < 0 || entry.Length > MaxFileBytes || entry.Length > MaxExpandedBytes - total ||
                    files.ContainsKey(name))
                    throw new InvalidDataException("El ZIP contiene una ruta repetida, un enlace o un archivo no permitido.");
                total += entry.Length;
                var segments = name.Split('/');
                var destination = Path.Combine(PackFiles.Folder(unpacked, segments[..^1]), segments[^1]);
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                await using var content = entry.Open();
                await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, buffer.Length, FileOptions.Asynchronous);
                long written = 0;
                int read;
                while ((read = await content.ReadAsync(buffer.AsMemory(), token)) != 0)
                {
                    written += read;
                    if (written > entry.Length) throw new InvalidDataException("El archivo del ZIP excede su tamaño.");
                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), token);
                }
                if (written != entry.Length) throw new InvalidDataException("El archivo del ZIP está incompleto.");
                files.Add(name, new(destination, written, Convert.ToHexStringLower(hash.GetHashAndReset())));
            }
        }
        return files;
    }

    internal static bool IsAllowedPath(string path)
    {
        if (path.Length is 0 or > 240) return false;
        var parts = path.Split('/');
        return !ProtectedRoots.Contains(parts[0]) && !ExecutableExtensions.Contains(Path.GetExtension(path)) &&
            parts.All(part => part.Length is > 0 and <= 128 && part[^1] is not ('.' or ' ') &&
                !part.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase) &&
                Regex.IsMatch(part, @"\A[\p{L}\p{N}][\p{L}\p{N} ._+()\[\],'-]*\z") &&
                !Regex.IsMatch(part, @"\A(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]) *(?:\.|\z)",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
    }
}
