using GCraft.App.ViewModels;
using GCraft.Core.Minecraft;
using Xunit;

namespace GCraft.App.Tests;

public sealed class InstallationViewModelTests
{
    [Fact]
    public async Task CanCancelWithoutStartingAnotherInstallation()
    {
        var installer = new PendingInstaller();
        var model = new InstallationViewModel(installer, TestContext.Current.CancellationToken);
        model.InstallCommand.Execute(null);
        Assert.True(model.IsBusy);
        Assert.False(model.InstallCommand.CanExecute(null));
        Assert.True(model.CancelCommand.CanExecute(null));
        model.InstallCommand.Execute(null);
        Assert.Equal(1, installer.Calls);

        model.CancelCommand.Execute(null);
        await model.Running;
        Assert.False(model.IsBusy);
        Assert.Equal("Instalación cancelada", model.Status);
        Assert.True(model.InstallCommand.CanExecute(null));
        Assert.False(model.CancelCommand.CanExecute(null));
    }

    [Fact]
    public async Task SuccessfulVerificationAllowsRepeatingTheCheck()
    {
        var installer = new PendingInstaller();
        var model = new InstallationViewModel(installer, TestContext.Current.CancellationToken);
        var running = model.InstallAsync();
        installer.Reporter!.Report(new InstallationProgress(10, 10, 12345, 12345, Verifying: true));
        installer.Completion.SetResult(new MinecraftInstallation(
            new MinecraftVersionInfo("1.21.1", "release", 21), "test", "javaw.exe"));
        await running;
        Assert.Contains("1.21.1", model.Status);
        Assert.Contains("Java 21", model.Status);
        Assert.Equal("Verificar de nuevo", model.ButtonText);
        Assert.Equal(100, model.Percent);
        Assert.True(model.InstallCommand.CanExecute(null));
    }

    [Fact]
    public async Task IntegrityErrorDoesNotExposeInternalPaths()
    {
        var installer = new PendingInstaller();
        var model = new InstallationViewModel(installer, TestContext.Current.CancellationToken);
        installer.Completion.SetException(new InvalidDataException("private-folder"));
        await model.InstallAsync();
        Assert.DoesNotContain("private-folder", model.Status);
        Assert.Contains("verificación", model.Status);
        Assert.False(model.IsBusy);
    }

    [Fact]
    public void DisabledOutsideWorkspace()
    {
        var model = new InstallationViewModel(null, TestContext.Current.CancellationToken);
        Assert.False(model.InstallCommand.CanExecute(null));
        Assert.False(model.CancelCommand.CanExecute(null));
    }

    private sealed class PendingInstaller : IVanillaInstaller
    {
        public int Calls { get; private set; }
        public IProgress<InstallationProgress>? Reporter { get; private set; }
        public TaskCompletionSource<MinecraftInstallation> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<MinecraftInstallation> InstallAsync(IProgress<InstallationProgress> progress,
            CancellationToken cancellationToken)
        {
            Calls++;
            Reporter = progress;
            return Completion.Task.WaitAsync(cancellationToken);
        }
    }
}
