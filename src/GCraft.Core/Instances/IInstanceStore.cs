namespace GCraft.Core.Instances;

public interface IInstanceStore
{
    Task<InstanceState> LoadAsync(CancellationToken token);
    Task CreateAsync(GameInstance instance, CancellationToken token);
    Task SaveActiveAsync(Guid id, CancellationToken token);
    string GetGameDirectory(Guid id);
}
