using GCraft.App.ViewModels;
using GCraft.Core.Profiles;
using Xunit;

namespace GCraft.App.Tests;

public sealed class MainWindowViewModelTests
{
    private readonly MemoryStore store = new();
    private readonly TestPolicy policy = new();
    private MainWindowViewModel CreateModel() => new(store, policy, TestContext.Current.CancellationToken);

    [Fact]
    public async Task InvalidInputCannotBeSaved()
    {
        var model = CreateModel();
        model.Name = "bad name";

        Assert.False(model.SaveCommand.CanExecute(null));
        await model.SaveAsync();

        Assert.Null(store.Saved);
        Assert.Null(model.CurrentProfile);
    }

    [Fact]
    public async Task SavedNameDoesNotGrantPermissionEvenAfterReload()
    {
        var model = CreateModel();
        model.Name = "Player_1";
        Assert.True(model.SaveCommand.CanExecute(null));
        await model.SaveAsync();

        Assert.False(model.SaveCommand.CanExecute(null));
        Assert.Null(model.CurrentProfile);

        var reopened = CreateModel();
        await reopened.LoadAsync();
        Assert.Equal("Player_1", reopened.Name);
        Assert.Null(reopened.CurrentProfile);
        Assert.False(reopened.ShowPrompt);
        Assert.False(reopened.SaveCommand.CanExecute(null));
        Assert.Equal("Player_1", reopened.PlayerName);
        Assert.Null(reopened.CurrentProfile);
        Assert.True(reopened.ChangeProfileCommand.CanExecute(null));
        reopened.ChangeProfileCommand.Execute(null);
        Assert.True(reopened.ShowPrompt);
        Assert.Equal("Player_1", reopened.Name);
        reopened.Name = "Player_2";
        await reopened.SaveAsync();
        Assert.Equal("Player_2", store.Saved?.Value);
    }

    [Fact]
    public async Task RechecksPolicyAndDoesNotActivateUnsavedEdits()
    {
        policy.Allowed = true;
        var model = CreateModel();
        model.Name = "Player_1";
        Assert.Null(model.CurrentProfile);
        await model.SaveAsync();
        Assert.Equal("Player_1", model.CurrentProfile?.Name.Value);

        policy.Allowed = false;
        Assert.Null(model.CurrentProfile);
        policy.Allowed = true;
        model.ChangeProfileCommand.Execute(null);
        model.Name = "Player_2";
        Assert.Null(model.CurrentProfile);
    }

    [Fact]
    public async Task FailedSaveIsRetryableAndDoesNotExposeErrorDetails()
    {
        policy.Allowed = true;
        var model = CreateModel();
        model.Name = "Player_1";
        store.FailSave = true;
        await model.SaveAsync();

        Assert.Null(model.CurrentProfile);
        Assert.DoesNotContain("private-path", model.Status);
        Assert.True(model.SaveCommand.CanExecute(null));
        store.FailSave = false;
        await model.SaveAsync();
        Assert.Equal("Player_1", model.CurrentProfile?.Name.Value);
    }

    [Fact]
    public async Task OfflineIsTheOnlyDefaultAndChangingProfileKeepsTheLastName()
    {
        var model = CreateModel();
        await model.LoadAsync();
        Assert.True(model.CanEdit);
        Assert.False(model.ShowMicrosoft);
        Assert.False(model.MicrosoftCommand.CanExecute(null));
        Assert.False(model.SaveCommand.CanExecute(null));
        model.Name = "Prueba";
        await model.SaveAsync();
        Assert.False(model.ShowPrompt);
        Assert.Equal("Modo offline", model.Mode);
        Assert.Null(model.CurrentProfile);
        model.Name = "Ignorado";
        Assert.Equal("Prueba", model.PlayerName);
        model.ChangeProfileCommand.Execute(null);
        Assert.Equal("Prueba", model.Name);
        store.FailSave = true;
        await model.SaveAsync();
        Assert.True(model.HasPlayer);
    }

    [Fact]
    public async Task TemporaryModePreservesOriginalProfile()
    {
        var model = CreateModel();
        model.Name = "Anterior";
        await model.SaveAsync();
        model.ChangeProfileCommand.Execute(null);
        store.FailSave = true;
        model.Name = "Temporal";
        await model.SaveAsync();
        Assert.True(model.CanContinueWithoutSaving);
        model.ContinueWithoutSavingCommand.Execute(null);
        Assert.Equal("Temporal", model.PlayerName);
        Assert.Equal("Anterior", store.Saved?.Value);
        Assert.Null(model.CurrentProfile);
    }

    [Fact]
    public async Task OfficialIdentityDoesNotOverwriteLocalNameAndSignsOutOnChange()
    {
        var official = new Official();
        var model = new MainWindowViewModel(store, policy, TestContext.Current.CancellationToken)
            { Microsoft = official, Name = "Local" };
        await model.SaveAsync();
        model.ChangeProfileCommand.Execute(null);
        Assert.Equal(0, official.Calls);
        policy.Allowed = true;
        await model.SignInAsync();
        Assert.True(model.IsOfficial);
        Assert.Equal("Cuenta", model.PlayerName);
        Assert.Equal("Local", store.Saved?.Value);
        model.ChangeProfileCommand.Execute(null);
        Assert.True(official.SignedOut);
        Assert.Equal("Local", model.Name);
        Assert.Null(model.CurrentProfile);
    }

    [Fact]
    public async Task CancellationPreventsDoubleLoginAndLeavesPromptUsable()
    {
        var official = new Official { Wait = true };
        var model = new MainWindowViewModel(store, policy, TestContext.Current.CancellationToken)
            { Microsoft = official, Name = "Local" };
        var pending = model.SignInAsync();
        Assert.False(model.CanEdit);
        await model.SignInAsync();
        await model.SaveAsync();
        Assert.Equal(1, official.Calls);
        model.CancelSignInCommand.Execute(null);
        await pending;
        Assert.True(model.CanEdit);
        Assert.True(official.SignedOut);
        Assert.False(model.HasPlayer);
        Assert.Null(store.Saved);
    }

    private sealed class Official : IMicrosoftSignIn
    {
        public bool Wait { get; init; }
        public int Calls { get; private set; }
        public bool SignedOut { get; private set; }

        public async Task<LocalProfileName> SignInAsync(IProgress<SignInStage> progress, CancellationToken token)
        {
            Calls++;
            if (Wait) await Task.Delay(Timeout.Infinite, token);
            Assert.True(LocalProfileName.TryCreate("Cuenta", out var name));
            return name;
        }

        public void SignOut() => SignedOut = true;
    }

    private sealed class TestPolicy : ILocalProfilePolicy
    {
        public bool Allowed { get; set; }
        public bool Allows(LocalProfileName name) => Allowed;
    }

    private sealed class MemoryStore : ILocalProfileStore
    {
        public LocalProfileName? Saved { get; private set; }
        public bool FailSave { get; set; }
        public Task<LocalProfileName?> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(Saved);

        public Task SaveAsync(LocalProfileName name, CancellationToken cancellationToken)
        {
            if (FailSave) throw new IOException("private-path");
            Saved = name;
            return Task.CompletedTask;
        }
    }
}
