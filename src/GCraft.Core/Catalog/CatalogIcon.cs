using System.Text.RegularExpressions;

namespace GCraft.Core.Catalog;

public sealed partial record CatalogIcon(string Url, int Size, string Sha256)
{
    public const int MaxBytes = 256 * 1024;

    public bool IsValidFor(string serverId)
    {
        if (Size is <= 0 or > MaxBytes || Sha256 is not { Length: 64 } ||
            !Sha256.All(char.IsAsciiHexDigit) || Url is not { Length: <= 512 })
            return false;

        var match = IconUrl().Match(Url);
        return match.Success && match.Groups["server"].Value == serverId && CatalogServer.IsValidId(serverId);
    }

    [GeneratedRegex(@"\Ahttps://raw\.githubusercontent\.com/GusConZ/GCraft\.Catalog/(?:main|[a-f0-9]{40})/servers/(?<server>[a-z0-9-]{1,48})/icon\.(?:png|jpe?g)\z")]
    private static partial Regex IconUrl();
}
