using System.Net;
using System.Net.Http.Headers;
using GCraft.Infrastructure.Downloads;
using Xunit;

namespace GCraft.Infrastructure.Tests;

public sealed class PackFileSourceTests
{
    [Theory]
    [InlineData(416, false)]
    [InlineData(200, false)]
    [InlineData(206, true)]
    [InlineData(206, false)]
    public async Task ChecksRangeBeforePassingBytesToWriter(int status, bool correct)
    {
        using var source = new PackFileSource(new Handler(status, correct));
        bool? append = null;
        Task Download() => source.TransferAsync(new Uri("https://cdn.modrinth.com/test.zip"), 2, 4,
            (_, resumed) => { append = resumed; return Task.CompletedTask; }, TestContext.Current.CancellationToken);
        if (status == 206 && !correct)
        {
            await Assert.ThrowsAsync<InvalidDataException>(Download);
            Assert.Null(append);
            return;
        }
        await Download();
        Assert.Equal(correct, append);
    }

    private sealed class Handler(int status, bool correct) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (status == 416 && request.Headers.Range is null)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[4]) });
            Assert.Equal("bytes=2-", request.Headers.Range?.ToString());
            var content = new ByteArrayContent(new byte[status == 206 ? 2 : 4]);
            if (status == 206) content.Headers.ContentRange = new ContentRangeHeaderValue(correct ? 2 : 1, 3, 4);
            return Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = content });
        }
    }
}
