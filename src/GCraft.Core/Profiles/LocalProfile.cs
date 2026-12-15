namespace GCraft.Core.Profiles;

/// <summary>Decide si el entorno actual permite usar el nombre local indicado.</summary>
public interface ILocalProfilePolicy
{
    bool Allows(LocalProfileName name);
}

/// <summary>Perfil local para el entorno consultado. No acredita propiedad del juego.</summary>
public sealed class LocalProfile
{
    private LocalProfile(LocalProfileName name) => Name = name;

    public LocalProfileName Name { get; }

    public static LocalProfile? CreateIfAllowed(LocalProfileName name, ILocalProfilePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(policy);
        return policy.Allows(name) ? new LocalProfile(name) : null;
    }
}
