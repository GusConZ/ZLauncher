using System.Text.RegularExpressions;

namespace GCraft.Core.Catalog;

public sealed record ClientMod(string File, string Url, long Size, string Sha256);

public sealed record ClientPack(string Loader, string? Version, IReadOnlyList<ClientMod> Mods)
{
    public IReadOnlyList<ClientMod> Configs { get; init; } = [];
    public IReadOnlyList<ClientMod> ResourcePacks { get; init; } = [];
    public IReadOnlyList<ClientMod> ShaderPacks { get; init; } = [];
    public IReadOnlyList<ClientMod> Bundles { get; init; } = [];
    public ClientMod? Options { get; init; }
    public bool UseReleaseAssets { get; init; }
    public RuntimeProfiles? RuntimeProfiles { get; init; }

    public bool Supports(string minecraft) => RuntimeProfiles is { } profiles
        ? profiles.Supports(minecraft, Loader, Version)
        : MinecraftCompatibility.Supports(minecraft, Loader, Version);

    public void Validate(string minecraft, string? serverId = null)
    {
        if (!Supports(minecraft) ||
            Mods is null || Configs is null || ResourcePacks is null || ShaderPacks is null || Bundles is null ||
            Loader == "vanilla" && Mods.Count != 0 ||
            (long)Mods.Count + Configs.Count + ResourcePacks.Count + ShaderPacks.Count + Bundles.Count +
                (Options is null ? 0 : 1) > (UseReleaseAssets ? 512 : 256) ||
            UseReleaseAssets && (serverId is null || !CatalogServer.IsValidId(serverId)) ||
            Options is not null && (!UseReleaseAssets || Options.File != "options.txt"))
            throw new InvalidDataException("Cargador o paquete incompatible.");

        long total = 0;
        Check(Mods, "mods", IsModrinthUrl, ".jar");
        Check(ResourcePacks, "resourcepacks", url => IsModrinthUrl(url) || IsGitHubResourcePackUrl(url), ".zip");
        Check(ShaderPacks, "shaderpacks", IsModrinthUrl, ".zip", ".txt");
        Check(Configs, "configs", IsConfigUrl, ".json", ".json5", ".toml", ".properties", ".cfg", ".txt");
        Check(Bundles, "bundles", _ => false, ".zip");
        if (Options is not null) Check([Options], "root", _ => false, ".txt");

        void Check(IReadOnlyList<ClientMod> files, string category, Func<string, bool> isLegacyUrl, params string[] extensions)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var mod in files)
            {
                if (mod is null || mod.File is not { Length: <= 240 } ||
                    !ValidPath(mod.File) ||
                    !extensions.Contains(Path.GetExtension(mod.File)) ||
                    !names.Add(mod.File) || mod.Size is <= 0 or > 268435456 ||
                    (total += mod.Size) > 2147483648L ||
                    mod.Sha256 is not { Length: 64 } || !mod.Sha256.All(char.IsAsciiHexDigit) ||
                    mod.Url is not { Length: <= 512 } ||
                    !MatchesOrigin(mod, category, isLegacyUrl))
                    throw new InvalidDataException("Archivo del paquete inválido o repetido.");

                for (var separator = mod.File.LastIndexOf('/'); separator >= 0;
                    separator = mod.File.LastIndexOf('/', separator - 1))
                    directories.Add(mod.File[..separator]);
            }
            if (directories.Overlaps(names))
                throw new InvalidDataException("Una ruta del paquete se usa como archivo y carpeta.");

            bool ValidPath(string path)
            {
                if ((!UseReleaseAssets || category != "configs") && path.Contains('/')) return false;
                var pattern = UseReleaseAssets ? @"\A[\p{L}\p{N}][\p{L}\p{N} ._+()\[\],'-]*\z" :
                    @"\A[A-Za-z0-9][A-Za-z0-9._+\-]*\z";
                return path.Split('/').All(segment => segment.Length is > 0 and <= 128 && segment[^1] is not ('.' or ' ') &&
                    Regex.IsMatch(segment, pattern) &&
                    !Regex.IsMatch(segment, @"\A(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]) *(?:\.|\z)",
                        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
            }
        }

        bool MatchesOrigin(ClientMod file, string category, Func<string, bool> isLegacyUrl)
        {
            var extension = Path.GetExtension(file.File);
            var remoteName = file.Url[(file.Url.LastIndexOf('/') + 1)..];
            return UseReleaseAssets
                ? CatalogReleaseAssets.IsAssetUrl(file.Url, serverId) &&
                  remoteName == $"{category}-{file.Sha256.ToLowerInvariant()}{extension}"
                : extension is not (".txt" or ".json5") && isLegacyUrl(file.Url) &&
                  Uri.UnescapeDataString(remoteName) == file.File;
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
