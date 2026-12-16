using System.Security.Cryptography;
using System.Text;
using GCraft.Core.Catalog;

namespace GCraft.Infrastructure.Catalog;

// Firma y JSON se reemplazan juntos. Una URL o clave distinta usa otra caché.
internal sealed class CatalogCache
{
    private readonly string root;
    private readonly string folder;
    private readonly string path;

    public CatalogCache(string dataDirectory, Uri url, string publicKey)
    {
        root = Path.GetFullPath(dataDirectory);
        folder = Path.Combine(root, "Cache");
        var identity = SHA256.HashData(Encoding.UTF8.GetBytes(url.AbsoluteUri + "\n" + publicKey));
        path = Path.Combine(folder, $"catalog-{Convert.ToHexStringLower(identity)}.bin");
    }

    public async Task<ServerCatalog?> ReadAsync(SignedCatalog verifier, CancellationToken token)
    {
        if (!File.Exists(path)) return null;
        RejectLink(root);
        RejectLink(folder);
        RejectLink(path);
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, true);
        if (file.Length is <= SignedCatalog.SignatureSize or > SignedCatalog.MaxBytes + SignedCatalog.SignatureSize)
            throw new InvalidDataException("Tamaño de caché inválido.");
        var bytes = new byte[(int)file.Length];
        await file.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
        return verifier.Verify(bytes.AsSpan(SignedCatalog.SignatureSize), bytes.AsSpan(0, SignedCatalog.SignatureSize));
    }

    public async Task SaveAsync(byte[] json, byte[] signature, CancellationToken token)
    {
        Directory.CreateDirectory(root);
        RejectLink(root);
        Directory.CreateDirectory(folder);
        RejectLink(folder);
        if (Path.Exists(path)) RejectLink(path);
        var temporary = Path.Combine(folder, Path.GetRandomFileName());
        var created = false;
        try
        {
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 8192, true))
            {
                created = true;
                await file.WriteAsync(signature, token).ConfigureAwait(false);
                await file.WriteAsync(json, token).ConfigureAwait(false);
                await file.FlushAsync(token).ConfigureAwait(false);
            }
            token.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite: true);
            created = false;
        }
        finally
        {
            if (created) File.Delete(temporary);
        }
    }

    private static void RejectLink(string target)
    {
        if (File.GetAttributes(target).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("No se admiten enlaces en la caché.");
    }
}
