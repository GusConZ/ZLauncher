namespace GCraft.Core.Catalog;

public enum ServerAvailability { Online, Offline, NoResponse }

public sealed record ServerStatus(ServerAvailability Availability, int? Players = null, int? Capacity = null);

public interface IServerStatusSource
{
    Task<ServerStatus> QueryAsync(CatalogServer server, CancellationToken token);
}
