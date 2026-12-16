using GCraft.Core.Minecraft;
using GCraft.Minecraft.Installation;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class Vanilla1211InstallerTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(1048577)]
    public async Task RejectsSubstitutedOrOversizedOfficialMetadataBeforeStaging(int length)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
        var source = new TestSource(length);
        var installer = new Vanilla1211Installer(folder, source);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            installer.InstallAsync(new Progress<InstallationProgress>(), TestContext.Current.CancellationToken));
        Assert.InRange(source.Calls, 1, 3);
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public async Task PreCancellationDoesNotStartNetworkAccess()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        var source = new TestSource(0);
        var installer = new Vanilla1211Installer(AppContext.BaseDirectory, source);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            installer.InstallAsync(new Progress<InstallationProgress>(), cancel.Token));
        Assert.Equal(0, source.Calls);
    }

    private sealed class TestSource(int length) : IInstallationSource
    {
        public int Calls { get; private set; }
        public bool IsAllowed(Uri source) => source.Host == "piston-meta.mojang.com";

        public Task<Stream> OpenReadAsync(Uri source, CancellationToken cancellationToken)
        {
            Assert.True(IsAllowed(source));
            Assert.True(cancellationToken.CanBeCanceled);
            Calls++;
            return Task.FromResult<Stream>(new MemoryStream(new byte[length]));
        }
    }
}
