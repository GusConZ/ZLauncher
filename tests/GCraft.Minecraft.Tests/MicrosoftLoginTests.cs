using System.Net;
using GCraft.Core.Profiles;
using GCraft.Minecraft.Launch;
using XboxAuthNet.OAuth;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class MicrosoftLoginTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChecksOwnershipBeforeReadingProfile(bool licensed)
    {
        var handler = new SimulatedServices(licensed);
        using var http = new HttpClient(handler);
        var adapter = new MicrosoftLogin(Guid.NewGuid());
        var sample = new MicrosoftOAuthResponse { AccessToken = "unit-test", ExpiresOn = DateTimeOffset.UtcNow.AddMinutes(10) };
        var token = TestContext.Current.CancellationToken;
        var verification = adapter.VerifyAsync(sample, http, new Progress<SignInStage>(), token);
        if (licensed)
        {
            var result = await verification;
            Assert.Equal("Prueba", result.Value.Username);
            Assert.True(result.IsValid(TimeProvider.System));
        }
        else
        {
            Assert.NotNull(await Record.ExceptionAsync(() => verification));
        }
        Assert.Contains("/entitlements/mcstore", handler.Paths);
        Assert.Equal(licensed, handler.Paths.Contains("/minecraft/profile"));
    }

    private sealed class SimulatedServices(bool licensed) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var path = request.RequestUri!.AbsolutePath;
            Paths.Add(path);
            var json = path switch
            {
                "/user/authenticate" or "/xsts/authorize" =>
                    """{"IssueInstant":"2026-01-01T00:00:00Z","NotAfter":"2099-01-01T00:00:00Z","Token":"unit-test","DisplayClaims":{"xui":[{"uhs":"123","xid":"456"}]}}""",
                "/authentication/login_with_xbox" =>
                    """{"username":"Prueba","access_token":"unit-test","token_type":"Bearer","expires_in":3600,"roles":[]}""",
                "/entitlements/mcstore" when licensed => """{"items":[{"name":"game_minecraft"},{"name":"product_minecraft"}]}""",
                "/entitlements/mcstore" => """{"items":[]}""",
                "/minecraft/profile" =>
                    """{"id":"10000000000000000000000000000001","name":"Prueba","skins":[],"capes":[]}""",
                _ => throw new InvalidOperationException(path)
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }
}
