using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;

namespace GCraft.Minecraft.Modpacks;

internal sealed class ModSynchronizer(IInstallationSource source)
{
    internal async Task SynchronizeAsync(string game, ClientPack pack,
        IProgress<InstallationProgress> progress, CancellationToken token, string? serverId = null)
    {
        pack.Validate("1.21.1", serverId);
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
        if (!swapMods && pack.Configs.Count + pack.ResourcePacks.Count + pack.ShaderPacks.Count == 0)
        {
            progress.Report(new(pack.Mods.Count, pack.Mods.Count, 0, 0, true, "Mods verificados"));
            return;
        }

        var settings = new Dictionary<string, string>();
        var id = Guid.NewGuid().ToString("N");
        var stage = PackFiles.Folder(game, ".gcraft-stage-" + id);
        var stagedMods = Path.Combine(stage, "mods");
        var downloads = new PackDownloads(source, PackFiles.Folder(game, ".gcraft-downloads"), progress,
            "Sincronizando paquete");
        var changes = new List<(string Staged, string Target, bool Exists)>();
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

            await PrepareExtrasAsync("config", pack.Configs);
            await PrepareExtrasAsync("resourcepacks", pack.ResourcePacks);
            await PrepareExtrasAsync("shaderpacks", pack.ShaderPacks);
            await downloads.RunAsync(token);
            // El jugador puede editar los ajustes mientras se descargan los demás archivos.
            foreach (var (path, last) in settings)
                if (!await PackFiles.MatchesAsync(path, new FileInfo(path).Length, last, token))
                    throw new IOException("La configuración cambió durante la descarga. Vuelve a intentar.");
            token.ThrowIfCancellationRequested();
            Commit();
            downloads.ClearCompleted();
            var count = pack.Mods.Count + pack.Configs.Count + pack.ResourcePacks.Count + pack.ShaderPacks.Count;
            progress.Report(new(count, count, 0, 0, true, "Paquete preparado"));
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }

        async Task PrepareExtrasAsync(string folder, IReadOnlyList<ClientMod> files)
        {
            if (files.Count == 0) return;
            var live = PackFiles.Folder(game, folder);
            var state = PackFiles.Folder(game, ".gcraft-managed", folder);
            var staging = PackFiles.Folder(stage, folder);
            foreach (var file in files)
            {
                token.ThrowIfCancellationRequested();
                var target = Path.Combine(live, file.File);
                var receipt = Path.Combine(state, file.File + ".sha256");
                var exists = File.Exists(target);
                var tracked = File.Exists(receipt);
                if (tracked) PackFiles.Check(receipt);
                if (exists)
                {
                    PackFiles.Check(target);
                    // Un nombre coincidente no concede propiedad sobre un archivo personal.
                    if (!tracked || await PackFiles.MatchesAsync(target, file.Size, file.Sha256, token)) continue;
                    if (folder == "config")
                    {
                        if (new FileInfo(receipt).Length != 64) continue;
                        var last = await File.ReadAllTextAsync(receipt, token);
                        if (!await PackFiles.MatchesAsync(target, new FileInfo(target).Length, last, token)) continue;
                        settings.Add(target, last);
                    }
                }
                var staged = Path.Combine(staging, file.File);
                downloads.Add(new(file.Url, staged, file.Size, file.Sha256));
                changes.Add((staged, target, exists));
                await File.WriteAllTextAsync(staged + ".sha256", file.Sha256, token);
                changes.Add((staged + ".sha256", receipt, tracked));
            }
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
                        File.Replace(staged, target, backup);
                    }
                    else File.Move(staged, target);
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
