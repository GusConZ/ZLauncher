using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;

namespace GCraft.Minecraft.Modpacks;

internal sealed class ModSynchronizer(IInstallationSource source)
{
    internal async Task SynchronizeAsync(string game, ClientPack pack,
        IProgress<InstallationProgress> progress, CancellationToken token)
    {
        pack.Validate("1.21.1");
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

        var total = pack.Mods.Sum(m => m.Size);
        var reusable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in pack.Mods)
        {
            token.ThrowIfCancellationRequested();
            if (await PackFiles.MatchesAsync(Path.Combine(active, mod.File), mod.Size, mod.Sha256, token))
                reusable.Add(mod.File);
        }
        if (reusable.Count == pack.Mods.Count && Directory.Exists(active) &&
            Directory.EnumerateFileSystemEntries(active).Count() == reusable.Count)
        {
            progress.Report(new(pack.Mods.Count, pack.Mods.Count, total, total, true, "Mods verificados"));
            return;
        }

        var stage = PackFiles.Folder(game, ".gcraft-stage-" + Guid.NewGuid().ToString("N"));
        try
        {
            long done = 0;
            int count = 0;
            foreach (var mod in pack.Mods)
            {
                token.ThrowIfCancellationRequested();
                progress.Report(new(count, pack.Mods.Count, done, total, false, "Sincronizando mods"));
                var destination = Path.Combine(stage, mod.File);
                if (reusable.Contains(mod.File))
                {
                    var original = Path.Combine(active, mod.File);
                    PackFiles.Check(original);
                    await using (var input = File.OpenRead(original))
                    await using (var output = File.Open(destination, FileMode.CreateNew, FileAccess.Write))
                        await input.CopyToAsync(output, token);
                    if (!await PackFiles.MatchesAsync(destination, mod.Size, mod.Sha256, token))
                        throw new InvalidDataException("El mod cambió durante la sincronización.");
                }
                else
                    await PackFiles.FetchAsync(source, mod.Url, destination, mod.Size, mod.Sha256, token);

                done += mod.Size;
                progress.Report(new(++count, pack.Mods.Count, done, total, false, "Sincronizando mods"));
            }
            token.ThrowIfCancellationRequested();
            if (Directory.Exists(active)) Directory.Move(active, previous);
            try { Directory.Move(stage, active); }
            catch
            {
                if (Directory.Exists(previous) && !Directory.Exists(active)) Directory.Move(previous, active);
                throw;
            }
            if (Directory.Exists(previous)) Archive(previous);
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }

        // Conservar también los archivos personales que alguien haya añadido a la carpeta gestionada.
        void Archive(string path) =>
            Directory.Move(path, Path.Combine(game, ".gcraft-backup-" + Guid.NewGuid().ToString("N")));
    }
}
