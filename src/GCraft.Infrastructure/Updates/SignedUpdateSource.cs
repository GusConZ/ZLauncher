using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Velopack;
using Velopack.Logging;
using Velopack.Sources;

namespace GCraft.Infrastructure.Updates;

internal sealed class SignedUpdateSource : IUpdateSource
{
    internal const string AppId = "ZLauncher";
    internal const string Channel = "win-x64";
    private const int FeedLimit = 256 * 1024;
    private const long PackageLimit = 512 * 1024 * 1024;
    private readonly string? folder;
    private readonly GitHubReleaseFiles? github;
    private readonly ECParameters publisher;
    private readonly CancellationToken token;
    private VelopackAsset[] verifiedAssets = [];

    internal SignedUpdateSource(string folder, string publicKey, CancellationToken token)
        : this(publicKey, token)
    {
        if (!Path.IsPathFullyQualified(folder) || folder.StartsWith(@"\\", StringComparison.Ordinal))
            throw new InvalidDataException("Se requiere una carpeta local absoluta de actualizaciones.");
        this.folder = Path.GetFullPath(folder);
    }

    internal SignedUpdateSource(GitHubReleaseFiles github, string publicKey, CancellationToken token)
        : this(publicKey, token) => this.github = github;

    private SignedUpdateSource(string publicKey, CancellationToken token)
    {
        this.token = token;
        using var key = ECDsa.Create();
        var encoded = Convert.FromBase64String(publicKey);
        key.ImportSubjectPublicKeyInfo(encoded, out var read);
        publisher = key.ExportParameters(false);
        if (read != encoded.Length || publisher.Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value)
            throw new InvalidDataException("Clave de actualización inválida.");
    }

    public async Task<VelopackAssetFeed> GetReleaseFeed(IVelopackLogger logger, string? appId, string channel,
        Guid? stagingId = null, VelopackAsset? latestLocalRelease = null)
    {
        verifiedAssets = [];
        if (appId != AppId || channel != Channel)
            throw new InvalidDataException("Canal de actualización no reconocido.");

        var name = "releases." + Channel + ".json";
        var data = await ReadFeedFileAsync(name, FeedLimit, token).ConfigureAwait(false);
        var signature = await ReadFeedFileAsync(name + ".sig", 64, token).ConfigureAwait(false);
        using var key = ECDsa.Create(publisher);
        if (signature.Length != 64 || !key.VerifyData(data, signature, HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new InvalidDataException("La firma de las actualizaciones no es válida.");

        var assets = ReadAssets(data);
        // Solo se exponen paquetes completos con SHA-256 firmado.
        var fullPackages = assets.Where(asset => asset.Type == VelopackAssetType.Full).ToArray();
        foreach (var asset in fullPackages) Validate(asset);
        if (fullPackages.Select(a => a.Version).Distinct().Count() != fullPackages.Length ||
            fullPackages.Select(a => a.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != fullPackages.Length)
            throw new InvalidDataException("Versiones o archivos repetidos en el índice.");

        token.ThrowIfCancellationRequested();
        verifiedAssets = fullPackages;
        return new VelopackAssetFeed { Assets = verifiedAssets };
    }

    private static VelopackAsset[] ReadAssets(byte[] data)
    {
        VelopackAssetFeed? feed;
        try
        {
            using var document = JsonDocument.Parse(data, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var root = document.RootElement;
            CheckPropertyNames(root);
            if (!root.TryGetProperty("Assets", out var entries) ||
                entries.ValueKind != JsonValueKind.Array || entries.GetArrayLength() > 64)
                throw new InvalidDataException("Índice de actualizaciones inválido.");
            foreach (var entry in entries.EnumerateArray()) CheckPropertyNames(entry);

            feed = VelopackAssetFeed.FromJson(Encoding.UTF8.GetString(data));
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("JSON de actualizaciones inválido.", ex);
        }
        if (feed?.Assets is not { Length: <= 64 } assets || assets.Any(asset => asset is null))
            throw new InvalidDataException("Índice de actualizaciones inválido.");
        return assets;
    }

    private static void CheckPropertyNames(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Objeto de actualizaciones inválido.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in entry.EnumerateObject())
            if (!names.Add(property.Name))
                throw new InvalidDataException("El índice de actualizaciones contiene propiedades repetidas.");
    }

    public async Task DownloadReleaseEntry(IVelopackLogger logger, VelopackAsset releaseEntry,
        string localFile, Action<int> progress, CancellationToken cancelToken = default)
    {
        if (!verifiedAssets.Contains(releaseEntry))
            throw new InvalidDataException("El paquete no está autorizado por el índice firmado.");
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, cancelToken);
        await using var artifact = await OpenAsync(releaseEntry.FileName, linked.Token).ConfigureAwait(false);
        if (artifact.Length is long length && length != releaseEntry.Size)
            throw new InvalidDataException("Tamaño de paquete incorrecto.");
        var input = artifact.Content;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var created = false;
        try
        {
            await using (var output = new FileStream(localFile, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                81920, FileOptions.Asynchronous))
            {
                created = true;
                var buffer = new byte[81920];
                long copied = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, linked.Token).ConfigureAwait(false)) != 0)
                {
                    copied += read;
                    if (copied > releaseEntry.Size) throw new InvalidDataException("El paquete excede el tamaño firmado.");
                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), linked.Token).ConfigureAwait(false);
                    progress((int)(100 * copied / releaseEntry.Size));
                }
                if (copied != releaseEntry.Size) throw new InvalidDataException("El paquete está incompleto.");
            }
            CheckDigest(hash.GetHashAndReset(), releaseEntry);
            created = false;
        }
        finally
        {
            if (created) File.Delete(localFile);
        }
    }

    internal static async Task VerifyStagedAsync(string directory, VelopackAsset asset, CancellationToken token)
    {
        Validate(asset);
        await using var input = OpenForRead(Path.Combine(directory, asset.FileName));
        if (input.Length != asset.Size) throw new InvalidDataException("Tamaño de paquete incorrecto.");
        CheckDigest(await SHA256.HashDataAsync(input, token).ConfigureAwait(false), asset);
    }

    private static void CheckDigest(byte[] digest, VelopackAsset asset)
    {
        if (!CryptographicOperations.FixedTimeEquals(digest, Convert.FromHexString(asset.SHA256)))
            throw new InvalidDataException("El paquete no coincide con el SHA-256 firmado.");
    }

    private static void Validate(VelopackAsset asset)
    {
        if (asset.PackageId != AppId || asset.Type != VelopackAssetType.Full || asset.Version is null ||
            asset.Size is <= 0 or > PackageLimit || asset.SHA256 is not { Length: 64 } ||
            !asset.SHA256.All(char.IsAsciiHexDigit) || asset.FileName is not { Length: <= 128 } ||
            !Regex.IsMatch(asset.FileName, @"\AZLauncher-[A-Za-z0-9._-]+-full\.nupkg\z") ||
            !string.Equals(asset.FileName, $"{AppId}-{asset.Version}-{Channel}-full.nupkg", StringComparison.Ordinal))
            throw new InvalidDataException("El paquete indicado en el índice no es válido.");
    }

    private Task<UpdateArtifact> OpenAsync(string name, CancellationToken ct) => github is null
        ? Task.FromResult(new UpdateArtifact(OpenForRead(Path.Combine(folder!, name))))
        : github.OpenAsync(name, ct);

    private async Task<byte[]> ReadFeedFileAsync(string name, int limit, CancellationToken ct)
    {
        await using var artifact = await OpenAsync(name, ct).ConfigureAwait(false);
        if (artifact.Length is <= 0 || artifact.Length > limit)
            throw new InvalidDataException("Tamaño de índice inválido.");
        var buffer = new byte[limit + 1];
        int count = 0, read;
        while (count <= limit &&
               (read = await artifact.Content.ReadAsync(buffer.AsMemory(count), ct).ConfigureAwait(false)) != 0)
            count += read;
        return count > 0 && count <= limit ? buffer[..count] : throw new InvalidDataException("Tamaño de índice inválido.");
    }

    private static FileStream OpenForRead(string path)
    {
        for (var parent = Directory.GetParent(path); parent is not null; parent = parent.Parent)
            RejectLink(parent.FullName);
        RejectLink(path);
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous);
    }

    private static void RejectLink(string path)
    {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("La actualización no admite enlaces.");
    }
}
