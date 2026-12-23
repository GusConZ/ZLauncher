using GCraft.Core.Catalog;
using GCraft.Core.Instances;
using GCraft.Core.Profiles;

namespace GCraft.Core.Minecraft;

public enum ConnectionRequirement
{
    Ready, SelectServer, RefreshCatalog, ExampleServer, CompatibleVersion,
    ActiveInstance, VerifiedInstallation, AuthorizedProfile, LocalProfilesNotAllowed
}

public sealed record DirectConnection(
    CatalogResult? Catalog, CatalogServer? Server, GameInstance? Instance,
    MinecraftInstallation? Installation, LocalProfile? Profile)
{
    public bool UsesLocalProfile { get; private init; }
    public bool JoinServer { get; init; } = true;

    public static DirectConnection ForLocalProfile(CatalogResult? catalog, CatalogServer? server, GameInstance? instance,
        MinecraftInstallation? installation, LocalProfile? profile) => new(catalog, server, instance, installation, profile)
        { UsesLocalProfile = true };

    public ConnectionRequirement Requirement
    {
        get
        {
            if (Server is null) return ConnectionRequirement.SelectServer;
            if (Catalog?.Origin is not (CatalogOrigin.Remote or CatalogOrigin.RemoteWithoutCache) ||
                     !Catalog.Catalog.Servers.Contains(Server))
                return ConnectionRequirement.RefreshCatalog;
            if (Server.IsExample())
                return ConnectionRequirement.ExampleServer;
            if (UsesLocalProfile && !Server.AcceptsLocalProfiles())
                return ConnectionRequirement.LocalProfilesNotAllowed;
            if (!(Server.Pack?.Supports(Server.MinecraftVersion) ?? MinecraftCompatibility.SupportsVersion(Server.MinecraftVersion)))
                return ConnectionRequirement.CompatibleVersion;
            if (Instance is null || Instance.Id == Guid.Empty) return ConnectionRequirement.ActiveInstance;
            if (Server.Pack is not null &&
                (Instance.ServerId != Server.Id || Instance.MinecraftVersion != Server.MinecraftVersion))
                return ConnectionRequirement.ActiveInstance;
            if (Instance.MinecraftVersion != Server.MinecraftVersion) return ConnectionRequirement.CompatibleVersion;
            if (Installation is null) return ConnectionRequirement.VerifiedInstallation;
            if (!(MinecraftCompatibility.SupportsVersion(Installation.Version.Id) ||
                  MinecraftCompatibility.SupportsExternalVersion(Installation.Version.Id)) ||
                Installation.Version.Type != "release" ||
                Installation.Version.JavaMajorVersion != MinecraftCompatibility.RequiredJava(Installation.Version.Id))
                return ConnectionRequirement.CompatibleVersion;
            if (Installation.Version.Id != Server.MinecraftVersion ||
                Installation.RuntimeProfileUrl != Server.Pack?.RuntimeProfiles?.Installation)
                return ConnectionRequirement.VerifiedInstallation;
            return Profile is null ? ConnectionRequirement.AuthorizedProfile : ConnectionRequirement.Ready;
        }
    }
}

public interface IDirectConnectionService
{
    /// <summary>La finalización indica que se inició el cliente, sin confirmar el acceso al servidor.</summary>
    Task<IRunningGame> StartAsync(DirectConnection request, IProgress<InstallationProgress> progress, CancellationToken token);
}

public interface IRunningGame : IDisposable
{
    Task WaitForExitAsync(CancellationToken token);
    bool RequestClose();
}

public interface IInstallationVerifier
{
    Task VerifyAsync(MinecraftInstallation installation, IProgress<InstallationProgress> progress, CancellationToken token);
}
