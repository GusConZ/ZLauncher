using System.Buffers.Binary;
using System.Text;
using GCraft.Core.Catalog;
using GCraft.Minecraft.Modpacks;

namespace GCraft.Minecraft.Launch;

internal static class MultiplayerServerList
{
    private const byte End = 0, Byte = 1, String = 8, List = 9, Compound = 10;
    private const int MaxBytes = 8 * 1024 * 1024;
    private static readonly byte[] EmptyList = [Compound, 0, 0, List, 0, 7,
        (byte)'s', (byte)'e', (byte)'r', (byte)'v', (byte)'e', (byte)'r', (byte)'s', End, 0, 0, 0, 0, End];

    internal static void EnsureSaved(string gameDirectory, CatalogServer server, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        PackFiles.Check(gameDirectory);
        var path = Path.Combine(gameDirectory, "servers.dat");
        var original = Read(path);
        var backup = original is null ? Read(path + "_old") : null;
        var source = original ?? backup ?? EmptyList;
        var address = FormattableString.Invariant($"{server.Host}:{server.Port}");
        var updated = AddIfMissing(source, server, address);
        if (original is not null && updated is null) return;

        var stage = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(updated ?? source);
                output.Flush(flushToDisk: true);
            }
            token.ThrowIfCancellationRequested();
            if (original is null) File.Move(stage, path);
            else
            {
                var current = Read(path);
                if (current is null || !current.AsSpan().SequenceEqual(original))
                    throw new IOException("Minecraft modificó la lista de servidores durante el inicio.");
                File.Replace(stage, path, null);
            }
        }
        finally { File.Delete(stage); }
    }

    private static byte[]? Read(string path)
    {
        if (!Path.Exists(path)) return null;
        PackFiles.Check(path);
        using var input = File.OpenRead(path);
        if (input.Length is <= 0 or > MaxBytes) throw InvalidList();
        var bytes = new byte[(int)input.Length];
        input.ReadExactly(bytes);
        return bytes;
    }

    private static byte[]? AddIfMissing(byte[] bytes, CatalogServer server, string address)
    {
        var reader = new NbtReader(bytes);
        if (reader.ReadByte() != Compound) throw InvalidList();
        reader.Text();
        var found = false;
        int typePosition = -1, insertPosition = -1, count = 0, hiddenPosition = -1;
        var alreadyVisible = false;
        var rootEnd = reader.Position;
        while (reader.ReadByte() is var type && type != End)
        {
            var name = reader.Text();
            if (name.SequenceEqual("servers"u8))
            {
                if (found || type != List) throw InvalidList();
                found = true;
                typePosition = reader.Position;
                var elementType = reader.ReadByte();
                count = reader.Count();
                if (elementType != Compound && (elementType != End || count != 0)) throw InvalidList();
                for (var i = 0; i < count; i++)
                {
                    var matches = false;
                    var hidden = -1;
                    while (reader.ReadByte() is var fieldType && fieldType != End)
                    {
                        var key = reader.Text();
                        if (fieldType == String && key.SequenceEqual("ip"u8))
                        {
                            var ip = Encoding.UTF8.GetString(reader.Text()).Trim();
                            matches = string.Equals(ip, address, StringComparison.OrdinalIgnoreCase) ||
                                (server.Port == 25565 && string.Equals(ip, server.Host, StringComparison.OrdinalIgnoreCase));
                        }
                        else if (fieldType == Byte && key.SequenceEqual("hidden"u8))
                        {
                            var position = reader.Position;
                            if (reader.ReadByte() != 0) hidden = position;
                        }
                        else reader.Skip(fieldType, 0);
                    }
                    if (matches && hidden < 0) alreadyVisible = true;
                    else if (matches && hiddenPosition < 0) hiddenPosition = hidden;
                }
                insertPosition = reader.Position;
            }
            else reader.Skip(type, 0);
            rootEnd = reader.Position;
        }
        if (reader.Position != bytes.Length) throw InvalidList();
        if (alreadyVisible) return null;
        if (hiddenPosition >= 0)
        {
            var visible = (byte[])bytes.Clone();
            visible[hiddenPosition] = 0;
            return visible;
        }

        using var output = new MemoryStream();
        if (found)
        {
            output.Write(bytes.AsSpan(0, typePosition));
            output.WriteByte(Compound);
            WriteCount(output, count + 1);
            output.Write(bytes.AsSpan(typePosition + 5, insertPosition - typePosition - 5));
        }
        else
        {
            insertPosition = rootEnd;
            output.Write(bytes.AsSpan(0, insertPosition));
            output.WriteByte(List);
            WriteText(output, "servers");
            output.WriteByte(Compound);
            WriteCount(output, 1);
        }
        output.WriteByte(String);
        WriteText(output, "name");
        WriteText(output, server.Name);
        output.WriteByte(String);
        WriteText(output, "ip");
        WriteText(output, address);
        output.WriteByte(End);
        output.Write(bytes.AsSpan(insertPosition));
        if (output.Length > MaxBytes) throw InvalidList();
        return output.ToArray();
    }

    private static void WriteText(Stream output, string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        Span<byte> length = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(length, checked((ushort)data.Length));
        output.Write(length);
        output.Write(data);
    }

    private static void WriteCount(Stream output, int count)
    {
        Span<byte> data = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(data, count);
        output.Write(data);
    }

    private static InvalidDataException InvalidList() =>
        new("La lista de servidores de Minecraft es incompatible. Se conservó el archivo.");

    private ref struct NbtReader
    {
        private readonly ReadOnlySpan<byte> data;
        public int Position { get; private set; }

        public NbtReader(ReadOnlySpan<byte> data) => this.data = data;

        private ReadOnlySpan<byte> Take(int size)
        {
            if (size < 0 || size > data.Length - Position) throw InvalidList();
            var value = data.Slice(Position, size);
            Position += size;
            return value;
        }

        public byte ReadByte() => Take(1)[0];
        public ReadOnlySpan<byte> Text() => Take(BinaryPrimitives.ReadUInt16BigEndian(Take(2)));

        public int Count()
        {
            var value = BinaryPrimitives.ReadInt32BigEndian(Take(4));
            return value >= 0 && value <= data.Length - Position ? value : throw InvalidList();
        }

        public void Skip(byte type, int depth)
        {
            if (depth >= 64) throw InvalidList();
            switch (type)
            {
                case Byte: Take(1); break;
                case 2: Take(2); break;
                case 3 or 5: Take(4); break;
                case 4 or 6: Take(8); break;
                case 7: Take(Count()); break;
                case String: Text(); break;
                case List:
                    var item = ReadByte();
                    var count = Count();
                    if (item > 12 || (item == End && count != 0)) throw InvalidList();
                    for (var i = 0; i < count; i++) Skip(item, depth + 1);
                    break;
                case Compound:
                    while (ReadByte() is var child && child != End)
                    {
                        Text();
                        Skip(child, depth + 1);
                    }
                    break;
                case 11: Take(Count() * 4); break;
                case 12: Take(Count() * 8); break;
                default: throw InvalidList();
            }
        }
    }
}
