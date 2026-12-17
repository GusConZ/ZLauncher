using CmlLib.Core.Auth;
using GCraft.Core.Catalog;
using GCraft.Core.Profiles;
using GCraft.Minecraft.Launch;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class PlayerAccountsTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly CatalogServer server = new("sur", "Sur", "sur.test", 25565, "1.21.1");
    private readonly Progress<SignInStage> progress = new();

    [Fact]
    public void MicrosoftRequiresBothExplicitOptInAndClientId()
    {
        var id = Guid.NewGuid().ToString("D");
        Assert.Null(PlayerAccounts.Create(false, id).Microsoft);
        Assert.Null(PlayerAccounts.Create(true, null).Microsoft);
        Assert.Null(PlayerAccounts.Create(true, "incorrecto").Microsoft);
        Assert.Null(PlayerAccounts.Create(true, Guid.Empty.ToString("D")).Microsoft);
        Assert.NotNull(PlayerAccounts.Create(true, id).Microsoft);
        Assert.True(LocalProfileName.TryCreate("Prueba", out var name));
        Assert.False(PlayerAccounts.Create(false, null).Allows(name));
    }

    [Fact]
    public void LocalAccessRequiresExplicitAuthorityForNameAndDestination()
    {
        var authority = new EnvironmentAuthority(server);
        var accounts = PlayerAccounts.Create(false, null, authority);
        Assert.True(LocalProfileName.TryCreate("Prueba", out var name));
        Assert.True(LocalProfileName.TryCreate("Otro", out var other));
        Assert.False(accounts.Allows(other));
        var profile = LocalProfile.CreateIfAllowed(name, accounts);
        Assert.NotNull(profile);
        Assert.Null(accounts.GetAuthorizedSession(profile, server with { Port = 25566 }));
        Assert.NotNull(accounts.GetAuthorizedSession(profile, server));
        authority.Revoked = true;
        Assert.Null(accounts.GetAuthorizedSession(profile, server));
    }

    private sealed class EnvironmentAuthority(CatalogServer destination) : ILocalSessionAuthority
    {
        public bool Revoked { get; set; }
        public bool Allows(LocalProfileName name) => !Revoked && name.Value == "Prueba";
        public MSession? GetAuthorizedSession(LocalProfile profile, CatalogServer target) =>
            target == destination ? new MSession { Username = profile.Name.Value } : null;
    }

    [Fact]
    public async Task SignOutRevokesSessionAndAnIdenticalLocalNameNeverInheritsIt()
    {
        var accounts = new PlayerAccounts(new Login(), null, TimeProvider.System);
        var verified = await accounts.SignInAsync(progress, Token);
        var profile = LocalProfile.CreateIfAllowed(verified, accounts);
        Assert.NotNull(profile);
        Assert.NotNull(accounts.GetAuthorizedSession(profile, server));
        Assert.True(LocalProfileName.TryCreate(verified.Value, out var alias));
        Assert.False(accounts.Allows(alias));
        accounts.SignOut();
        Assert.Null(accounts.GetAuthorizedSession(profile, server));
        await accounts.SignInAsync(progress, Token);
        Assert.False(accounts.Allows(verified));
    }

    [Fact]
    public async Task ExpiryStopsAnAlreadySelectedProfile()
    {
        var time = new Clock();
        var accounts = new PlayerAccounts(new Login(), null, time);
        var name = await accounts.SignInAsync(progress, Token);
        var profile = LocalProfile.CreateIfAllowed(name, accounts);
        Assert.NotNull(profile);
        time.Offset = TimeSpan.FromHours(2);
        Assert.False(accounts.Allows(name));
        Assert.Null(accounts.GetAuthorizedSession(profile, server));
    }

    [Theory]
    [InlineData("bad name", false)]
    [InlineData("Prueba", true)]
    public async Task RejectsUnusableResultsAndConcealsProviderDetails(string name, bool fail)
    {
        var accounts = new PlayerAccounts(new Login { Name = name, Fail = fail }, null, TimeProvider.System);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => accounts.SignInAsync(progress, Token));
        Assert.DoesNotContain("interno", error.ToString());
    }

    [Fact]
    public async Task LateCompletionCannotRestoreRevokedAccount()
    {
        var login = new Login();
        var accounts = new PlayerAccounts(login, null, TimeProvider.System);
        login.OnLogin = accounts.SignOut;
        await Assert.ThrowsAsync<InvalidOperationException>(() => accounts.SignInAsync(progress, Token));
    }

    private sealed class Clock : TimeProvider
    {
        public TimeSpan Offset { get; set; }
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + Offset;
    }

    private sealed class Login : IMicrosoftLogin
    {
        public Action? OnLogin { get; set; }
        public string Name { get; init; } = "Prueba";
        public bool Fail { get; init; }
        public Task<VerifiedSession> AuthenticateAsync(IProgress<SignInStage> stage, CancellationToken token)
        {
            OnLogin?.Invoke();
            if (Fail) throw new IOException("interno");
            var sample = new MSession { Username = Name, UUID = Guid.NewGuid().ToString("N"), AccessToken = "unit-test" };
            return Task.FromResult(new VerifiedSession(sample, DateTimeOffset.UtcNow.AddHours(1)));
        }
    }
}
