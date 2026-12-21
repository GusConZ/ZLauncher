using GCraft.Core.Catalog;
using GCraft.Core.Profiles;
using GCraft.Minecraft.Launch;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class ArkeologySessionsTests
{
    [Fact]
    public void AdditionalServerMustOptInAndCanRevokeLocalAuthorization()
    {
        var policy = new CatalogLocalProfiles();
        var accounts = new CatalogLocalSessions(policy);
        Assert.True(LocalProfileName.TryCreate("Prueba", out var name));
        policy.Select(name);
        var profile = LocalProfile.CreateIfAllowed(name, accounts)!;
        var server = new CatalogServer("otra-zona", "Otra zona", "zona.test", 25565, "1.21.1")
            { Pack = new("vanilla", null, []) { UseReleaseAssets = true } };
        policy.Bind(new(new ServerCatalog([server]), CatalogOrigin.Remote));
        Assert.Null(accounts.GetAuthorizedSession(profile, server));

        var allowed = server with { AllowLocalProfiles = true };
        policy.Bind(new(new ServerCatalog([allowed]), CatalogOrigin.RemoteWithoutCache));
        Assert.NotNull(accounts.GetAuthorizedSession(profile, allowed));
        Assert.Null(accounts.GetAuthorizedSession(profile, allowed with { Port = 25566 }));

        policy.Bind(new(new ServerCatalog([allowed]), CatalogOrigin.Cache));
        Assert.Null(accounts.GetAuthorizedSession(profile, allowed));
        var disabled = allowed with { AllowLocalProfiles = false };
        policy.Bind(new(new ServerCatalog([disabled]), CatalogOrigin.Remote));
        Assert.Null(accounts.GetAuthorizedSession(profile, allowed));
        Assert.Null(accounts.GetAuthorizedSession(profile, disabled));
    }

    [Fact]
    public void OnlyTheConfirmedPlayerAndVerifiedDestinationAreAccepted()
    {
        var selection = new CatalogLocalProfiles();
        var accounts = PlayerAccounts.Create(false, null, new CatalogLocalSessions(selection));
        Assert.Null(accounts.Microsoft);
        Assert.True(LocalProfileName.TryCreate("Player_42", out var player));
        Assert.False(accounts.Allows(player));
        selection.Select(player);
        var profile = LocalProfile.CreateIfAllowed(player, accounts);
        Assert.NotNull(profile);
        var server = new CatalogServer("arkeology", "Arkeology", "zona.test", 34929, "1.21.1")
            { Pack = new("fabric", "0.20.1", []) };
        var result = new CatalogResult(new ServerCatalog([server]), CatalogOrigin.Remote);
        Assert.Null(accounts.GetAuthorizedSession(profile, server));
        selection.Bind(result with { Origin = CatalogOrigin.Cache });
        Assert.Null(accounts.GetAuthorizedSession(profile, server));
        selection.Bind(result);
        var session = accounts.GetAuthorizedSession(profile, server);
        Assert.NotNull(session);
        Assert.True(session.CheckIsValid());
        Assert.Equal("Player_42", session.Username);
        Assert.Null(accounts.GetAuthorizedSession(profile, server with { Host = "otro.test" }));
        Assert.Null(accounts.GetAuthorizedSession(profile, server with { Port = 25565 }));
        Assert.Null(accounts.GetAuthorizedSession(profile, server with { MinecraftVersion = "1.20.1" }));

        selection.Select(null);
        Assert.Null(accounts.GetAuthorizedSession(profile, server));
        Assert.True(LocalProfileName.TryCreate("Player_42", out var sameText));
        selection.Select(sameText);
        Assert.False(accounts.Allows(player));
        Assert.True(accounts.Allows(sameText));
    }
}
