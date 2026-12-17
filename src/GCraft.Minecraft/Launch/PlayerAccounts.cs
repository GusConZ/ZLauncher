using CmlLib.Core.Auth;
using GCraft.Core.Catalog;
using GCraft.Core.Profiles;

namespace GCraft.Minecraft.Launch;

/// <summary>Política de perfiles locales restringida a los destinos que los admiten.</summary>
public interface ILocalSessionAuthority : ILocalProfilePolicy, IAuthorizedSessionProvider { }

public sealed class PlayerAccounts : ILocalProfilePolicy, IAuthorizedSessionProvider, IMicrosoftSignIn
{
    private readonly IMicrosoftLogin? login;
    private readonly ILocalSessionAuthority? local;
    private readonly TimeProvider clock;
    private readonly object gate = new();
    private int generation;
    private LocalProfileName? official;
    private VerifiedSession? session;

    public static PlayerAccounts Create(bool showMicrosoft, string? clientId, ILocalSessionAuthority? local = null) =>
        new(showMicrosoft && Guid.TryParseExact(clientId, "D", out var id) && id != Guid.Empty
            ? new MicrosoftLogin(id) : null, local, TimeProvider.System);

    internal PlayerAccounts(IMicrosoftLogin? login, ILocalSessionAuthority? local, TimeProvider clock)
    {
        this.login = login;
        this.local = local;
        this.clock = clock;
    }

    public IMicrosoftSignIn? Microsoft => login is null ? null : this;

    public async Task<LocalProfileName> SignInAsync(IProgress<SignInStage> progress, CancellationToken token)
    {
        if (login is null) throw new InvalidOperationException();
        int attempt;
        lock (gate) attempt = Clear();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        try
        {
            var result = await login.AuthenticateAsync(progress, timeout.Token).ConfigureAwait(false);
            lock (gate)
            {
                timeout.Token.ThrowIfCancellationRequested();
                if (attempt != generation || !result.IsValid(clock) ||
                    !LocalProfileName.TryCreate(result.Value.Username, out var name))
                    throw new InvalidOperationException();

                official = name;
                session = result;
                return name;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw new OperationCanceledException(token);
        }
        catch (Exception)
        {
            // Los errores de los proveedores pueden incluir datos de la cuenta.
            throw new InvalidOperationException("No se pudo validar la cuenta de Minecraft.");
        }
    }

    public bool Allows(LocalProfileName name)
    {
        lock (gate)
        {
            // Un alias local con el mismo texto no puede heredar la sesión de Microsoft.
            if (official is null) return local?.Allows(name) == true;
            return ReferenceEquals(official, name) && session?.IsValid(clock) == true;
        }
    }

    public MSession? GetAuthorizedSession(LocalProfile profile, CatalogServer server)
    {
        lock (gate)
        {
            if (!Allows(profile.Name)) return null;
            return official is null ? local?.GetAuthorizedSession(profile, server) : session?.Value;
        }
    }

    public void SignOut()
    {
        lock (gate) Clear();
    }

    private int Clear()
    {
        official = null;
        session = null;
        return ++generation;
    }
}

internal sealed class VerifiedSession(MSession value, DateTimeOffset expires)
{
    public MSession Value { get; } = value;
    public bool IsValid(TimeProvider clock) => expires > clock.GetUtcNow() && Value.CheckIsValid() &&
        !string.IsNullOrWhiteSpace(Value.AccessToken) && Guid.TryParse(Value.UUID, out var id) && id != Guid.Empty;
}

internal interface IMicrosoftLogin
{
    Task<VerifiedSession> AuthenticateAsync(IProgress<SignInStage> progress, CancellationToken token);
}
