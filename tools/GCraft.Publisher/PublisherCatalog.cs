using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Windows.Media.Imaging;
using GCraft.Core.Catalog;
using GCraft.Infrastructure.Catalog;

namespace GCraft.Publisher;

internal sealed record Snapshot(string Directory, string Head, IReadOnlyList<CatalogServer> Servers,
    IReadOnlyDictionary<string, CatalogIcon> Icons, JsonObject Document);

internal sealed record Publication(string Tag, string Server, string Staging, string Catalog,
    IReadOnlyList<string> Paths, IReadOnlyList<string> Assets, IReadOnlyList<string> Review)
{
    public bool HasChanges => Paths.Count != 0;
    public string? RemovedServerName { get; init; }
}

internal sealed class PublisherCatalog(string publicKey = RemoteServerCatalog.PublisherKey)
{
    private const int CatalogLimit = 256 * 1024;
    private const string IconOrigin = "https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/";
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };
    private readonly SignedCatalog verifier = new(publicKey);

    internal Snapshot Read(string directory, string head)
    {
        var catalog = ReadPair(directory, "catalog.json", CatalogLimit);
        var servers = verifier.Verify(catalog.Data, catalog.Signature).Servers;
        var path = Path.Combine(directory, "server-icons.json");
        var icons = new Dictionary<string, CatalogIcon>();
        if (File.Exists(path) || File.Exists(path + ".sig"))
        {
            var pair = ReadPair(directory, "server-icons.json", CatalogLimit);
            icons = new(verifier.VerifyIcons(pair.Data, pair.Signature), StringComparer.Ordinal);
        }
        return new(directory, head, servers, icons, JsonNode.Parse(catalog.Data)!.AsObject());
    }

    internal static CatalogServer NewServer(string id, string name, string address, string minecraft, string loader,
        string loaderVersion, string installation, string loaderProfile, bool allowLocal)
    {
        var pieces = address.Trim().Split(':');
        if (pieces.Length is < 1 or > 2)
            throw new InvalidDataException("Indica un dominio o una IPv4, con puerto opcional.");
        var port = 25565;
        if (pieces.Length == 2 && !int.TryParse(pieces[1], NumberStyles.None, CultureInfo.InvariantCulture, out port))
            throw new InvalidDataException("El puerto debe ser un número.");
        RuntimeProfiles? profiles = null;
        if (installation.Length != 0 || loaderProfile.Length != 0)
            profiles = new(installation, loaderProfile.Length == 0 ? null : loaderProfile);
        var server = new CatalogServer(id.Trim(), name.Trim(), pieces[0], port, minecraft.Trim())
        {
            AllowLocalProfiles = allowLocal,
            Pack = new(loader, loaderVersion.Length == 0 ? null : loaderVersion, []) { RuntimeProfiles = profiles }
        };
        _ = new ServerCatalog([server]);
        return server;
    }

    internal Publication PrepareRemoval(Snapshot snapshot, string serverId, string keyFile, string stage,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var index = snapshot.Servers.ToList().FindIndex(server => server.Id == serverId && !server.IsExample());
        if (index < 0) throw new InvalidDataException("El servidor seleccionado ya no está en el catálogo.");

        var removed = snapshot.Servers[index];
        var remaining = snapshot.Servers.Where(server => server.Id != serverId).ToArray();
        var document = snapshot.Document.DeepClone().AsObject();
        document["servers"]!.AsArray().RemoveAt(index);
        document["schema"] = remaining.Any(server => server.Pack is not null) ? 2 : 1;

        using var key = OpenSigningKey(keyFile);
        Directory.CreateDirectory(stage);
        var paths = new List<string>();
        WritePair(stage, "catalog.json", document, key, paths);
        if (snapshot.Icons.ContainsKey(serverId))
        {
            var icons = new Dictionary<string, CatalogIcon>(snapshot.Icons, StringComparer.Ordinal);
            icons.Remove(serverId);
            WritePair(stage, "server-icons.json", new IconDocument(1, icons), key, paths);
        }
        _ = Read(stage, snapshot.Head);
        token.ThrowIfCancellationRequested();

        var review = new List<string> { $"Quitar servidor del catálogo: {removed.Name} ({serverId})." };
        if (remaining.All(server => server.IsExample()))
            review.Add("Es la última tarjeta visible. El panel de ZL quedará sin servidores.");
        review.Add("Se conservarán las instancias, los mundos y los archivos de GitHub Releases.");
        return new($"{serverId}-{Guid.NewGuid():N}", serverId, stage, snapshot.Directory, paths, [], review)
            { RemovedServerName = removed.Name };
    }

    internal async Task<Publication> PrepareAsync(Snapshot snapshot, CatalogServer server, bool create,
        string instance, string keyFile, string stage, IProgress<string> progress, CancellationToken token)
    {
        if (server.Pack is not { } pack || server.IsExample() ||
            snapshot.Servers.Any(entry => entry.Id == server.Id) == create)
            throw new InvalidDataException("El destino seleccionado no está disponible o el ID ya existe.");
        if (keyFile.Length != 0 && Path.GetFullPath(keyFile).StartsWith(
            Path.GetFullPath(instance).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Selecciona una clave de firma guardada fuera de la instancia.");
        ValidateRuntime(snapshot.Directory, server);
        var output = Directory.CreateDirectory(stage);
        var assetsDirectory = Directory.CreateDirectory(Path.Combine(stage, "assets")).FullName;
        var tag = $"{server.Id}-{Guid.NewGuid():N}";
        var changes = new List<string>();
        var review = new List<string>();
        var uploads = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var (files, icon) = new InstanceFiles(instance).Scan(token);
        progress.Report($"Preparando {files.Count} archivos...");
        var bundles = await InstanceFiles.BuildBundlesAsync(files, output.FullName, token);
        var selected = files.Where(file => file.Category != "bundles").Concat(bundles).ToArray();
        if (selected.Length > 512) throw new InvalidDataException("ZL admite hasta 512 descargas por modpack.");
        long total = 0;

        var mods = await PlanAsync("mods", pack.Mods);
        var resourcePacks = await PlanAsync("resourcepacks", pack.ResourcePacks);
        var shaderPacks = await PlanAsync("shaderpacks", pack.ShaderPacks);
        var plannedBundles = await PlanAsync("bundles", pack.Bundles);
        var updated = pack with
        {
            Mods = mods, ResourcePacks = resourcePacks, ShaderPacks = shaderPacks, Bundles = plannedBundles,
            Configs = [], Options = null, UseReleaseAssets = true
        };
        if (pack.Configs.Count > 0 || pack.Options is not null)
            review.Add("Las configuraciones y opciones individuales anteriores pasan al inventario de ZIP.");
        if (uploads.Count > 0)
        {
            review.Add($"Contenido seleccionado de la instancia ({files.Count} archivos):");
            review.AddRange(files.OrderBy(file => file.Relative, StringComparer.Ordinal).Select(file => "  " + file.Relative));
        }
        var changed = create || !pack.UseReleaseAssets || pack.Options is not null || pack.Configs.Count > 0 ||
            !mods.SequenceEqual(pack.Mods) || !resourcePacks.SequenceEqual(pack.ResourcePacks) ||
            !shaderPacks.SequenceEqual(pack.ShaderPacks) || !plannedBundles.SequenceEqual(pack.Bundles);
        if (changed)
        {
            var replacement = server with { Pack = updated };
            var entries = create ? snapshot.Servers.Append(replacement).ToArray() :
                snapshot.Servers.Select(entry => entry.Id == server.Id ? replacement : entry).ToArray();
            _ = new ServerCatalog(entries);
            using var key = OpenSigningKey(keyFile);
            var document = snapshot.Document.DeepClone().AsObject();
            var servers = document["servers"]!.AsArray();
            var replacementNode = JsonSerializer.SerializeToNode(replacement, Json)!.AsObject();
            if (updated.Version is null) replacementNode["pack"]!["version"] = null;
            if (create) servers.Add(replacementNode);
            else
            {
                var index = snapshot.Servers.ToList().FindIndex(entry => entry.Id == server.Id);
                servers[index] = replacementNode;
            }
            document["schema"] = 2;
            WritePair(stage, "catalog.json", document, key, changes);
            var pair = ReadPair(stage, "catalog.json", CatalogLimit);
            verifier.Verify(pair.Data, pair.Signature);
        }
        if (icon is not null)
        {
            var bytes = InstanceFiles.ReadBounded(icon, CatalogIcon.MaxBytes);
            ValidateIcon(bytes);
            var relative = $"servers/{server.Id}/icon.png";
            var url = IconOrigin + relative;
            var descriptor = new CatalogIcon(url, bytes.Length, Hash(bytes));
            var actual = Path.Combine(snapshot.Directory, relative);
            var upToDate = snapshot.Icons.TryGetValue(server.Id, out var current) && current == descriptor &&
                File.Exists(actual) && Hash(InstanceFiles.ReadBounded(actual, CatalogIcon.MaxBytes)) == descriptor.Sha256;
            if (!upToDate)
            {
                var icons = new Dictionary<string, CatalogIcon>(snapshot.Icons, StringComparer.Ordinal)
                {
                    [server.Id] = descriptor
                };
                using var key = OpenSigningKey(keyFile);
                WritePair(stage, "server-icons.json", new IconDocument(1, icons), key, changes);
                var pair = ReadPair(stage, "server-icons.json", CatalogLimit);
                verifier.VerifyIcons(pair.Data, pair.Signature);
                var destination = Path.Combine(stage, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.WriteAllBytes(destination, bytes);
                changes.Add(relative);
                review.Insert(0, $"Icono: {relative}");
            }
        }
        token.ThrowIfCancellationRequested();
        if (create) review.Insert(0, $"Nuevo servidor: {server.Name} · {server.Host}:{server.Port}");
        return new(tag, server.Id, stage, snapshot.Directory, changes, uploads.Values.ToArray(), review);

        async Task<ClientMod[]> PlanAsync(string category, IReadOnlyList<ClientMod> previous)
        {
            var old = previous.ToDictionary(record => record.File, StringComparer.Ordinal);
            var next = new List<ClientMod>();
            foreach (var file in selected.Where(file => file.Category == category)
                         .OrderBy(file => file.Relative, StringComparer.Ordinal))
            {
                token.ThrowIfCancellationRequested();
                if (file.Size is <= 0 or > InstanceFiles.MaxFile || (total += file.Size) > InstanceFiles.MaxTotal)
                    throw new InvalidDataException($"Tamaño de descarga inválido: {file.Relative}");
                var name = Path.GetFileName(file.Relative);
                var hash = await HashFileAsync(file.Path, file.Size, token);
                var assetName = $"{category}-{hash}{Path.GetExtension(name)}";
                if (pack.UseReleaseAssets && old.Remove(name, out var prior) && prior.Size == file.Size &&
                    prior.Sha256.Equals(hash, StringComparison.OrdinalIgnoreCase))
                {
                    next.Add(prior);
                    continue;
                }
                old.Remove(name);
                if (!uploads.ContainsKey(assetName))
                {
                    var destination = Path.Combine(assetsDirectory, assetName);
                    await using var source = InstanceFiles.OpenRead(file.Path);
                    await using (var target = File.Create(destination))
                        await source.CopyToAsync(target, token);
                    if (await HashFileAsync(destination, file.Size, token) != hash)
                        throw new IOException($"El archivo cambió mientras se preparaba: {file.Relative}");
                    uploads.Add(assetName, destination);
                }
                review.Add($"Subir: {file.Relative}");
                next.Add(new(name, CatalogReleaseAssets.BaseUrl + tag + "/" + assetName, file.Size, hash));
            }
            review.AddRange(old.Keys.Order(StringComparer.Ordinal).Select(name => $"Retirar de {category}: {name}"));
            return next.ToArray();
        }
    }

    private void ValidateRuntime(string directory, CatalogServer server)
    {
        if (server.Pack?.RuntimeProfiles is not { } profiles) return;
        using var installation = ReadProfile(profiles.Installation, 16 * 1024 * 1024);
        var runtime = installation.RootElement;
        if (runtime.GetProperty("version").GetString() != server.MinecraftVersion ||
            runtime.GetProperty("javaMajor").GetInt32() != MinecraftCompatibility.RequiredJava(server.MinecraftVersion))
            throw new InvalidDataException("El perfil de instalación no coincide con Minecraft y Java.");
        if (profiles.Loader is { } url)
        {
            using var loader = ReadProfile(url, 512 * 1024);
            var data = loader.RootElement;
            if (data.GetProperty("minecraft").GetString() != server.MinecraftVersion ||
                data.GetProperty("loader").GetString() != server.Pack.Loader ||
                data.GetProperty("version").GetString() != server.Pack.Version)
                throw new InvalidDataException("El perfil firmado no coincide con el cargador seleccionado.");
        }

        JsonDocument ReadProfile(string url, int limit)
        {
            if (!RuntimeProfiles.IsProfileUrl(url)) throw new InvalidDataException("URL de perfil no permitida.");
            var name = url[(url.LastIndexOf('/') + 1)..];
            var pair = ReadPair(directory, "profiles/" + name, limit);
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            if (Hash(pair.Data) != Path.GetFileNameWithoutExtension(name) ||
                !key.VerifyData(pair.Data, pair.Signature, HashAlgorithmName.SHA256,
                    DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
                throw new InvalidDataException("El perfil aún no está publicado con una firma válida.");
            var document = JsonDocument.Parse(pair.Data);
            if (document.RootElement.TryGetProperty("schema", out var schema) && schema.TryGetInt32(out var value) && value == 1)
                return document;
            document.Dispose();
            throw new InvalidDataException("Esquema de perfil incompatible.");
        }
    }

    private ECDsa OpenSigningKey(string keyFile)
    {
        if (string.IsNullOrWhiteSpace(keyFile) || !File.Exists(keyFile))
            throw new InvalidDataException("Selecciona el archivo publisher.dpapi del editor del catálogo.");
        var encrypted = InstanceFiles.ReadBounded(keyFile, 8192);
        var bytes = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
        try
        {
            var key = ECDsa.Create();
            try
            {
                key.ImportPkcs8PrivateKey(bytes, out var used);
                if (used != bytes.Length || Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()) != publicKey)
                    throw new InvalidDataException("La clave local no es la que usa ZL.");
                return key;
            }
            catch { key.Dispose(); throw; }
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    private static void WritePair<T>(string directory, string relative, T document, ECDsa key, List<string> changes)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(document, Json);
        if (bytes.Length > CatalogLimit) throw new InvalidDataException("El catálogo supera los 256 KiB.");
        var path = Path.Combine(directory, relative);
        File.WriteAllBytes(path, bytes);
        File.WriteAllBytes(path + ".sig", key.SignData(bytes, HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
        changes.Add(relative);
        changes.Add(relative + ".sig");
    }

    private static (byte[] Data, byte[] Signature) ReadPair(string directory, string name, int limit)
    {
        var path = Path.Combine(directory, name);
        return (InstanceFiles.ReadBounded(path, limit), InstanceFiles.ReadBounded(path + ".sig", 64));
    }

    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static async Task<string> HashFileAsync(string path, long size, CancellationToken token)
    {
        await using var stream = InstanceFiles.OpenRead(path);
        if (stream.Length != size) throw new IOException($"El archivo cambió: {Path.GetFileName(path)}");
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, token));
    }

    private static void ValidateIcon(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10 }))
            throw new InvalidDataException("icon.png debe contener una imagen PNG.");
        using var stream = new MemoryStream(bytes, writable: false);
        var decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        if (decoder.Frames.Count != 1 || decoder.Frames[0] is not { PixelWidth: > 0 and <= 512, PixelHeight: > 0 and <= 512 })
            throw new InvalidDataException("icon.png debe ser un PNG de hasta 512 × 512 píxeles y 256 KiB.");
    }

    private sealed record IconDocument(int Schema, IReadOnlyDictionary<string, CatalogIcon> Icons);
}
