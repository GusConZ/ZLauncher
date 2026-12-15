namespace GCraft.Core.Profiles;

public interface ILocalProfileStore
{
    Task<LocalProfileName?> LoadAsync(CancellationToken cancellationToken);
    Task SaveAsync(LocalProfileName name, CancellationToken cancellationToken);
}
