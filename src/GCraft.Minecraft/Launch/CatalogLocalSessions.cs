using CmlLib.Core.Auth;
using GCraft.Core.Catalog;
using GCraft.Core.Profiles;

namespace GCraft.Minecraft.Launch;

/// <summary>Solo crea sesiones locales para destinos offline autorizados por su administrador.</summary>
public sealed class CatalogLocalSessions(CatalogLocalProfiles selection) : ILocalSessionAuthority
{
    public bool Allows(LocalProfileName name) => selection.Allows(name);

    public MSession? GetAuthorizedSession(LocalProfile profile, CatalogServer server) =>
        selection.Matches(server) && Allows(profile.Name)
            ? MSession.CreateOfflineSession(profile.Name.Value)
            : null;
}
