namespace GCraft.Core.Profiles;

public enum SignInStage { Browser, Xbox, Ownership, Profile }

/// <summary>Solo expone el nombre verificado. La sesión del juego queda en el adaptador.</summary>
public interface IMicrosoftSignIn
{
    Task<LocalProfileName> SignInAsync(IProgress<SignInStage> progress, CancellationToken token);
    void SignOut();
}
