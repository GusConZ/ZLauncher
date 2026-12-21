using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;

namespace GCraft.Minecraft.Modpacks;

internal sealed class ModSynchronizer(IInstallationSource source)
{
    internal async Task SynchronizeAsync(string game, ClientPack pack,
        IProgress<InstallationProgress> progress, CancellationToken token, string? serverId = null,
        string minecraftVersion = MinecraftCompatibility.DefaultVersion)
    {
        pack.Validate(minecraftVersion, serverId);
        PackFiles.Check(game);
        var active = Path.Combine(game, "mods");
        var previous = Path.Combine(game, ".gcraft-previous");
        if (Directory.Exists(previous))
        {
            PackFiles.Check(previous);
            if (!Directory.Exists(active)) Directory.Move(previous, active);
            else Archive(previous);
        }
        if (Directory.Exists(active)) PackFiles.Check(active);

        var reusable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in pack.Mods)
        {
            token.ThrowIfCancellationRequested();
            if (await PackFiles.MatchesAsync(Path.Combine(active, mod.File), mod.Size, mod.Sha256, token))
                reusable.Add(mod.File);
        }
        var swapMods = reusable.Count != pack.Mods.Count || !Directory.Exists(active) ||
            Directory.EnumerateFileSystemEntries(active).Count() != reusable.Count;
        if (!swapMods && !pack.UseReleaseAssets && pack.Configs.Count + pack.ResourcePacks.Count + pack.ShaderPacks.Count == 0)
        {
            progress.Report(new(pack.Mods.Count, pack.Mods.Count, 0, 0, true, "Mods verificados"));
            return;
        }

        var settings = new Dictionary<string, string>();
        var id = Guid.NewGuid().ToString("N");
        var stage = PackFiles.Folder(game, ".gcraft-stage-" + id);
        var stagedMods = Path.Combine(stage, "mods");
        var downloads = new PackDownloads(source, PackFiles.Folder(game, ".gcraft-downloads"), progress,
            "Descargando el modpack");
        var changes = new List<(string? Staged, string Target, bool Exists)>();
        try
        {
            if (swapMods)
            {
                Directory.CreateDirectory(stagedMods);
                foreach (var mod in pack.Mods)
                {
                    token.ThrowIfCancellationRequested();
                    var destination = Path.Combine(stagedMods, mod.File);
                    if (reusable.Contains(mod.File))
                        await PackFiles.CopyVerifiedAsync(Path.Combine(active, mod.File), destination,
                            mod.Size, mod.Sha256, token);
                    else
                        downloads.Add(new(mod.Url, destination, mod.Size, mod.Sha256));
                }
            }

            var extras = new Dictionary<string, List<(ClientMod File, string? Staged)>>(StringComparer.OrdinalIgnoreCase)
            {
                ["config"] = pack.Configs.Select(file => (file, (string?)null)).ToList(),
                ["resourcepacks"] = pack.ResourcePacks.Select(file => (file, (string?)null)).ToList(),
                ["shaderpacks"] = pack.ShaderPacks.Select(file => (file, (string?)null)).ToList(),
                ["root"] = pack.Options is { } options ? [(options, null)] : []
            };
            var bundled = await PackBundles.PrepareAsync(game, stage, pack.Bundles, source, progress, token);
            foreach (var (path, entry) in bundled)
            {
                var separator = path.IndexOf('/');
                var folder = separator < 0 ? "root" : path[..separator];
                var name = path[(separator + 1)..];
                if (!extras.TryGetValue(folder, out var group)) extras.Add(folder, group = []);
                group.Add((new(name, "", entry.Size, entry.Sha256), entry.Path));
            }
            var managed = Path.Combine(game, ".gcraft-managed");
            if (pack.UseReleaseAssets && Directory.Exists(managed))
            {
                PackFiles.Check(managed);
                foreach (var folder in Directory.EnumerateDirectories(managed).Select(Path.GetFileName))
                    if (folder is not null && PackBundles.IsAllowedPath(folder + "/file.txt"))
                        extras.TryAdd(folder, []);
            }
            foreach (var (folder, entries) in extras)
                await PrepareExtrasAsync(folder, entries);
            await downloads.RunAsync(token);
            // El jugador puede editar los ajustes mientras se descargan los demás archivos.
            foreach (var (path, last) in settings)
                if (!await PackFiles.MatchesAsync(path, new FileInfo(path).Length, last, token))
                    throw new IOException("La configuración cambió durante la descarga. Vuelve a intentar.");
            token.ThrowIfCancellationRequested();
            var applyingChanges = swapMods || changes.Count > 0;
            if (applyingChanges)
                progress.Report(new(0, 0, 0, 0, Stage: "Actualizando el modpack", Phase: InstallationPhase.Updating));
            Commit();
            downloads.ClearCompleted();
            var count = pack.Mods.Count + extras.Values.Sum(group => group.Count);
            progress.Report(new(count, count, 0, 0, true, "Paquete preparado",
                Phase: applyingChanges ? InstallationPhase.Updating : InstallationPhase.Verifying));
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }

        async Task PrepareExtrasAsync(string folder, IReadOnlyList<(ClientMod File, string? Staged)> files)
        {
            var atRoot = folder == "root";
            if (files.Count == 0 && (!pack.UseReleaseAssets ||
                !Directory.Exists(Path.Combine(game, ".gcraft-managed", folder)))) return;
            var published = files.Select(item => item.File.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (published.Count != files.Count || published.Any(path => HasFileAncestor(path, published)))
                throw new InvalidDataException("El paquete repite rutas entre el ZIP y los archivos individuales.");
            var live = atRoot ? game : PackFiles.Folder(game, folder);
            var state = PackFiles.Folder(game, ".gcraft-managed", folder);
            var staging = PackFiles.Folder(stage, "loose", folder);
            var receipts = PackFiles.Folder(stage, "receipts", folder);
            foreach (var (file, extracted) in files)
            {
                token.ThrowIfCancellationRequested();
                var target = ResolveExtra(live, file.File, create: true);
                var receipt = ResolveExtra(state, file.File + ".sha256", create: true);
                var exists = File.Exists(target);
                var tracked = File.Exists(receipt);
                if (tracked) PackFiles.Check(receipt);
                if (exists)
                {
                    PackFiles.Check(target);
                    if (atRoot && file.File.Equals("options.txt", StringComparison.OrdinalIgnoreCase))
                    {
                        // Aplicar cada versión explícita de options.txt una vez por instancia.
                        if (tracked && new FileInfo(receipt).Length == 64 &&
                            string.Equals(await File.ReadAllTextAsync(receipt, token), file.Sha256,
                                StringComparison.OrdinalIgnoreCase)) continue;
                    }
                    else if (!tracked || await PackFiles.MatchesAsync(target, file.Size, file.Sha256, token))
                    {
                        // Un nombre coincidente no concede propiedad sobre un archivo personal.
                        continue;
                    }
                    else if (folder == "config" || extracted is not null || Path.GetExtension(file.File) == ".txt")
                    {
                        if (new FileInfo(receipt).Length != 64) continue;
                        var last = await File.ReadAllTextAsync(receipt, token);
                        if (!await PackFiles.MatchesAsync(target, new FileInfo(target).Length, last, token)) continue;
                        settings.Add(target, last);
                    }
                }
                var staged = extracted ?? ResolveExtra(staging, file.File, create: true);
                if (extracted is null) downloads.Add(new(file.Url, staged, file.Size, file.Sha256));
                changes.Add((staged, target, exists));
                var stagedReceipt = ResolveExtra(receipts, file.File + ".sha256", create: true);
                await File.WriteAllTextAsync(stagedReceipt, file.Sha256, token);
                changes.Add((stagedReceipt, receipt, tracked));
            }

            if (!pack.UseReleaseAssets) return;
            var receiptSearch = new EnumerationOptions { RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };
            foreach (var receipt in Directory.EnumerateFiles(state, "*.sha256", receiptSearch))
            {
                token.ThrowIfCancellationRequested();
                var relative = Path.GetRelativePath(state, receipt).Replace(Path.DirectorySeparatorChar, '/');
                var name = relative[..^".sha256".Length];
                if (published.Contains(name) || !PackBundles.IsAllowedPath(atRoot ? name : folder + "/" + name) ||
                    atRoot && name.Equals("options.txt", StringComparison.OrdinalIgnoreCase)) continue;
                PackFiles.Check(receipt);
                var target = ResolveExtra(live, name, create: false);
                if (File.Exists(target))
                {
                    if (new FileInfo(receipt).Length != 64) continue;
                    var last = await File.ReadAllTextAsync(receipt, token);
                    if (!await PackFiles.MatchesAsync(target, new FileInfo(target).Length, last, token)) continue;
                    settings.Add(target, last);
                    changes.Add((null, target, true));
                }
                changes.Add((null, receipt, true));
            }
        }

        static bool HasFileAncestor(string path, HashSet<string> files)
        {
            for (var separator = path.LastIndexOf('/'); separator > 0;
                separator = path.LastIndexOf('/', separator - 1))
                if (files.Contains(path[..separator])) return true;
            return false;
        }

        static string ResolveExtra(string root, string name, bool create)
        {
            var parts = name.Split('/');
            foreach (var part in parts.AsSpan(0, parts.Length - 1))
            {
                if (create) root = PackFiles.Folder(root, part);
                else
                {
                    root = Path.Combine(root, part);
                    if (Directory.Exists(root)) PackFiles.Check(root);
                }
            }
            return Path.Combine(root, parts[^1]);
        }

        void Commit()
        {
            var applied = new Stack<(string Target, string? Backup)>();
            try
            {
                foreach (var (staged, target, exists) in changes)
                {
                    string? backup = null;
                    if (exists)
                    {
                        backup = Path.Combine(PackFiles.Folder(game, ".gcraft-extras-" + id),
                            applied.Count + "-" + Path.GetFileName(target));
                        if (staged is null) File.Move(target, backup);
                        else File.Replace(staged, target, backup);
                    }
                    else File.Move(staged!, target);
                    applied.Push((target, backup));
                }
                if (!swapMods) return;
                if (Directory.Exists(active)) Directory.Move(active, previous);
                Directory.Move(stagedMods, active);
            }
            catch
            {
                if (Directory.Exists(previous) && !Directory.Exists(active)) Directory.Move(previous, active);
                while (applied.TryPop(out var change))
                {
                    if (change.Backup is null) File.Delete(change.Target);
                    else File.Move(change.Backup, change.Target, overwrite: true);
                }
                throw;
            }
            if (Directory.Exists(previous)) Archive(previous);
        }

        // Conservar también los archivos personales que alguien haya añadido a la carpeta gestionada.
        void Archive(string path) =>
            Directory.Move(path, Path.Combine(game, ".gcraft-backup-" + Guid.NewGuid().ToString("N")));
    }
}
