using GCraft.Core.Catalog;

namespace GCraft.Core.Profiles;

/// <summary>Vincula el perfil local elegido a los servidores autorizados en el catálogo vigente.</summary>
public sealed class CatalogLocalProfiles : ILocalProfilePolicy
{
    private volatile ServerCatalog? authorizedCatalog;

    public void Bind(CatalogResult? result) => authorizedCatalog =
        result?.Origin is CatalogOrigin.Remote or CatalogOrigin.RemoteWithoutCache
            ? result.Catalog
            : null;

    public bool Matches(CatalogServer server) => server.AcceptsLocalProfiles() &&
        authorizedCatalog?.Servers.Contains(server) == true;

    private volatile LocalProfileName? selected;

    public void Select(LocalProfileName? name) => selected = name;

    // Un nombre escrito de nuevo representa otra selección, incluso si coincide el texto.
    public bool Allows(LocalProfileName name) => name is not null && ReferenceEquals(selected, name);
}
