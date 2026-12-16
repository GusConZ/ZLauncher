using GCraft.Core.Catalog;
using Xunit;

namespace GCraft.Core.Tests;

public sealed class ServerCatalogTests
{
    private static readonly CatalogServer Valid = new("sur", "Región Sur", "sur.example.org", 25565, "1.21.1");

    [Fact]
    public void CatalogIsASnapshotAndAllowsEmptyLists()
    {
        CatalogServer[] items = [Valid, Valid with { Id = "norte", Host = "192.0.2.1", Port = 65535 }];
        var catalog = new ServerCatalog(items);
        items[0] = items[1];
        Assert.Equal(Valid, catalog.Servers[0]);
        Assert.Empty(new ServerCatalog([]).Servers);
    }

    [Theory]
    [InlineData("https://sur.example.org")]
    [InlineData("sur.example.org:25565")]
    [InlineData("../ejemplo.org")]
    [InlineData("sur..example.org")]
    [InlineData("-sur.example.org")]
    [InlineData("sur.example.org\n")]
    [InlineData("127.1")]
    [InlineData("256.0.0.1")]
    public void RejectsInvalidHosts(string host) =>
        Assert.Throws<InvalidDataException>(() => new ServerCatalog([Valid with { Host = host }]));

    [Fact]
    public void RejectsInvalidMetadataAndDuplicateIds()
    {
        Assert.Throws<InvalidDataException>(() => new ServerCatalog([Valid, Valid]));
        CatalogServer?[] invalid = [null, Valid with { Id = "../" }, Valid with { Name = " " },
            Valid with { Name = "Texto\u202E" }, Valid with { Port = 0 }, Valid with { Port = 65536 },
            Valid with { MinecraftVersion = "1.2/3" }, Valid with { MinecraftVersion = "1.2.3.4" }];
        foreach (var item in invalid)
            Assert.Throws<InvalidDataException>(() => new ServerCatalog([item]));
    }

    [Fact]
    public void LimitsServerCount()
    {
        var entries = Enumerable.Range(1, 129).Select(n => Valid with { Id = $"s-{n}" }).ToArray();
        Assert.Throws<InvalidDataException>(() => new ServerCatalog(entries));
        Assert.Equal(128, new ServerCatalog(entries[..128]).Servers.Count);
    }
}
