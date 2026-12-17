using System.Text.RegularExpressions;

namespace GCraft.Core.Catalog;

public sealed record ClientMod(string File, string Url, long Size, string Sha256);

public sealed record ClientPack(string Loader, string Version, IReadOnlyList<ClientMod> Mods)
{
    public void Validate(string minecraft)
    {
        if (minecraft != "1.21.1" || (Loader, Version) is not (("fabric", "0.20.1") or ("forge", "52.1.20")) ||
            Mods is not { Count: <= 256 })
            throw new InvalidDataException("Cargador o paquete incompatible.");

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var mod in Mods)
        {
            if (mod is null || mod.File is not { Length: <= 128 } ||
                !Regex.IsMatch(mod.File, @"\A[A-Za-z0-9][A-Za-z0-9._+\-]*\.jar\z") ||
                Regex.IsMatch(mod.File, @"\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
                !names.Add(mod.File) || mod.Size is <= 0 or > 268435456 ||
                (total += mod.Size) > 2147483648L ||
                mod.Sha256 is not { Length: 64 } || !mod.Sha256.All(char.IsAsciiHexDigit) ||
                mod.Url is not { Length: <= 512 } ||
                !Regex.IsMatch(mod.Url, @"\Ahttps://cdn\.modrinth\.com/data/[A-Za-z0-9]+/versions/[A-Za-z0-9]+/[A-Za-z0-9._+%\-]+\.jar\z") ||
                Uri.UnescapeDataString(mod.Url[(mod.Url.LastIndexOf('/') + 1)..]) != mod.File)
                throw new InvalidDataException("Archivo del paquete inválido o repetido.");
        }
    }
}
