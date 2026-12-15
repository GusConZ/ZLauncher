using System.Text.Json;
using System.Text.Json.Serialization;
using GCraft.Core.Profiles;

namespace GCraft.Infrastructure.Profiles;

public sealed class JsonLocalProfileStore : ILocalProfileStore
{
    private const int SchemaVersion = 1;
    private const int MaxBytes = 1024;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private readonly string root;
    private readonly string directory;
    private readonly string path;

    public JsonLocalProfileStore(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        root = Path.GetFullPath(dataDirectory);
        directory = Path.Combine(root, "Config");
        path = Path.Combine(directory, "local-profile.json");
    }

    public async Task<LocalProfileName?> LoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            RejectLink(root);
            RejectLink(directory);
            RejectLink(path);
            await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: 4096, useAsync: true);
            var length = file.Length;
            if (length is <= 0 or > MaxBytes)
                throw new InvalidDataException("Tamaño de configuración de perfil inválido.");

            var bytes = new byte[(int)length];
            await file.ReadExactlyAsync(bytes, cancellationToken).ConfigureAwait(false);
            var entry = JsonSerializer.Deserialize<Entry>(bytes, JsonOptions);
            if (entry?.Version != SchemaVersion || !LocalProfileName.TryCreate(entry.Name, out var name))
                throw new InvalidDataException("Configuración de perfil incompatible.");

            return name;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (JsonException)
        {
            throw new InvalidDataException("Configuración de perfil inválida.");
        }
    }

    public async Task SaveAsync(LocalProfileName name, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);
        // Preservar archivos dañados o de una versión que este lector no reconoce.
        var previous = await LoadAsync(cancellationToken).ConfigureAwait(false);
        Directory.CreateDirectory(root);
        RejectLink(root);
        Directory.CreateDirectory(directory);
        RejectLink(directory);

        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Entry(SchemaVersion, name.Value), JsonOptions);
        var temporary = Path.Combine(directory, Path.GetRandomFileName());
        var created = false;
        try
        {
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, bufferSize: 4096, useAsync: true))
            {
                created = true;
                await file.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite: previous is not null);
            created = false;
        }
        finally
        {
            if (created)
                File.Delete(temporary);
        }
    }

    private static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("La configuración del perfil no admite enlaces.");
    }

    private sealed record Entry(int Version, string? Name);
}
