using GCraft.Core.Catalog;
using GCraft.Core.Profiles;
using GCraft.Minecraft.Launch;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class ArkeologySessionsTests
{
    [Fact]
    public void OnlyTheConfirmedPlayerAndVerifiedDestinationAreAccepted()
    {
        var selection = new ArkeologyProfile();
        var accounts = PlayerAccounts.Create(false, null, new ArkeologySessions(selection));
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
