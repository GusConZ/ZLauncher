using GCraft.Infrastructure;
using Xunit;

namespace GCraft.Infrastructure.Tests;

public sealed class LauncherDataDirectoryTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("zl-data-");

    [Fact]
    public void MovesTheWholeLegacyDirectoryOnFirstStart()
    {
        var legacy = root.CreateSubdirectory("GCraft");
        var world = legacy.CreateSubdirectory(Path.Combine("Instances", "example", "game", "saves"));
        File.WriteAllText(Path.Combine(world.FullName, "world.txt"), "my world");
        var profile = legacy.CreateSubdirectory("Config");
        File.WriteAllText(Path.Combine(profile.FullName, "local-profile.json"), "my profile");

        var destination = LauncherDataDirectory.Prepare(root.FullName);

        Assert.Equal(Path.Combine(root.FullName, ".zlauncher"), destination);
        Assert.Equal("my world", File.ReadAllText(Path.Combine(destination, "Instances", "example", "game", "saves", "world.txt")));
        Assert.Equal("my profile", File.ReadAllText(Path.Combine(destination, "Config", "local-profile.json")));
        Assert.False(Directory.Exists(legacy.FullName));
        Assert.Equal(destination, LauncherDataDirectory.Prepare(root.FullName));
    }

    [Fact]
    public void KeepsBothDirectoriesIfTheNewOneAlreadyExists()
    {
        var legacy = root.CreateSubdirectory("GCraft");
        var target = root.CreateSubdirectory(".zlauncher");
        File.WriteAllText(Path.Combine(legacy.FullName, "save"), "old");
        File.WriteAllText(Path.Combine(target.FullName, "save"), "new");

        Assert.Equal(target.FullName, LauncherDataDirectory.Prepare(root.FullName));
        Assert.Equal("old", File.ReadAllText(Path.Combine(legacy.FullName, "save")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(target.FullName, "save")));
    }

    public void Dispose() => root.Delete(recursive: true);
}
