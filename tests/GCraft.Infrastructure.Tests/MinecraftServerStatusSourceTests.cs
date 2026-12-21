using System.Net;
using System.Net.Sockets;
using System.Text;
using GCraft.Core.Catalog;
using GCraft.Infrastructure.Catalog;
using Xunit;

namespace GCraft.Infrastructure.Tests;

public sealed class MinecraftServerStatusSourceTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("""{"version":{"name":"1.21.1","protocol":767},"players":{"online":2,"max":10}}""", 2, 10)]
    [InlineData("""{"version":{"name":"1.21.1","protocol":767}}""", null, null)]
    public async Task SendsOnlyAStatusRequestAndReadsTheReportedPlayers(string json, int? online, int? max)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var target = new CatalogServer("test", "Test", "127.0.0.1", port, "1.21.1");
        var result = new MinecraftServerStatusSource().QueryAsync(target, Token);

        using (var client = await listener.AcceptTcpClientAsync(Token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), Token))
        {
            using var stream = client.GetStream();
            var handshakeLength = new byte[1];
            await stream.ReadExactlyAsync(handshakeLength, Token);
            var request = new byte[handshakeLength[0] + 2];
            await stream.ReadExactlyAsync(request, Token);
            Assert.Equal(0, request[0]);
            Assert.Equal(new byte[] { (byte)(port >> 8), (byte)port, 1, 1, 0 }, request[^5..]);
            var packet = StatusPacket(json);
            Assert.True(packet.Length < 128);
            await stream.WriteAsync(new byte[] { (byte)packet.Length }, Token);
            await stream.WriteAsync(packet, Token);
        }

        Assert.Equal(new ServerStatus(ServerAvailability.Online, online, max), await result);
    }

    [Theory]
    [InlineData("arkeology.aternos.me", ServerAvailability.Offline)]
    [InlineData("arkeology.other.test", ServerAvailability.Online)]
    public void OnlyTreatsTheAternosOfflineMessageAsDisconnectedOnAternos(string host, ServerAvailability availability)
    {
        const string json = """{"version":{},"description":{"text":"§cThis server","extra":[{"text":" is offline."}]}}""";
        Assert.Equal(availability, MinecraftServerStatusSource.ReadStatus(StatusPacket(json), host).Availability);
    }

    [Fact]
    public async Task ClosingWithoutAStatusReplyIsDifferentFromOffline()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var target = new CatalogServer("test", "Test", "127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port, "1.21.1");
        var result = new MinecraftServerStatusSource().QueryAsync(target, Token);
        using (await listener.AcceptTcpClientAsync(Token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), Token)) { }
        Assert.Equal(ServerAvailability.NoResponse, (await result).Availability);
    }

    private static byte[] StatusPacket(string json)
    {
        var data = Encoding.UTF8.GetBytes(json);
        Assert.True(data.Length < 128);
        return [0, (byte)data.Length, ..data];
    }
}
