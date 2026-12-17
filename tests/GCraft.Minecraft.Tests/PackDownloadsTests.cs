using System.Security.Cryptography;
using GCraft.Core.Minecraft;
using GCraft.Minecraft.Modpacks;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class PackDownloadsTests : IResumableInstallationSource, IProgress<InstallationProgress>, IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("gcraft-download-");
    private readonly Dictionary<string, byte[]> files = [];
    private readonly List<long> offsets = [];
    private readonly List<InstallationProgress> updates = [];
    private int active, peak;
    private CancellationTokenSource? cancelOnWrite;
    private bool interrupt, ignoreRange;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private PackDownloads Batch(int count = 1)
    {
        var batch = new PackDownloads(this, root.FullName, this, "Prueba");
        for (int i = 0; i < count; i++)
        {
            var url = $"https://example.test/{i}";
            byte[] bytes = [(byte)i, 2, 3, 4];
            files[url] = bytes;
            batch.Add(new(url, Path.Combine(root.FullName, i.ToString()), bytes.Length,
                Convert.ToHexString(SHA256.HashData(bytes))));
        }
        return batch;
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ResumesOrRestartsAfterInterruptedTransfer(bool ignored, bool corrupt)
    {
        interrupt = true;
        await Assert.ThrowsAsync<InvalidDataException>(() => Batch().RunAsync(Token));
        var part = Assert.Single(root.GetFiles("*.part"));
        Assert.Equal(2, part.Length);
        if (corrupt) File.WriteAllBytes(part.FullName, [9, 9]);
        ignoreRange = ignored;
        interrupt = false;
        var batch = Batch();
        await batch.RunAsync(Token);
        Assert.Equal(corrupt ? new long[] { 0, 2, 0 } : new long[] { 0, 2 }, offsets);
        Assert.Equal(new byte[] { 0, 2, 3, 4 }, File.ReadAllBytes(Path.Combine(root.FullName, "0")));
        batch.ClearCompleted();
        Assert.Empty(root.GetFiles("*.part"));
    }

    [Fact]
    public async Task CancellationLeavesPartialForNextAttempt()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        cancelOnWrite = cancellation;
        interrupt = true;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Batch().RunAsync(cancellation.Token));
        Assert.Equal(2, Assert.Single(root.GetFiles("*.part")).Length);
        cancelOnWrite = null;
        interrupt = false;
        await Batch().RunAsync(Token);
        Assert.Equal(new long[] { 0, 2 }, offsets);
    }

    [Fact]
    public async Task LimitsParallelTransfersAndAggregatesProgress()
    {
        await Batch(10).RunAsync(Token);
        Assert.InRange(peak, 2, 4);
        Assert.Equal(10, updates.Last().CompletedFiles);
        Assert.Equal(40, updates.Last().Bytes);
        Assert.Contains(updates, p => p.BytesPerSecond > 0 && p.Bytes < p.TotalBytes);
    }

    async Task IResumableInstallationSource.TransferAsync(Uri source, long offset, long size, Func<Stream, bool, Task> consume,
        CancellationToken cancellationToken)
    {
        lock (offsets)
        {
            offsets.Add(offset);
            peak = Math.Max(peak, ++active);
        }
        try
        {
            await Task.Delay(20, cancellationToken);
            var data = files[source.AbsoluteUri];
            var resumed = offset > 0 && !ignoreRange;
            using var stream = new MemoryStream(interrupt ? data[..2] : resumed ? data[(int)offset..] : data);
            await consume(stream, resumed);
        }
        finally { lock (offsets) active--; }
    }

    public bool IsAllowed(Uri source) => files.ContainsKey(source.AbsoluteUri);
    public Task<Stream> OpenReadAsync(Uri source, CancellationToken cancellationToken) => throw new NotSupportedException();
    void IProgress<InstallationProgress>.Report(InstallationProgress value)
    {
        updates.Add(value);
        if (value.Bytes > 0) cancelOnWrite?.Cancel();
    }
    public void Dispose() => root.Delete(true);
}
