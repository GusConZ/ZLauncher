using GCraft.Infrastructure.Downloads;
using Xunit;

namespace GCraft.Infrastructure.Tests;

public sealed class MojangFileSourceTests
{
    [Theory]
    [InlineData("https://piston-meta.mojang.com/version.json")]
    [InlineData("https://piston-data.mojang.com/client.jar")]
    [InlineData("https://libraries.minecraft.net/library.jar")]
    [InlineData("https://resources.download.minecraft.net/ab/asset")]
    public void AllowsOfficialOrigins(string url)
    {
        using var source = new MojangFileSource();
        Assert.True(source.IsAllowed(new Uri(url)));
    }

    [Theory]
    [InlineData("http://piston-data.mojang.com/client.jar")]
    [InlineData("https://piston-data.mojang.com.invalid/client.jar")]
    [InlineData("https://piston-data.mojang.com:444/client.jar")]
    [InlineData("https://user@libraries.minecraft.net/lib.jar")]
    [InlineData("file:///C:/file")]
    [InlineData("relative/path")]
    public async Task RejectsOtherOriginsBeforeRequest(string url)
    {
        using var source = new MojangFileSource();
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            source.OpenReadAsync(new Uri(url, UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken));
    }
}
