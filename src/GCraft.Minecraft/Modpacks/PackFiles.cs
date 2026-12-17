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

    internal static async Task CopyVerifiedAsync(string original, string destination, long size,
        string sha256, CancellationToken token)
    {
        Check(original);
        await using (var input = File.OpenRead(original))
        await using (var output = File.Open(destination, FileMode.CreateNew, FileAccess.Write))
            await input.CopyToAsync(output, token);
        if (!await MatchesAsync(destination, size, sha256, token))
            throw new InvalidDataException("El archivo cambió durante la sincronización.");
    }
}
