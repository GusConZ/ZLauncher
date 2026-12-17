using GCraft.Core.Catalog;
using GCraft.Core.Instances;
using GCraft.Core.Profiles;

namespace GCraft.Core.Minecraft;

public enum ConnectionRequirement
{
    Ready, SelectServer, RefreshCatalog, ExampleServer, CompatibleVersion,
    ActiveInstance, VerifiedInstallation, AuthorizedProfile
}

public sealed record DirectConnection(
    CatalogResult? Catalog, CatalogServer? Server, GameInstance? Instance,
    MinecraftInstallation? Installation, LocalProfile? Profile)
{
    public bool IsArkeology { get; private init; }

    public static DirectConnection ForArkeology(CatalogResult? catalog, CatalogServer? server, GameInstance? instance,
        MinecraftInstallation? installation, LocalProfile? profile) => new(catalog, server, instance, installation, profile)
        { IsArkeology = true };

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
            if (IsArkeology && (Server.Id != ArkeologyProfile.ServerId || Server.Pack is null))
                return ConnectionRequirement.SelectServer;
            if (Server.MinecraftVersion != "1.21.1") return ConnectionRequirement.CompatibleVersion;
            if (Instance is null || Instance.Id == Guid.Empty) return ConnectionRequirement.ActiveInstance;
            if (Server.Pack is not null && Instance.ServerId != Server.Id) return ConnectionRequirement.ActiveInstance;
            if (Instance.MinecraftVersion != Server.MinecraftVersion) return ConnectionRequirement.CompatibleVersion;
            if (Installation is null) return ConnectionRequirement.VerifiedInstallation;
            if (Installation.Version is not { Id: "1.21.1", Type: "release", JavaMajorVersion: 21 })
                return ConnectionRequirement.CompatibleVersion;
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
