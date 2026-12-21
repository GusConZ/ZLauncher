using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using GCraft.Minecraft.Modpacks;

namespace GCraft.Publisher;

internal sealed record SourceFile(string Relative, string Path, long Size, string Category);

internal sealed class InstanceFiles(string root)
{
    internal const string SelectionFile = ".zlauncher-publisher.json";
    internal const long MaxFile = 256L * 1024 * 1024;
    internal const long MaxTotal = 2L * 1024 * 1024 * 1024;
    internal const long BundleTarget = 240L * 1024 * 1024;
    private const int MaxEntries = 8192;
    private const int MaxSelected = MaxEntries + 512;

    internal (List<SourceFile> Files, string? Icon) Scan(CancellationToken token)
    {
        CheckLocal(new DirectoryInfo(root));
        var rulesPath = Path.Combine(root, ".zlauncherignore");
        if (!File.Exists(rulesPath) && !File.Exists(Path.Combine(root, "options.txt")) &&
            !File.Exists(Path.Combine(root, "icon.png")) &&
            !new[] { "mods", "config", "resourcepacks", "shaderpacks" }.Any(name => Directory.Exists(Path.Combine(root, name))))
            throw new InvalidDataException("Selecciona la carpeta minecraft de la instancia antes de preparar.");
        var rules = ReadRules(rulesPath);
        var files = new List<SourceFile>();
        var invalid = new List<string>();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? icon = null;
        long total = 0;
        Walk(new DirectoryInfo(root), "");
        if (invalid.Count != 0)
            throw new InvalidDataException("Excluye estas rutas en .zlauncherignore:" + Environment.NewLine +
                string.Join(Environment.NewLine, invalid.Order(StringComparer.Ordinal).Take(20)));
        return (files, icon);

        void Walk(DirectoryInfo directory, string prefix)
        {
            foreach (var entry in directory.EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                var relative = prefix + entry.Name;
                var isDirectory = (entry.Attributes & FileAttributes.Directory) != 0;
                if (entry.Name.Equals(".git", StringComparison.OrdinalIgnoreCase) ||
                    prefix.Length == 0 && (relative.Equals(".zlauncherignore", StringComparison.OrdinalIgnoreCase) ||
                        relative.Equals(SelectionFile, StringComparison.OrdinalIgnoreCase) ||
                        relative.Equals(SelectionFile + ".tmp", StringComparison.OrdinalIgnoreCase) ||
                        relative.Equals("PublicarModpack.exe", StringComparison.OrdinalIgnoreCase)) ||
                    rules.Any(rule => (isDirectory || !rule.DirectoryOnly) && rule.Pattern.IsMatch(relative)))
                    continue;

                CheckLocal(entry);
                if (!paths.Add(relative))
                    throw new InvalidDataException($"Dos rutas coinciden en Windows: {relative}");
                if (isDirectory)
                {
                    Walk((DirectoryInfo)entry, relative + "/");
                    continue;
                }

                var file = (FileInfo)entry;
                if (relative.Equals("icon.png", StringComparison.OrdinalIgnoreCase))
                {
                    icon = file.FullName;
                    continue;
                }
                var category = IndividualCategory(relative);
                if (category is null && (!PackBundles.IsAllowedPath(relative) ||
                    file.Extension.Equals(".dpapi", StringComparison.OrdinalIgnoreCase)))
                {
                    if (invalid.Count < 20) invalid.Add(relative);
                    continue;
                }
                if (file.Length > MaxFile || (total += file.Length) > MaxTotal || files.Count >= MaxSelected)
                    throw new InvalidDataException($"El contenido supera los límites de ZL: {relative}");
                files.Add(new(relative, file.FullName, file.Length, category ?? "bundles"));
            }
        }
    }

    private static string? IndividualCategory(string relative)
    {
        var separator = relative.IndexOf('/');
        if (separator <= 0 || relative.LastIndexOf('/') != separator) return null;
        var folder = relative[..separator];
        var name = relative[(separator + 1)..];
        if (!PackBundles.IsAllowedPath(Path.ChangeExtension(name, ".txt")) ||
            name.Length > 128 || name[^1] is '.' or ' ') return null;
        return (folder, Path.GetExtension(name)) switch
        {
            ("mods", ".jar") => "mods",
            ("resourcepacks", ".zip") => "resourcepacks",
            ("shaderpacks", ".zip") => "shaderpacks",
            _ => null
        };
    }

    internal static async Task<List<SourceFile>> BuildBundlesAsync(IEnumerable<SourceFile> files, string work,
        CancellationToken token)
    {
        var grouped = files.Where(file => file.Category == "bundles").OrderBy(file => file.Relative, StringComparer.Ordinal)
            .GroupBy(file => file.Relative.Contains('/') ? file.Relative.Split('/', 2)[0] : "/").ToArray();
        if (grouped.Sum(group => group.Count()) > MaxEntries)
            throw new InvalidDataException("Los ZIP de ZL admiten hasta 8192 archivos extraídos.");

        var bundles = new List<SourceFile>();
        foreach (var group in grouped)
        {
            var nameHash = PublisherCatalog.Hash(System.Text.Encoding.UTF8.GetBytes(group.Key.ToLowerInvariant()));
            var part = 1;
            var batch = new List<SourceFile>();
            long expanded = 0;
            foreach (var file in group)
            {
                if (batch.Count != 0 && expanded + file.Size > BundleTarget)
                {
                    await WritePartAsync();
                    expanded = 0;
                    batch.Clear();
                    part++;
                }
                batch.Add(file);
                expanded += file.Size;
            }
            await WritePartAsync();

            async Task WritePartAsync()
            {
                var name = $"bundle-{nameHash}-{part}.zip";
                var path = Path.Combine(work, name);
                await using (var stream = File.Create(path))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    foreach (var file in batch)
                    {
                        token.ThrowIfCancellationRequested();
                        var entry = zip.CreateEntry(file.Relative, CompressionLevel.Optimal);
                        entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
                        entry.ExternalAttributes = 0;
                        await using var input = OpenRead(file.Path);
                        if (input.Length != file.Size) throw new IOException($"El archivo cambió: {file.Relative}");
                        await using var output = entry.Open();
                        await input.CopyToAsync(output, token);
                    }
                }
                bundles.Add(new(name, path, new FileInfo(path).Length, "bundles"));
            }
        }
        return bundles;
    }

    internal static FileStream OpenRead(string path)
    {
        CheckLocal(new FileInfo(path));
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous);
    }

    internal static byte[] ReadBounded(string path, int limit)
    {
        using var stream = OpenRead(path);
        if (stream.Length is <= 0 || stream.Length > limit)
            throw new InvalidDataException($"Tamaño inválido: {Path.GetFileName(path)}");
        var bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    internal static void CheckLocal(FileSystemInfo item)
    {
        if (item.FullName.StartsWith(@"\\", StringComparison.Ordinal))
            throw new InvalidDataException("Selecciona una carpeta local.");
        for (FileSystemInfo? current = item; current is not null;
             current = current is DirectoryInfo directory ? directory.Parent : ((FileInfo)current).Directory)
        {
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException($"No se admiten enlaces en la ruta: {current.FullName}");
        }
    }

    private static List<(bool DirectoryOnly, Regex Pattern)> ReadRules(string path)
    {
        var rules = new List<(bool, Regex)>();
        if (!File.Exists(path)) return rules;
        if (new FileInfo(path).Length == 0) { CheckLocal(new FileInfo(path)); return rules; }
        var text = new System.Text.UTF8Encoding(false, true).GetString(ReadBounded(path, 64 * 1024)).TrimStart('\uFEFF');
        foreach (var line in text.Split('\n'))
        {
            var pattern = line.Trim().Replace('\\', '/');
            if (pattern.Length == 0 || pattern.StartsWith('#')) continue;
            if (pattern.StartsWith('!') || pattern.Length > 240)
                throw new InvalidDataException($"Patrón de exclusión no admitido: {pattern}");
            var directory = pattern.EndsWith('/');
            var anchored = pattern.StartsWith('/');
            pattern = pattern.Trim('/');
            if (pattern.Length == 0) throw new InvalidDataException("Patrón de exclusión vacío.");
            var prefix = anchored || pattern.Contains('/') ? @"\A" : @"(?:\A|/)";
            var parts = Regex.Split(pattern, @"(\*\*/|\*\*|\*|\?)").Select(part => part switch
            {
                "**/" => "(?:.*/)?", "**" => ".*", "*" => "[^/]*", "?" => "[^/]",
                _ => Regex.Escape(part)
            });
            rules.Add((directory, new Regex(prefix + string.Concat(parts) + @"\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))));
        }
        return rules;
    }
}
