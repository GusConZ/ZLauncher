using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.Auth.Microsoft.Authenticators;
using CmlLib.Core.Auth.Microsoft.Sessions;
using GCraft.Core.Profiles;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Identity.Client;
using XboxAuthNet.Game.Authenticators;
using XboxAuthNet.Game.OAuth;
using XboxAuthNet.Game.SessionStorages;
using XboxAuthNet.Game.XboxAuth;
using XboxAuthNet.OAuth;

namespace GCraft.Minecraft.Launch;

internal sealed class MicrosoftLogin(Guid clientId) : IMicrosoftLogin
{
    private const string Scope = "XboxLive.signin";

    public async Task<VerifiedSession> AuthenticateAsync(IProgress<SignInStage> progress, CancellationToken token)
    {
        progress.Report(SignInStage.Browser);
        var client = PublicClientApplicationBuilder.Create(clientId.ToString("D"))
            .WithAuthority(AzureCloudInstance.AzurePublic, AadAuthorityAudience.PersonalMicrosoftAccount)
            .WithRedirectUri("http://localhost").Build();
        var result = await client.AcquireTokenInteractive([Scope])
            .WithUseEmbeddedWebView(false).WithPrompt(Prompt.SelectAccount)
            .ExecuteAsync(token).ConfigureAwait(false);

        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
        return await VerifyAsync(new MicrosoftOAuthResponse
        {
            AccessToken = result.AccessToken, ExpiresOn = result.ExpiresOn, Scope = Scope, TokenType = "Bearer"
        }, http, progress, token).ConfigureAwait(false);
    }

    internal async Task<VerifiedSession> VerifyAsync(MicrosoftOAuthResponse response, HttpClient http,
        IProgress<SignInStage> progress, CancellationToken token)
    {
        var storage = new InMemorySessionStorage();
        var context = new AuthenticateContext(storage, http, token, NullLogger.Instance);
        try
        {
            progress.Report(SignInStage.Xbox);
            var oauth = new MicrosoftOAuthBuilder(new MicrosoftOAuthClientInfo(clientId.ToString("D"), Scope));
            await oauth.FromMicrosoftOAuthResponse(response).ExecuteAsync(context).ConfigureAwait(false);
            await new XboxAuthBuilder().WithAzureTokenPrefix().Basic(JELoginHandler.RelyingParty)
                .ExecuteAsync(context).ConfigureAwait(false);

            var java = new JEAuthenticatorBuilder();
            await java.TokenAuthenticator().ExecuteAsync(context).ConfigureAwait(false);
            progress.Report(SignInStage.Ownership);
            await java.GameOwnershipChecker().ExecuteAsync(context).ConfigureAwait(false);
            progress.Report(SignInStage.Profile);
            await java.ProfileAuthenticator().ExecuteAsync(context).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            var account = JEGameAccount.FromSessionStorage(storage);
            return new VerifiedSession(account.ToLauncherSession(), account.Token!.ExpiresOn.ToUniversalTime());
        }
        finally
        {
            storage.Clear();
        }
    }
}
