using GCraft.Core.Instances;
using GCraft.Core.Minecraft;
using GCraft.Core.Catalog;
using GCraft.Core.Profiles;

namespace GCraft.Minecraft.Instances;

public sealed class InstanceManager(IInstanceStore store) : IInstanceManager
{
    private const string SupportedVersion = "1.21.1";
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

            var instance = new GameInstance(Guid.NewGuid(), name, SupportedVersion);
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
            if (!state.Items.Any(i => i.Id == id && i.MinecraftVersion == SupportedVersion))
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
        if (active.MinecraftVersion != SupportedVersion || installation.Version.Id != SupportedVersion ||
            installation.Version.Type != "release" || installation.Version.JavaMajorVersion != 21)
            throw new InvalidOperationException("La instalación no es compatible con la instancia.");

        return new InstanceLocation(active, store.GetGameDirectory(active.Id), installation);
    }

    public async Task<InstanceState> PrepareForServerAsync(CatalogServer server, CancellationToken token)
    {
        if (server.Pack is null || !CatalogServer.IsValidId(server.Id) || server.MinecraftVersion != SupportedVersion)
            throw new InvalidOperationException("El modpack no es compatible con las instancias locales.");

        await changes.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var state = await store.LoadAsync(token).ConfigureAwait(false);
            var instance = state.Items.SingleOrDefault(item => item.ServerId == server.Id);
            if (instance is not null && instance.MinecraftVersion != SupportedVersion)
                throw new InvalidOperationException("La instancia del modpack usa otra versión de Minecraft.");

            if (instance is null && server.Id == ArkeologyProfile.ServerId)
            {
                instance = state.Items.SingleOrDefault(item => item.ServerId is null &&
                    item.MinecraftVersion == SupportedVersion &&
                    item.Name.Equals("Arkeology", StringComparison.OrdinalIgnoreCase));
                if (instance is not null)
                    await store.BindServerAsync(instance.Id, server.Id, token).ConfigureAwait(false);
            }
            if (instance is null)
            {
                var name = GameInstance.IsValidName(server.Name) ? server.Name : server.Id;
                instance = new GameInstance(Guid.NewGuid(), name, SupportedVersion) { ServerId = server.Id };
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
