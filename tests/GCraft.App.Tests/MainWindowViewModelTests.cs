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
        Assert.Contains("requiere autorización", reopened.Status);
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
