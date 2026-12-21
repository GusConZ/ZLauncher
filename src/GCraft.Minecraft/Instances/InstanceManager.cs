using GCraft.Core.Instances;
using GCraft.Core.Minecraft;
using GCraft.Core.Catalog;

namespace GCraft.Minecraft.Instances;

public sealed class InstanceManager(IInstanceStore store) : IInstanceManager
{
    private readonly SemaphoreSlim changes = new(1, 1);

    public Task<InstanceState> LoadAsync(CancellationToken token) => store.LoadAsync(token);

    public async Task<InstanceState> CreateAsync(string name, CancellationToken token)
    {
        if (!GameInstance.IsValidName(name))
            throw new ArgumentException("Nombre de instancia inválido.", nameof(name));

        await changes.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var state = await store.LoadAsync(token).ConfigureAwait(false);
            if (state.Items.Any(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Ya existe una instancia con ese nombre.");

            var instance = new GameInstance(Guid.NewGuid(), name, MinecraftCompatibility.DefaultVersion);
            await store.CreateAsync(instance, token).ConfigureAwait(false);
            return await ActivateAsync(instance.Id, token).ConfigureAwait(false);
        }
        finally
        {
            changes.Release();
        }
    }

    public async Task<InstanceState> SelectAsync(Guid id, CancellationToken token)
    {
        await changes.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var state = await store.LoadAsync(token).ConfigureAwait(false);
            if (!state.Items.Any(i => i.Id == id && (MinecraftCompatibility.SupportsVersion(i.MinecraftVersion) ||
                MinecraftCompatibility.SupportsExternalVersion(i.MinecraftVersion))))
                throw new InvalidOperationException("La instancia no está disponible para esta versión.");

            return await ActivateAsync(id, token).ConfigureAwait(false);
        }
        finally
        {
            changes.Release();
        }
    }

    public async Task<InstanceLocation> ResolveActiveAsync(MinecraftInstallation installation, CancellationToken token)
    {
        var state = await store.LoadAsync(token).ConfigureAwait(false);
        var active = state.Active ?? throw new InvalidOperationException("Selecciona una instancia.");
        if (!(MinecraftCompatibility.SupportsVersion(active.MinecraftVersion) ||
              MinecraftCompatibility.SupportsExternalVersion(active.MinecraftVersion)) ||
            installation.Version.Id != active.MinecraftVersion || installation.Version.Type != "release" ||
            installation.Version.JavaMajorVersion != MinecraftCompatibility.RequiredJava(active.MinecraftVersion))
            throw new InvalidOperationException("La instalación no es compatible con la instancia.");

        return new InstanceLocation(active, store.GetGameDirectory(active.Id), installation);
    }

    public async Task<InstanceState> PrepareForServerAsync(CatalogServer server, CancellationToken token)
    {
        if (server.Pack is null || !CatalogServer.IsValidId(server.Id) ||
            !server.Pack.Supports(server.MinecraftVersion))
            throw new InvalidOperationException("El modpack no es compatible con las instancias locales.");

        await changes.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var state = await store.LoadAsync(token).ConfigureAwait(false);
            var instance = state.Items.SingleOrDefault(item =>
                item.ServerId == server.Id && item.MinecraftVersion == server.MinecraftVersion);

            if (instance is null && server.Id == CatalogServer.ArkeologyId)
            {
                instance = state.Items.SingleOrDefault(item => item.ServerId is null &&
                    item.MinecraftVersion == server.MinecraftVersion &&
                    item.Name.Equals("Arkeology", StringComparison.OrdinalIgnoreCase));
                if (instance is not null)
                    await store.BindServerAsync(instance.Id, server.Id, token).ConfigureAwait(false);
            }
            if (instance is null)
            {
                var name = GameInstance.IsValidName(server.Name) ? server.Name : server.Id;
                if (state.Items.Any(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    name = name[..Math.Min(name.Length, 36)] + " " + server.MinecraftVersion.Replace('.', '-');
                instance = new GameInstance(Guid.NewGuid(), name, server.MinecraftVersion) { ServerId = server.Id };
                await store.CreateAsync(instance, token).ConfigureAwait(false);
            }
            if (state.ActiveId == instance.Id)
                return await store.LoadAsync(token).ConfigureAwait(false);
            return await ActivateAsync(instance.Id, token).ConfigureAwait(false);
        }
        finally { changes.Release(); }
    }

    private async Task<InstanceState> ActivateAsync(Guid id, CancellationToken token)
    {
        await store.SaveActiveAsync(id, token).ConfigureAwait(false);
        return await store.LoadAsync(token).ConfigureAwait(false);
    }
}
