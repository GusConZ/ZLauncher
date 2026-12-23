using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GCraft.Core.Catalog;

namespace GCraft.Infrastructure.Catalog;

public sealed class MinecraftServerStatusSource : IServerStatusSource
{
    private const int MaxPacketSize = 64 * 1024;
    private static readonly ServerStatus NoResponse = new(ServerAvailability.NoResponse);
    private static readonly ServerStatus Offline = new(ServerAvailability.Offline);

    public async Task<ServerStatus> QueryAsync(CatalogServer server, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(4));
        var ct = deadline.Token;
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(server.Host, server.Port, ct).ConfigureAwait(false);
            using var stream = client.GetStream();
            await stream.WriteAsync(BuildRequest(server), ct).ConfigureAwait(false);
            var length = await ReadPacketLengthAsync(stream, ct).ConfigureAwait(false);
            if (length is < 2 or > MaxPacketSize) return NoResponse;

            var packet = new byte[length];
            await stream.ReadExactlyAsync(packet, ct).ConfigureAwait(false);
            return ReadStatus(packet, server.Host);
        }
        catch (SocketException error) when (error.SocketErrorCode == SocketError.ConnectionRefused)
        {
            token.ThrowIfCancellationRequested();
            return Offline;
        }
        catch (Exception error) when (error is SocketException or IOException or InvalidDataException or
            JsonException or InvalidOperationException or OperationCanceledException)
        {
            token.ThrowIfCancellationRequested();
            return NoResponse;
        }
    }

    private static byte[] BuildRequest(CatalogServer server)
    {
        using var handshake = new MemoryStream();
        handshake.WriteByte(0); // Handshake
        var protocol = server.MinecraftVersion switch
        {
            "1.21" or "1.21.1" => 767u,
            "1.21.11" => 774u,
            "26.2" => 776u,
            _ => uint.MaxValue
        };
        WriteVarInt(handshake, protocol);
        var host = Encoding.UTF8.GetBytes(server.Host);
        WriteVarInt(handshake, (uint)host.Length);
        handshake.Write(host);
        handshake.WriteByte((byte)(server.Port >> 8));
        handshake.WriteByte((byte)server.Port);
        handshake.WriteByte(1); // Estado

        using var request = new MemoryStream();
        WriteVarInt(request, (uint)handshake.Length);
        handshake.WriteTo(request);
        request.Write([1, 0]); // Longitud e ID de Status Request
        return request.ToArray();
    }

    private static async Task<int> ReadPacketLengthAsync(NetworkStream stream, CancellationToken token)
    {
        var bytes = new byte[5];
        for (var i = 0; i < bytes.Length; i++)
        {
            await stream.ReadExactlyAsync(bytes.AsMemory(i, 1), token).ConfigureAwait(false);
            if ((bytes[i] & 128) == 0)
            {
                var offset = 0;
                return ReadVarInt(bytes.AsSpan(0, i + 1), ref offset);
            }
        }
        throw new InvalidDataException("Longitud de paquete inválida.");
    }

    internal static ServerStatus ReadStatus(byte[] packet, string host)
    {
        var offset = 0;
        if (ReadVarInt(packet, ref offset) != 0) return NoResponse;
        var jsonLength = ReadVarInt(packet, ref offset);
        if (jsonLength != packet.Length - offset) return NoResponse;
        using var document = JsonDocument.Parse(packet.AsMemory(offset), new JsonDocumentOptions
        {
            MaxDepth = 16, AllowDuplicateProperties = false
        });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return NoResponse;
        var hasVersion = root.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.Object;
        var hasPlayers = root.TryGetProperty("players", out var players) && players.ValueKind == JsonValueKind.Object;
        if (host.EndsWith(".aternos.me", StringComparison.OrdinalIgnoreCase) &&
            (hasVersion && version.TryGetProperty("name", out var name) && IsOfflineText(name) ||
             root.TryGetProperty("description", out var description) && IsOfflineText(description)))
            return Offline;
        if (!hasVersion && !hasPlayers) return NoResponse;

        return new(ServerAvailability.Online, PlayerCount("online"), PlayerCount("max"));

        int? PlayerCount(string name) => hasPlayers && players.TryGetProperty(name, out var value) &&
            value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count) && count >= 0 ? count : null;
    }

    private static bool IsOfflineText(JsonElement element)
    {
        var text = new StringBuilder();
        AppendText(element);
        var normalized = Regex.Replace(text.ToString(), "§[0-9a-fk-orx]", "",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Trim();
        return normalized.Equals("Offline", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("Server is offline", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("This server is offline", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("This server is offline.", StringComparison.OrdinalIgnoreCase);

        void AppendText(JsonElement part)
        {
            if (part.ValueKind == JsonValueKind.String) text.Append(part.GetString());
            else if (part.ValueKind == JsonValueKind.Array)
                foreach (var item in part.EnumerateArray()) AppendText(item);
            else if (part.ValueKind == JsonValueKind.Object)
            {
                if (part.TryGetProperty("text", out var value)) AppendText(value);
                if (part.TryGetProperty("extra", out var extra)) AppendText(extra);
            }
        }
    }

    private static void WriteVarInt(Stream stream, uint value)
    {
        while (value > 127)
        {
            stream.WriteByte((byte)((value & 127) | 128));
            value >>= 7;
        }
        stream.WriteByte((byte)value);
    }

    private static int ReadVarInt(ReadOnlySpan<byte> bytes, ref int offset)
    {
        var value = 0;
        for (var shift = 0; shift <= 28 && offset < bytes.Length; shift += 7)
        {
            var next = bytes[offset++];
            if (shift == 28 && next > 7) break;
            value |= (next & 127) << shift;
            if ((next & 128) == 0) return value;
        }
        throw new InvalidDataException("VarInt inválido en la respuesta del servidor.");
    }
}
