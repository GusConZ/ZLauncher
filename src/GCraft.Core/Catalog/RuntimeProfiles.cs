using System.Text.RegularExpressions;

namespace GCraft.Core.Catalog;

public sealed record RuntimeProfiles(string Installation, string? Loader = null)
{
    public const string BaseUrl = "https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/profiles/";

    public static bool IsProfileUrl(string? url) => url is not null &&
        Regex.IsMatch(url, @"\A" + Regex.Escape(BaseUrl) + @"[a-f0-9]{64}\.json\z");

    public bool Supports(string minecraft, string loader, string? version) =>
        MinecraftCompatibility.SupportsExternalVersion(minecraft) && IsProfileUrl(Installation) &&
        (loader == "vanilla"
            ? version is null && Loader is null
            : loader is "fabric" or "forge" or "neoforge" &&
              version is not null && Regex.IsMatch(version, @"\A[0-9][0-9A-Za-z.\-]{0,47}\z") &&
              IsProfileUrl(Loader));
}
