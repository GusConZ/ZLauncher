using System.Security.Cryptography;
using GCraft.Core.Minecraft;

namespace GCraft.Minecraft.Modpacks;

internal static class PackFiles
{
    internal static void Check(string path)
    {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("No se admiten enlaces en el paquete.");
    }

    // Los segmentos proceden del inventario integrado o de nombres previamente validados.
    internal static string Folder(string parent, params string[] segments)
    {
        Check(parent);
        foreach (var part in segments)
        {
            if (part is "" or "." or ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("Carpeta no permitida.");
            parent = Path.Combine(parent, part);
            Directory.CreateDirectory(parent);
            Check(parent);
        }
        return parent;
    }

    internal static async Task<bool> MatchesAsync(string path, long size, string sha256, CancellationToken token)
    {
        if (!File.Exists(path)) return false;
        Check(path);
        await using var input = File.OpenRead(path);
        return input.Length == size && Convert.ToHexString(await SHA256.HashDataAsync(input, token))
            .Equals(sha256, StringComparison.OrdinalIgnoreCase);
    }

    internal static async Task FetchAsync(IInstallationSource source, string url, string path,
        long size, string sha256, CancellationToken token)
    {
        var uri = new Uri(url, UriKind.Absolute);
        if (!source.IsAllowed(uri)) throw new InvalidDataException("Origen no permitido.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(4));
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            await using var input = await source.OpenReadAsync(uri, deadline.Token);
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 81920, useAsync: true))
            {
                byte[] buffer = new byte[81920];
                int count;
                long received = 0;
                while ((count = await input.ReadAsync(buffer, deadline.Token)) != 0)
                {
                    if ((received += count) > size)
                        throw new InvalidDataException("Descarga mayor de lo previsto.");
                    await output.WriteAsync(buffer.AsMemory(0, count), deadline.Token);
                }
            }
            if (!await MatchesAsync(temp, size, sha256, deadline.Token))
                throw new InvalidDataException("Archivo de paquete incompleto o modificado.");
            token.ThrowIfCancellationRequested();
            File.Move(temp, path);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("Se agotó el tiempo de descarga del paquete.");
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
