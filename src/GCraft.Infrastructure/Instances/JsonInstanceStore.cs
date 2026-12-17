using System.Text.Json;
using System.Text.Json.Serialization;
using GCraft.Core.Instances;
using GCraft.Core.Catalog;

namespace GCraft.Infrastructure.Instances;

public sealed class JsonInstanceStore : IInstanceStore
{
    private const int Schema = 1;
    private static readonly string[] GameFolders = ["saves", "screenshots", "resourcepacks", "config", "logs"];
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    private readonly string root;
    private readonly string instances;
    private readonly string selection;

    public JsonInstanceStore(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        root = Path.GetFullPath(dataDirectory);
        instances = Path.Combine(root, "Instances");
        selection = Path.Combine(instances, "active.json");
    }

    public Task<InstanceState> LoadAsync(CancellationToken token) => Task.Run(() =>
    {
        if (!Directory.Exists(root)) return new InstanceState([], null);
        RejectLink(root);
        if (!Directory.Exists(instances)) return new InstanceState([], null);
        RejectLink(instances);

        var items = new List<GameInstance>();
        var skipped = 0;
        foreach (var folder in Directory.EnumerateDirectories(instances))
        {
            token.ThrowIfCancellationRequested();
            if (!Guid.TryParseExact(Path.GetFileName(folder), "N", out var id) || id == Guid.Empty)
                continue;
            try
            {
                items.Add(ReadInstance(id));
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                // Una carpeta inválida no debe ocultar las demás ni modificarse.
                skipped++;
            }
        }

        var active = ReadSelection();
        items.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
        return new InstanceState(items, items.Any(i => i.Id == active) ? active : null, skipped);
    }, token);

    public Task CreateAsync(GameInstance instance, CancellationToken token) => Task.Run(() =>
    {
        Validate(instance);
        Directory.CreateDirectory(root);
        RejectLink(root);
        Directory.CreateDirectory(instances);
        RejectLink(instances);
        var target = InstancePath(instance.Id);
        if (Path.Exists(target)) throw new IOException("La instancia ya existe.");

        var staging = Path.Combine(instances, ".new-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        RejectLink(staging);
        try
        {
            var game = Directory.CreateDirectory(Path.Combine(staging, "game")).FullName;
            foreach (var child in GameFolders)
                Directory.CreateDirectory(Path.Combine(game, child));

            using (var file = new FileStream(Path.Combine(staging, "instance.json"),
                FileMode.CreateNew, FileAccess.Write, FileShare.None))
                Write(file, new Metadata(Schema, instance));
            token.ThrowIfCancellationRequested();
            Directory.Move(staging, target);
        }
        catch
        {
            // El destino y las instancias existentes nunca se eliminan.
            if (Directory.Exists(staging))
            {
                RejectLink(staging);
                Directory.Delete(staging, recursive: true);
            }
            throw;
        }
    }, token);

    public Task SaveActiveAsync(Guid id, CancellationToken token) => Task.Run(() =>
    {
        ReadInstance(id);
        var previous = ReadSelection();
        var temporary = Path.Combine(instances, Path.GetRandomFileName());
        var created = false;
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                Write(file, new Selection(Schema, id));
            }
            token.ThrowIfCancellationRequested();
            File.Move(temporary, selection, overwrite: previous.HasValue);
            created = false;
        }
        finally
        {
            if (created) File.Delete(temporary);
        }
    }, token);

    public Task BindServerAsync(Guid id, string serverId, CancellationToken token) => Task.Run(() =>
    {
        var instance = ReadInstance(id);
        if (instance.ServerId == serverId) return;
        if (instance.ServerId is not null) throw new InvalidOperationException("La instancia ya pertenece a otro modpack.");
        var updated = instance with { ServerId = serverId };
        Validate(updated);
        var directory = InstancePath(id);
        var temporary = Path.Combine(directory, Path.GetRandomFileName());
        var created = false;
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                Write(file, new Metadata(Schema, updated));
            }
            token.ThrowIfCancellationRequested();
            File.Move(temporary, Path.Combine(directory, "instance.json"), overwrite: true);
            created = false;
        }
        finally
        {
            if (created) File.Delete(temporary);
        }
    }, token);

    public string GetGameDirectory(Guid id)
    {
        var folder = InstancePath(id);
        RejectLink(root);
        RejectLink(instances);
        RejectLink(folder);
        var game = Path.Combine(folder, "game");
        RequireDirectory(game);
        foreach (var child in GameFolders)
            RequireDirectory(Path.Combine(game, child));
        return game;
    }

    private string InstancePath(Guid id)
    {
        if (id == Guid.Empty) throw new InvalidDataException("Identificador de instancia inválido.");
        return Path.Combine(instances, id.ToString("N"));
    }

    private GameInstance ReadInstance(Guid id)
    {
        GetGameDirectory(id);
        var metadata = Read<Metadata>(Path.Combine(InstancePath(id), "instance.json"));
        if (metadata.Schema != Schema || metadata.Instance.Id != id)
            throw new InvalidDataException("Metadatos de instancia incompatibles.");

        Validate(metadata.Instance);
        return metadata.Instance;
    }

    private Guid? ReadSelection()
    {
        if (!Path.Exists(selection)) return null;
        var selected = Read<Selection>(selection);
        if (selected.Schema != Schema || selected.Id == Guid.Empty)
            throw new InvalidDataException("Selección de instancia incompatible.");
        return selected.Id;
    }

    private static void Validate(GameInstance instance)
    {
        if (instance.Id == Guid.Empty || !GameInstance.IsValidName(instance.Name) ||
            (instance.ServerId is { } serverId && !CatalogServer.IsValidId(serverId)) ||
            instance.MinecraftVersion is not { Length: >= 1 and <= 32 } ||
            !Version.TryParse(instance.MinecraftVersion, out _) ||
            !instance.MinecraftVersion.All(c => char.IsAsciiDigit(c) || c == '.'))
            throw new InvalidDataException("Instancia inválida.");
    }

    private static void RequireDirectory(string path)
    {
        RejectLink(path);
        if (!Directory.Exists(path)) throw new InvalidDataException("Directorio de instancia inválido.");
    }

    private static void RejectLink(string path)
    {
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("No se admiten enlaces en las rutas de instancias.");
    }

    private static T Read<T>(string path) where T : class
    {
        RejectLink(path);
        using var file = File.OpenRead(path);
        if (file.Length is 0 or > 4096) throw new InvalidDataException("Tamaño de metadatos inválido.");
        var buffer = new byte[(int)file.Length];
        file.ReadExactly(buffer);
        try
        {
            return JsonSerializer.Deserialize<T>(buffer, Json)
                ?? throw new InvalidDataException("Metadatos vacíos.");
        }
        catch (JsonException)
        {
            throw new InvalidDataException("Metadatos de instancia inválidos.");
        }
    }

    private static void Write<T>(FileStream file, T value)
    {
        JsonSerializer.Serialize(file, value, Json);
        file.Flush(flushToDisk: true);
    }

    private sealed record Metadata(int Schema, GameInstance Instance);
    private sealed record Selection(int Schema, Guid Id);
}
