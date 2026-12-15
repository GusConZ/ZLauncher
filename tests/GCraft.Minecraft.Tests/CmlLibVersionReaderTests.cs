using System.Text;
using GCraft.Core.Minecraft;
using Xunit;

namespace GCraft.Minecraft.Tests;

public sealed class CmlLibVersionReaderTests
{
    private readonly IMinecraftVersionReader reader = new CmlLibVersionReader();

    [Fact]
    public async Task ReadsVersionAndJavaWithoutResolvingDownloads()
    {
        using var stream = Descriptor("""
            {
              "id": "1.21.1",
              "type": "release",
              "javaVersion": { "component": "java-runtime-delta", "majorVersion": 21 },
              "downloads": { "client": { "url": "https://example.invalid/client.jar" } }
            }
            """);

        var result = await reader.ReadAsync(stream, TestContext.Current.CancellationToken);

        Assert.Equal(new MinecraftVersionInfo("1.21.1", "release", 21), result);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public async Task DoesNotInventMissingJavaRequirement()
    {
        using var stream = Descriptor("""{"id":"14w02a","type":"snapshot"}""");

        var result = await reader.ReadAsync(stream, TestContext.Current.CancellationToken);

        Assert.Equal(new MinecraftVersionInfo("14w02a", "snapshot", null), result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{"type":"release"}""")]
    [InlineData("""{"id":"1.20"}""")]
    [InlineData("""{"id":"1.20","id":"1.21","type":"release"}""")]
    [InlineData("""{"id":42,"type":"release"}""")]
    [InlineData("""{"id":"../other","type":"release"}""")]
    [InlineData("""{"id":"..\\other","type":"release"}""")]
    [InlineData("""{"id":"1.20","type":"release","javaVersion":{}}""")]
    [InlineData("""{"id":"1.20","type":"release","javaVersion":{"majorVersion":-1}}""")]
    public async Task RejectsInvalidDescriptors(string json)
    {
        using var stream = Descriptor(json);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => reader.ReadAsync(stream, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RejectsOversizedInputBeforeReadingTheEntireStream()
    {
        using var stream = Descriptor("""{"id":"1.20","type":"release"}""".PadRight(3 * 1024 * 1024));

        await Assert.ThrowsAsync<InvalidDataException>(
            () => reader.ReadAsync(stream, TestContext.Current.CancellationToken));
        Assert.True(stream.Position < stream.Length);
    }

    [Fact]
    public async Task CancellationLeavesInputUntouched()
    {
        using var stream = Descriptor("""{"id":"1.20","type":"release"}""");
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.ReadAsync(stream, source.Token));
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public async Task PropagatesCancellationDuringRead()
    {
        using var source = new CancellationTokenSource();
        using var stream = new CancellingStream(source);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.ReadAsync(stream, source.Token));
        Assert.True(stream.CanRead);
    }

    private sealed class CancellingStream(CancellationTokenSource source) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Assert.Equal(source.Token, cancellationToken);
            source.Cancel();
            return base.ReadAsync(buffer, cancellationToken);
        }
    }

    private static MemoryStream Descriptor(string json) => new(Encoding.UTF8.GetBytes(json));
}
