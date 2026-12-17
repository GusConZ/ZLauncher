using GCraft.Core.Catalog;

namespace GCraft.Core.Profiles;

/// <summary>Selección local explícita para el servidor privado del administrador.</summary>
public sealed class ArkeologyProfile : ILocalProfilePolicy
{
    public const string ServerId = "arkeology";
    private volatile CatalogServer? destination;

    public void Bind(CatalogResult? result) => destination =
        result?.Origin is CatalogOrigin.Remote or CatalogOrigin.RemoteWithoutCache
            ? result.Catalog.Servers.SingleOrDefault(s => s.Id == ServerId && s.Pack is not null)
            : null;

    public bool Matches(CatalogServer server) => destination == server;

    private volatile LocalProfileName? selected;

    public void Select(LocalProfileName? name) => selected = name;

    // Un nombre escrito de nuevo representa otra selección, incluso si coincide el texto.
    public bool Allows(LocalProfileName name) => name is not null && ReferenceEquals(selected, name);
}
