using GCraft.Core.Minecraft;
using GCraft.Core.Catalog;

namespace GCraft.Core.Instances;

public interface IInstanceManager
{
    Task<InstanceState> LoadAsync(CancellationToken token);
    Task<InstanceState> CreateAsync(string name, CancellationToken token);
    Task<InstanceState> SelectAsync(Guid id, CancellationToken token);
    Task<InstanceState> PrepareForServerAsync(CatalogServer server, CancellationToken token);
    Task<InstanceLocation> ResolveActiveAsync(MinecraftInstallation installation, CancellationToken token);
}

public sealed record InstanceLocation(GameInstance Instance, string GameDirectory, MinecraftInstallation Installation);
