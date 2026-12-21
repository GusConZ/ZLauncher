namespace GCraft.Core.Catalog;

public sealed record CatalogServer(string Id, string Name, string Host, int Port, string MinecraftVersion)
{
    public const string ArkeologyId = "arkeology";
    public ClientPack? Pack { get; init; }
    public bool? AllowLocalProfiles { get; init; }

    public bool AcceptsLocalProfiles() => Pack is not null && !IsExample() &&
        (AllowLocalProfiles ?? Id == ArkeologyId);

    public bool IsExample() => Host.Equals("example.org", StringComparison.OrdinalIgnoreCase) ||
        Host.EndsWith(".example.org", StringComparison.OrdinalIgnoreCase);

    public static bool IsValidId(string id) =>
        id.Length is >= 1 and <= 48 && id[0] != '-' && id[^1] != '-' &&
        id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');
}

public sealed class ServerCatalog
{
    public IReadOnlyList<CatalogServer> Servers { get; }

    public ServerCatalog(IReadOnlyList<CatalogServer?> servers)
    {
        if (servers.Count > 128)
            throw new InvalidDataException("El catálogo supera el límite de servidores.");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var entries = new List<CatalogServer>(servers.Count);
        foreach (var server in servers)
        {
            if (server is null || !CatalogServer.IsValidId(server.Id) || !ids.Add(server.Id) ||
                server.Name.Length is < 1 or > 64 || server.Name != server.Name.Trim() ||
                !server.Name.Any(char.IsLetterOrDigit) ||
                !server.Name.All(c => char.IsLetterOrDigit(c) || " ._-()'&".Contains(c)) ||
                !ValidHost(server.Host) || server.Port is < 1 or > 65535 ||
                !ValidVersion(server.MinecraftVersion))
                throw new InvalidDataException("El catálogo contiene un servidor inválido o repetido.");

            server.Pack?.Validate(server.MinecraftVersion, server.Id);
            entries.Add(server);
        }

        Servers = entries.AsReadOnly();
    }

    private static bool ValidHost(string host)
    {
        if (host.Length is < 3 or > 253 || !host.Contains('.')) return false;
        if (System.Net.IPAddress.TryParse(host, out var address))
            return address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                address.ToString() == host;

        var labels = host.Split('.');
        return labels[^1].Any(char.IsAsciiLetter) && labels.All(label =>
            label.Length is >= 1 and <= 63 && label[0] != '-' && label[^1] != '-' &&
            label.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'));
    }

    private static bool ValidVersion(string version) =>
        version.Length is >= 3 and <= 32 && version.All(c => char.IsAsciiDigit(c) || c == '.') &&
        Version.TryParse(version, out var parsed) && parsed.Revision < 0 && parsed.ToString() == version;
}
