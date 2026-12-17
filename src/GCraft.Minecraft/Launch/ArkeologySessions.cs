using CmlLib.Core.Auth;
using GCraft.Core.Catalog;
using GCraft.Core.Profiles;

namespace GCraft.Minecraft.Launch;

/// <summary>El modo local solo se ofrece en el destino offline configurado por su administrador.</summary>
public sealed class ArkeologySessions(ArkeologyProfile selection) : ILocalSessionAuthority
{
    public bool Allows(LocalProfileName name) => selection.Allows(name);

    public MSession? GetAuthorizedSession(LocalProfile profile, CatalogServer server) =>
        selection.Matches(server) && Allows(profile.Name)
            ? MSession.CreateOfflineSession(profile.Name.Value)
            : null;
}
