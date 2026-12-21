using System.Text.RegularExpressions;

namespace GCraft.Core.Catalog;

public static partial class CatalogReleaseAssets
{
    public const string BaseUrl = "https://github.com/GusConZ/GCraft.Catalog/releases/download/";

    public static bool IsAssetUrl(string url, string? serverId = null)
    {
        var match = AssetUrlPattern().Match(url);
        if (!match.Success) return false;
        var destination = match.Groups["server"].Value;
        return CatalogServer.IsValidId(destination) && (serverId is null || destination == serverId);
    }

    [GeneratedRegex(@"\Ahttps://github\.com/GusConZ/GCraft\.Catalog/releases/download/(?<server>[a-z0-9-]{1,48})-[a-f0-9]{32}/(mods|configs|resourcepacks|shaderpacks|root|bundles)-[a-f0-9]{64}\.(jar|zip|json5?|toml|properties|cfg|txt)\z")]
    private static partial Regex AssetUrlPattern();
}
