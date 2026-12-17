using System.Diagnostics;
using GCraft.Core.Minecraft;

namespace GCraft.Minecraft.Modpacks;

internal sealed record PackDownload(string Url, string Destination, long Size, string Sha256);

// La caché pertenece a una sola instalación, protegida por el bloqueo del cargador.
internal sealed class PackDownloads(IInstallationSource source, string cache,
    IProgress<InstallationProgress> progress, string title)
{
    private readonly List<PackDownload> pending = [];

    internal void Add(PackDownload item) => pending.Add(item);

    private string Partial(PackDownload file) => Path.Combine(cache, file.Sha256.ToLowerInvariant() + ".part");

    internal void ClearCompleted()
    {
        foreach (var file in pending.DistinctBy(Partial))
            File.Delete(Partial(file));
    }

    internal async Task RunAsync(CancellationToken token)
    {
        var groups = pending.GroupBy(Partial).ToArray();
        if (groups.Length == 0) return;
        var total = groups.Sum(g => g.First().Size);
        var timer = Stopwatch.StartNew();
        long received = 0, available = 0;
        int completed = 0;
        var gate = new object();
        void Report(long bytes, bool network = false, bool finished = false)
        {
            lock (gate)
            {
                if (network) received += bytes;
                available += bytes;
                if (finished) completed++;
                double speed = received / Math.Max(0.1, timer.Elapsed.TotalSeconds);
                progress.Report(new(completed, groups.Length, available, total, false, title, speed));
            }
        }

        Report(0);
        await Parallel.ForEachAsync(groups, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = token },
            async (group, ct) =>
            {
                await FetchAsync(group.First(), group.Key, (n, network) => Report(n, network), ct);
                foreach (var item in group)
                {
                    var temp = item.Destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        await PackFiles.CopyVerifiedAsync(group.Key, temp, item.Size, item.Sha256, ct);
                        ct.ThrowIfCancellationRequested();
                        File.Move(temp, item.Destination, overwrite: true);
                    }
                    finally { File.Delete(temp); }
                }
                Report(0, finished: true);
            });
    }

    private async Task FetchAsync(PackDownload item, string path, Action<long, bool> report, CancellationToken token)
    {
        var uri = new Uri(item.Url, UriKind.Absolute);
        if (!source.IsAllowed(uri)) throw new InvalidDataException("Origen no permitido.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(4));
        var ct = deadline.Token;
        try
        {
            long offset = 0;
            if (File.Exists(path))
            {
                PackFiles.Check(path);
                offset = new FileInfo(path).Length;
                if (offset >= item.Size)
                {
                    if (await PackFiles.MatchesAsync(path, item.Size, item.Sha256, ct))
                    {
                        report(item.Size, false);
                        return;
                    }
                    File.Delete(path);
                    offset = 0;
                }
            }

            bool appended = false;
            async Task CopyAsync(Stream input, bool resumed)
            {
                appended = resumed;
                if (!resumed) File.Delete(path);
                await using var output = new FileStream(path, resumed ? FileMode.Open : FileMode.CreateNew,
                    FileAccess.Write, FileShare.None, 81920, useAsync: true);
                if (resumed)
                {
                    if (output.Length != offset) throw new InvalidDataException("Descarga parcial modificada.");
                    output.Position = offset;
                    report(offset, false);
                }
                byte[] buffer = new byte[81920];
                int count;
                while ((count = await input.ReadAsync(buffer, ct)) != 0)
                {
                    if (count > item.Size - output.Position)
                        throw new InvalidDataException("Descarga mayor de lo previsto.");
                    await output.WriteAsync(buffer.AsMemory(0, count), ct);
                    report(count, true);
                }
                if (output.Position != item.Size) throw new InvalidDataException("Descarga incompleta.");
            }

            while (true)
            {
                if (source is IResumableInstallationSource ranges)
                    await ranges.TransferAsync(uri, offset, item.Size, CopyAsync, ct);
                else
                {
                    await using var stream = await source.OpenReadAsync(uri, ct);
                    await CopyAsync(stream, false);
                }
                if (await PackFiles.MatchesAsync(path, item.Size, item.Sha256, ct)) return;
                File.Delete(path);
                if (!appended) throw new InvalidDataException("SHA-256 del paquete incorrecto.");
                // Un prefijo guardado puede estar dañado. Reintentar una sola vez desde cero.
                report(-item.Size, false);
                offset = 0;
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("Se agotó el tiempo de descarga del paquete.");
        }
    }
}
