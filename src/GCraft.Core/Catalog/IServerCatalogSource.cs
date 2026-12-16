namespace GCraft.Core.Catalog;

public enum CatalogStage { Downloading, DownloadingSignature, Verifying, ReadingCache }

public enum CatalogOrigin { Remote, RemoteWithoutCache, Cache }

public sealed record CatalogResult(ServerCatalog Catalog, CatalogOrigin Origin);

public interface IServerCatalogSource
{
    Task<CatalogResult> LoadAsync(IProgress<CatalogStage> progress, CancellationToken token);
}
