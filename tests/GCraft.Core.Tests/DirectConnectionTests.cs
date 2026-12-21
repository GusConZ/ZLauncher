using GCraft.Core.Catalog;
using GCraft.Core.Instances;
using GCraft.Core.Minecraft;
using GCraft.Core.Profiles;
using Xunit;

namespace GCraft.Core.Tests;

public sealed class DirectConnectionTests : ILocalProfilePolicy
{
    public bool Allows(LocalProfileName name) => true;

    private DirectConnection Create(string host = "sur.test", string version = "1.21.1")
    {
        var server = new CatalogServer("sur", "Sur", host, 25566, version);
        Assert.True(LocalProfileName.TryCreate("TestPlayer", out var name));
        return new DirectConnection(new CatalogResult(new ServerCatalog([server]), CatalogOrigin.Remote), server,
            new GameInstance(Guid.NewGuid(), "Sur", "1.21.1"),
            new MinecraftInstallation(new("1.21.1", "release", 21), "runtime", "javaw.exe"),
            LocalProfile.CreateIfAllowed(name, this));
    }

    [Fact]
    public void RequestsTheCatalogVersionWhenAnotherSupportedInstallationIsActive()
    {
        var request = Create(version: "1.21");
        var updated = request with { Instance = request.Instance! with { MinecraftVersion = "1.21" } };
        Assert.Equal(ConnectionRequirement.VerifiedInstallation, updated.Requirement);
        var installation = updated.Installation! with { Version = new("1.21", "release", 21) };
        Assert.Equal(ConnectionRequirement.Ready, (updated with { Installation = installation }).Requirement);
    }

    [Fact]
    public void RequiresAllInputsAndTheExactCatalogEntry()
    {
        var request = Create();
        Assert.Equal(ConnectionRequirement.Ready, request.Requirement);
        Assert.Equal(ConnectionRequirement.SelectServer, (request with { Server = null }).Requirement);
        Assert.Equal(ConnectionRequirement.RefreshCatalog, (request with { Catalog = null }).Requirement);
        Assert.Equal(ConnectionRequirement.RefreshCatalog,
            (request with { Server = request.Server! with { Port = 1234 } }).Requirement);
        Assert.Equal(ConnectionRequirement.RefreshCatalog,
            (request with { Catalog = request.Catalog! with { Origin = CatalogOrigin.Cache } }).Requirement);
        Assert.Equal(ConnectionRequirement.ActiveInstance, (request with { Instance = null }).Requirement);
        Assert.Equal(ConnectionRequirement.VerifiedInstallation, (request with { Installation = null }).Requirement);
        Assert.Equal(ConnectionRequirement.AuthorizedProfile, (request with { Profile = null }).Requirement);
    }

    [Theory]
    [InlineData("norte.example.org")]
    [InlineData("SUR.EXAMPLE.ORG")]
    [InlineData("example.org")]
    public void ExampleServersAreDisplayOnly(string host) =>
        Assert.Equal(ConnectionRequirement.ExampleServer, Create(host).Requirement);

    [Theory]
    [InlineData("1.20.1", "release", 21)]
    [InlineData("1.21.1", "snapshot", 21)]
    [InlineData("1.21.1", "release", 17)]
    public void RequiresMatchingVanillaAndJava(string id, string type, int java)
    {
        var request = Create();
        Assert.Equal(ConnectionRequirement.CompatibleVersion,
            (request with { Installation = request.Installation! with { Version = new(id, type, java) } }).Requirement);
        Assert.Equal(ConnectionRequirement.CompatibleVersion,
            (request with { Instance = request.Instance! with { MinecraftVersion = "1.20.1" } }).Requirement);
        Assert.Equal(ConnectionRequirement.CompatibleVersion, Create(version: "1.20.1").Requirement);
    }
}
