using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using GCraft.Core.Catalog;

namespace GCraft.Infrastructure.Catalog;

internal sealed class SignedCatalog
{
    internal const int MaxBytes = 256 * 1024;
    internal const int SignatureSize = 64;
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        MaxDepth = 7
    };

    private readonly ECParameters publicKey;

    public SignedCatalog(string encodedKey)
    {
        try
        {
            if (encodedKey.Length is 0 or > 256) throw new InvalidDataException();
            var bytes = Convert.FromBase64String(encodedKey);
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(bytes, out var read);
            publicKey = key.ExportParameters(false);
            if (read != bytes.Length || publicKey.Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value)
                throw new InvalidDataException("Se requiere una clave pública P-256.");
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException or NotSupportedException)
        {
            throw new InvalidDataException("Clave pública de catálogo inválida.");
        }
    }

    public ServerCatalog Verify(ReadOnlySpan<byte> json, ReadOnlySpan<byte> signature)
    {
        try
        {
            using var key = ECDsa.Create(publicKey);
            if (json.Length is 0 or > MaxBytes || signature.Length != SignatureSize ||
                !key.VerifyData(json, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
                throw new InvalidDataException("Firma de catálogo inválida.");

            var document = JsonSerializer.Deserialize<Document>(json, Json);
            if (document?.Schema is not (1 or 2) || document.Servers is null ||
                (document.Schema == 2) != document.Servers.Any(s => s?.Pack is not null))
                throw new InvalidDataException("Esquema de catálogo incompatible.");
            return new ServerCatalog(document.Servers);
        }
        catch (Exception ex) when (ex is JsonException or CryptographicException)
        {
            throw new InvalidDataException("No se pudo validar el catálogo.");
        }
    }

    private sealed record Document(int Schema, CatalogServer?[] Servers);
}
