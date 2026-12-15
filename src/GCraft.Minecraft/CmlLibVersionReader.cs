using System.Globalization;
using System.Text.Json;
using CmlLib.Core.Version;
using GCraft.Core.Minecraft;

namespace GCraft.Minecraft;

public sealed class CmlLibVersionReader : IMinecraftVersionReader
{
    private const int MaxDescriptorBytes = 2 * 1024 * 1024;

    public async Task<MinecraftVersionInfo> ReadAsync(
        Stream descriptor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        cancellationToken.ThrowIfCancellationRequested();

        using var content = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int count;
        while ((count = await descriptor.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (content.Length + count > MaxDescriptorBytes)
                throw new InvalidDataException("El descriptor de versión supera los 2 MiB.");

            content.Write(buffer, 0, count);
        }

        // La lectura puede completarse en el hilo de WPF si el flujo ya está en memoria.
        var json = content.GetBuffer().AsMemory(0, (int)content.Length);
        var result = await Task.Run(() => Parse(json), cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    private static MinecraftVersionInfo Parse(ReadOnlyMemory<byte> content)
    {
        try
        {
            using var document = JsonDocument.Parse(content, new JsonDocumentOptions
            {
                AllowDuplicateProperties = false
            });
            using var version = new JsonVersion(document, new JsonVersionParserOptions { SkipError = false });

            var id = version.Id;
            if (string.IsNullOrWhiteSpace(id) || id != id.Trim() || id is "." or ".." ||
                id.AsSpan().ContainsAny("/\\:*?\"<>|") || id.Any(char.IsControl))
                throw new InvalidDataException("Identificador de versión inválido.");

            if (string.IsNullOrWhiteSpace(version.Type) || version.Type.Any(char.IsControl))
                throw new InvalidDataException("Tipo de versión inválido.");

            int? javaMajor = null;
            if (version.JavaVersion is { } java)
            {
                if (!int.TryParse(java.MajorVersion, NumberStyles.None, CultureInfo.InvariantCulture,
                        out var major) || major <= 0)
                    throw new InvalidDataException("Versión principal de Java inválida.");

                javaMajor = major;
            }

            return new MinecraftVersionInfo(id, version.Type, javaMajor);
        }
        catch (Exception error) when (error is JsonException or VersionParseException
            or ArgumentException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException("No se pudo interpretar el descriptor de versión de Minecraft.");
        }
    }
}
