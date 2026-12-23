namespace GCraft.Core.Catalog;

public static class MinecraftCompatibility
{
    public const string DefaultVersion = "1.21.1";
    public const int JavaMajor = 21;

    public static bool SupportsVersion(string version) => version is "1.21" or DefaultVersion;

    public static bool SupportsExternalVersion(string version) => version is DefaultVersion or "1.21.11" or "26.2";

    public static int RequiredJava(string minecraft) => minecraft == "26.2" ? 25 : JavaMajor;

    public static bool Supports(string minecraft, string loader, string? version) =>
        SupportsVersion(minecraft) && (loader, version) switch
        {
            ("vanilla", null) => true,
            ("fabric", "0.20.1") or ("forge", "52.1.20") or ("neoforge", "21.1.209") =>
                minecraft == DefaultVersion,
            _ => false
        };
}
