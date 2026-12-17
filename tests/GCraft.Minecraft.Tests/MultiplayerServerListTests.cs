using GCraft.Core.Catalog;
using GCraft.Minecraft.Launch;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class MultiplayerServerListTests : IDisposable
{
    private static readonly CatalogServer Server = new("arkeology", "Arkeology", "arkeology.aternos.me", 34929, "1.21.1");
    private static readonly byte[] Header = Convert.FromHexString("0A0000090007736572766572730A000000");
    private static readonly byte[] PersonalServer = Convert.FromHexString(
        "0800046E616D650009506572736F6E616C210800026970000A686F73742E6C6F63616C01000E61636365707454657874757265730000");
    private static readonly byte[] ArkeologyServer = Convert.FromHexString(
        "0800046E616D65000941726B656F6C6F67790800026970001A61726B656F6C6F67792E617465726E6F732E6D653A333439323900");
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("gcraft-servers-");
    private string FilePath => Path.Combine(root.FullName, "servers.dat");

    [Fact]
    public void CreatesAReadableListAndRepeatedCallsAreIdentical()
    {
        Save();
        var expected = new byte[] { 1 }.Concat(ArkeologyServer).Append((byte)0);
        Assert.Equal(Header.Concat(expected), File.ReadAllBytes(FilePath));
        Save();
        Assert.Equal(Header.Concat(expected), File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void PreservesExistingEntriesAndUnrelatedRootTags()
    {
        var trailingMetadata = Convert.FromHexString("0300036578740000002A00");
        File.WriteAllBytes(FilePath, [.. Header, 1, .. PersonalServer, .. trailingMetadata]);

        Save();
        Save();

        byte[] expected = [.. Header, 2, .. PersonalServer, .. ArkeologyServer, .. trailingMetadata];
        Assert.Equal(expected, File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void MakesAnExistingHiddenEntryVisibleWithoutAddingADuplicate()
    {
        var hidden = Convert.FromHexString("01000668696464656E01");
        File.WriteAllBytes(FilePath, [.. Header, 1, .. ArkeologyServer[..^1], .. hidden, 0, 0]);

        Save();

        hidden[^1] = 0;
        byte[] expected = [.. Header, 1, .. ArkeologyServer[..^1], .. hidden, 0, 0];
        Assert.Equal(expected, File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void UsesTheVanillaBackupIfTheMainFileIsMissing()
    {
        byte[] original = [.. Header, 1, .. PersonalServer, 0];
        File.WriteAllBytes(FilePath + "_old", original);

        Save();

        byte[] expected = [.. Header, 2, .. PersonalServer, .. ArkeologyServer, 0];
        Assert.Equal(expected, File.ReadAllBytes(FilePath));
        Assert.Equal(original, File.ReadAllBytes(FilePath + "_old"));
    }

    [Fact]
    public void RefusesToOverwriteADamagedList()
    {
        byte[] damaged = [.. Header, 1, 8];
        File.WriteAllBytes(FilePath, damaged);

        Assert.Throws<InvalidDataException>(Save);

        Assert.Equal(damaged, File.ReadAllBytes(FilePath));
        Assert.Single(root.GetFiles());
    }

    private void Save() => MultiplayerServerList.EnsureSaved(root.FullName, Server, TestContext.Current.CancellationToken);
    public void Dispose() => root.Delete(true);
}
