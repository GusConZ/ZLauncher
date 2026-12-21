using System.Security.Cryptography;
using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;

namespace GCraft.Minecraft.Installation;

public sealed class SignedRuntimeFiles(IInstallationSource source, string publicKey)
{
    internal byte[] PublicKey { get; } = Convert.FromBase64String(publicKey);

    internal async Task<(byte[] Data, byte[] Signature)> ReadAsync(string url, int limit, CancellationToken token)
    {
        if (!RuntimeProfiles.IsProfileUrl(url))
            throw new InvalidDataException("Origen de perfil no permitido.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(45));
        var pair = await Task.WhenAll(ReadAsync(new Uri(url), limit, deadline.Token),
            ReadAsync(new Uri(url + ".sig"), 64, deadline.Token)).ConfigureAwait(false);
        var expected = url.Substring(RuntimeProfiles.BaseUrl.Length, 64);
        if (Convert.ToHexStringLower(SHA256.HashData(pair[0])) != expected || pair[1].Length != 64)
            throw new InvalidDataException("El perfil no coincide con su huella o su firma.");

        using var verifier = ECDsa.Create();
        verifier.ImportSubjectPublicKeyInfo(PublicKey, out var consumed);
        if (consumed != PublicKey.Length ||
            verifier.ExportParameters(false).Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value ||
            !verifier.VerifyData(pair[0], pair[1], HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new InvalidDataException("La firma del perfil no es válida.");
        return (pair[0], pair[1]);
    }

    private async Task<byte[]> ReadAsync(Uri address, int limit, CancellationToken token)
    {
        await using var stream = await source.OpenReadAsync(address, token).ConfigureAwait(false);
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int count;
        while ((count = await stream.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
        {
            if (output.Length + count > limit) throw new InvalidDataException("El perfil supera el límite de tamaño.");
            output.Write(buffer, 0, count);
        }
        return output.ToArray();
    }
}
