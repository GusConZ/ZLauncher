namespace GCraft.Core.Catalog;

public interface IServerIconSource
{
    Task<IReadOnlyDictionary<string, CatalogIcon>> LoadIconIndexAsync(CancellationToken token);
    Task<byte[]> LoadIconAsync(string serverId, CatalogIcon icon, CancellationToken token);
}
