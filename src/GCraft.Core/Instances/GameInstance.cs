namespace GCraft.Core.Instances;

public sealed record GameInstance(Guid Id, string Name, string MinecraftVersion)
{
    public string? ServerId { get; init; }

    public static bool IsValidName(string? name) =>
        name is { Length: >= 1 and <= 48 } && name == name.Trim() &&
        name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_') &&
        name.Any(char.IsLetterOrDigit);
}

public sealed record InstanceState(IReadOnlyList<GameInstance> Items, Guid? ActiveId, int Skipped = 0)
{
    public GameInstance? Active => Items.FirstOrDefault(item => item.Id == ActiveId);
}
