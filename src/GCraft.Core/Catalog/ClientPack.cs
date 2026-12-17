using System.Text.RegularExpressions;

namespace GCraft.Core.Catalog;

public sealed record ClientMod(string File, string Url, long Size, string Sha256);

public sealed record ClientPack(string Loader, string Version, IReadOnlyList<ClientMod> Mods)
{
    public IReadOnlyList<ClientMod> Configs { get; init; } = [];
    public IReadOnlyList<ClientMod> ResourcePacks { get; init; } = [];
    public IReadOnlyList<ClientMod> ShaderPacks { get; init; } = [];

    public void Validate(string minecraft, string? serverId = null)
    {
        if (minecraft != "1.21.1" || (Loader, Version) is not (("fabric", "0.20.1") or ("forge", "52.1.20")) ||
            Mods is null || Configs is null || ResourcePacks is null || ShaderPacks is null ||
            (long)Mods.Count + Configs.Count + ResourcePacks.Count + ShaderPacks.Count > 256)
            throw new InvalidDataException("Cargador o paquete incompatible.");

        long total = 0;
        Check(Mods, IsModrinthUrl, ".jar");
        Check(ResourcePacks, url => IsModrinthUrl(url) || IsGitHubResourcePackUrl(url), ".zip");
        Check(ShaderPacks, IsModrinthUrl, ".zip");
        Check(Configs, IsConfigUrl, ".json", ".toml", ".properties", ".cfg");

        void Check(IReadOnlyList<ClientMod> files, Func<string, bool> isAllowedUrl, params string[] extensions)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var mod in files)
            {
                if (mod is null || mod.File is not { Length: <= 128 } ||
                    !Regex.IsMatch(mod.File, @"\A[A-Za-z0-9][A-Za-z0-9._+\-]*\z") ||
                    !extensions.Contains(Path.GetExtension(mod.File)) ||
                    Regex.IsMatch(mod.File, @"\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
                    !names.Add(mod.File) || mod.Size is <= 0 or > 268435456 ||
                    (total += mod.Size) > 2147483648L ||
                    mod.Sha256 is not { Length: 64 } || !mod.Sha256.All(char.IsAsciiHexDigit) ||
                    mod.Url is not { Length: <= 512 } ||
                    !isAllowedUrl(mod.Url) ||
                    Uri.UnescapeDataString(mod.Url[(mod.Url.LastIndexOf('/') + 1)..]) != mod.File)
                    throw new InvalidDataException("Archivo del paquete inválido o repetido.");
            }
        }

        static bool IsModrinthUrl(string url) =>
            Regex.IsMatch(url, @"\Ahttps://cdn\.modrinth\.com/data/[A-Za-z0-9]+/versions/[A-Za-z0-9]+/[A-Za-z0-9._+%\-]+\z");

        bool IsGitHubResourcePackUrl(string url)
        {
            var match = Regex.Match(url,
                @"\Ahttps://raw\.githubusercontent\.com/GusConZ/GCraft\.Catalog/(?:main|[a-f0-9]{40})/modpacks/(?<id>[a-z0-9-]{1,48})/resourcepacks/[A-Za-z0-9._+%\-]+\.zip\z");
            return match.Success && match.Groups["id"].Value == serverId;
        }

        bool IsConfigUrl(string url)
        {
            var match = Regex.Match(url,
                @"\Ahttps://raw\.githubusercontent\.com/GusConZ/GCraft\.Catalog/(?:main|[a-f0-9]{40})/(?:modpacks/(?<id>[a-z0-9-]{1,48})/)?configs/[A-Za-z0-9._+\-]+\z");
            return match.Success && (!match.Groups["id"].Success || match.Groups["id"].Value == serverId);
        }
    }
}
