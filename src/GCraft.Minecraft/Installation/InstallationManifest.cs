using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using GCraft.Core.Minecraft;

namespace GCraft.Minecraft.Installation;

internal sealed record InstallationFile(string Path, Uri Url, long Size, string Sha256);

internal sealed record InstallationManifest(
    int Schema, string Version, int JavaMajor, string JavaComponent, InstallationFile[] Files)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    internal string JavaDirectory => $"runtime/windows-x64/{JavaComponent}";
    internal string VersionBase => $"versions/{Version}/{Version}";

    internal static InstallationManifest Verify(
        byte[] data, byte[] signature, byte[] publicKey, IInstallationSource source)
    {
        using var verifier = ECDsa.Create();
        verifier.ImportSubjectPublicKeyInfo(publicKey, out var consumed);
        if (consumed != publicKey.Length ||
            verifier.ExportParameters(false).Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value ||
            !verifier.VerifyData(data, signature, HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new InvalidDataException("Firma del manifiesto de instalación inválida.");

        try
        {
            var manifest = JsonSerializer.Deserialize<InstallationManifest>(data, Options)
                ?? throw new InvalidDataException("Falta el manifiesto de instalación.");
            manifest.Validate(source);
            return manifest;
        }
        catch (JsonException)
        {
            throw new InvalidDataException("Formato de manifiesto de instalación incompatible.");
        }
    }

    private void Validate(IInstallationSource source)
    {
        if (Schema != 1 || !SafeSegment(Version) || !SafeSegment(JavaComponent) || JavaMajor <= 0 ||
            Files.Length is 0 or > 20000)
            throw new InvalidDataException("Esquema o versión de instalación inválidos.");

        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var file in Files)
        {
            if (file is null || file.Size is < 0 or > 512 * 1024 * 1024 ||
                (file.Path == VersionBase + ".json" && file.Size > 2 * 1024 * 1024) ||
                (file.Path == JavaDirectory + "/release" && file.Size > 64 * 1024) ||
                file.Sha256.Length != 64 || !file.Sha256.All(char.IsAsciiHexDigit) ||
                !source.IsAllowed(file.Url) || !AllowedPath(file.Path) || !paths.Add(file.Path))
                throw new InvalidDataException("Archivo de instalación inválido o duplicado.");

            total += file.Size;
            if (total > 4L * 1024 * 1024 * 1024)
                throw new InvalidDataException("La instalación supera el límite de 4 GiB.");
        }

        string[] required =
        [
            VersionBase + ".json", VersionBase + ".jar",
            JavaDirectory + "/bin/javaw.exe", JavaDirectory + "/bin/java.exe",
            JavaDirectory + "/bin/server/jvm.dll", JavaDirectory + "/release"
        ];
        if (!required.All(paths.Contains) ||
            !paths.Any(p => p.StartsWith("libraries/", StringComparison.Ordinal)) ||
            !paths.Any(p => p.StartsWith("assets/indexes/", StringComparison.Ordinal)) ||
            !paths.Any(p => p.StartsWith("assets/objects/", StringComparison.Ordinal)) ||
            Files.Any(f => f.Size == 0 && required.Contains(f.Path, StringComparer.OrdinalIgnoreCase)))
            throw new InvalidDataException("Faltan componentes de Java o Minecraft.");
    }

    private bool AllowedPath(string path) =>
        path.Length <= 512 && path.Split('/').All(SafeSegment) &&
        (path == VersionBase + ".json" || path == VersionBase + ".jar" ||
         path.StartsWith(JavaDirectory + "/", StringComparison.Ordinal) ||
         path.StartsWith("libraries/", StringComparison.Ordinal) ||
         path.StartsWith("assets/", StringComparison.Ordinal));

    private static bool SafeSegment(string segment)
    {
        if (segment.Length is 0 or > 255 || segment.EndsWith('.') ||
            !segment.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-' or '+'))
            return false;

        var device = segment.Split('.')[0].ToUpperInvariant();
        return device is not ("CON" or "PRN" or "AUX" or "NUL") &&
               !(device.Length == 4 && (device[..3] is "COM" or "LPT") && char.IsAsciiDigit(device[3]));
    }
}
