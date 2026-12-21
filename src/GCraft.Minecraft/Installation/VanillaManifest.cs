using System.Security.Cryptography;
using System.Text.Json;
using GCraft.Core.Catalog;

namespace GCraft.Minecraft.Installation;

// La firma cubre la lista final de rutas, URL, tamaños y SHA-256, no solo los índices.
internal static class VanillaManifest
{
    internal const string VersionSha256 = "20a937ff4c1afa92917b78c88d97f9f4fd8ae1d5b73447b637bdf984a78e0c6b";
    internal const string VersionUrl =
        "https://piston-meta.mojang.com/v1/packages/d880a18e33c5cd5b89d659ea9534e2e401e65d42/1.21.1.json";
    internal const string AssetsUrl =
        "https://piston-meta.mojang.com/v1/packages/4c64c9bc0454218ac411331f23fd93288cff396d/17.json";
    internal const string JavaUrl =
        "https://piston-meta.mojang.com/v1/packages/24da0f69072f1c2a97918923d89e78ff75e0d6d6/manifest.json";

    internal sealed record Release(string Id, string DescriptorUrl, string DescriptorSha256,
        string AssetsUrl, string AssetsSha256, string? ExtraHashes, string PublicKey, string Signature);

    internal static Release For(string id) => id switch
    {
        MinecraftCompatibility.DefaultVersion => new(id, VersionUrl, VersionSha256, AssetsUrl,
            "03f3493eaab7950f039b44205784091e79a616f8f31c1ea14d2ed526b5984f04", null,
            "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEF1m1ee5EuH/0wjRGx4oBBjoipvl6AMf7PxWDMMRB0Yq+QZsFs70LgsEXSa34p+yUkXrFftnlIR0wgeKKNUPN8A==",
            "xUszirmoLExdAXVS41f/P2FjzO+z5wgMOmYaHiVtv32nf91m5H/pa/DYvLnwgywZ09Edo1Cvl4IRYH/RwICVkQ=="),
        "1.21" => new(id,
            "https://piston-meta.mojang.com/v1/packages/86927e7a30d7b83e1260d826090e7284a3fe509b/1.21.json",
            "e44ec9794eaa61c81a43c7e973c480405e3c7618c1d933ada4730758cf8ce6db",
            "https://piston-meta.mojang.com/v1/packages/c1feca4b523888876f22164a64feb377e463085f/17.json",
            "97c8acd502a9cb882d0b4488e243c5ce5d5d8a13a467548bb1ae8ee0381e9abd", "Vanilla121.sha256",
            "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEGQvCJhmfBCODas95CeRjzNd/i3FmrnDapgWyE/6naVYLQVGTJbNQAKmedJ1Czc/3GeqKPkdRph0+UvlpILdNOg==",
            "06cmSB6sna94JIRpB/UirULJJKWvnBDYJ9vWgDEguJB83O6B9rdfHeqQERIbw6MtYJY5id7fknjojzTpPejJmA=="),
        _ => throw new InvalidDataException("No hay un inventario verificado para esa versión de Minecraft.")
    };

    internal static byte[] Build(byte[] version, byte[] assets, byte[] java, TextReader hashes) =>
        Build(For(MinecraftCompatibility.DefaultVersion), version, assets, java, hashes);

    internal static byte[] Build(Release release, byte[] version, byte[] assets, byte[] java, TextReader hashes,
        TextReader? extraHashes = null)
    {
        using var versionDoc = Parse(version, release.DescriptorSha256);
        using var assetDoc = Parse(assets, release.AssetsSha256);
        using var javaDoc = Parse(java, "35e132734be6c965cb43019e678bf634da142fdede8a1a6e06661c5171bcb7ea");
        var descriptor = versionDoc.RootElement;
        var javaVersion = descriptor.GetProperty("javaVersion");
        if (descriptor.GetProperty("id").GetString() != release.Id ||
            descriptor.GetProperty("type").GetString() != "release" ||
            javaVersion.GetProperty("component").GetString() != "java-runtime-delta" ||
            javaVersion.GetProperty("majorVersion").GetInt32() != MinecraftCompatibility.JavaMajor ||
            descriptor.GetProperty("assetIndex").GetProperty("url").GetString() != release.AssetsUrl)
            throw new InvalidDataException("La versión oficial no coincide con la selección.");

        var digests = new Dictionary<string, string>(StringComparer.Ordinal);
        ReadHashes(hashes);
        if (extraHashes is not null) ReadHashes(extraHashes);
        void ReadHashes(TextReader reader)
        {
            while (reader.ReadLine() is { } line)
                if (line.Length != 105 || line[40] != ' ' || !digests.TryAdd(line[..40], line[41..]))
                    throw new InvalidDataException("Inventario de integridad inválido.");
        }

        var files = new SortedDictionary<string, Entry>(StringComparer.Ordinal);
        void Add(string path, string url, long size, string hash)
        {
            if (!digests.TryGetValue(hash, out var sha256))
                throw new InvalidDataException("Falta un hash de integridad de la versión.");
            files.Add(path, new Entry(path, url, size, sha256));
        }

        void Artifact(string path, JsonElement artifact) => Add(path, artifact.GetProperty("url").GetString()!,
            artifact.GetProperty("size").GetInt64(), artifact.GetProperty("sha1").GetString()!);

        var prefix = $"versions/{release.Id}/{release.Id}";
        files.Add(prefix + ".json", new Entry(prefix + ".json", release.DescriptorUrl, version.Length,
            Convert.ToHexStringLower(SHA256.HashData(version))));
        Artifact(prefix + ".jar", descriptor.GetProperty("downloads").GetProperty("client"));
        Artifact("assets/log_configs/client-1.12.xml",
            descriptor.GetProperty("logging").GetProperty("client").GetProperty("file"));
        files.Add("assets/indexes/17.json", new Entry("assets/indexes/17.json", release.AssetsUrl, assets.Length,
            Convert.ToHexStringLower(SHA256.HashData(assets))));

        // En este descriptor fijado las únicas reglas son permisos por sistema operativo.
        foreach (var library in descriptor.GetProperty("libraries").EnumerateArray())
        {
            if (library.TryGetProperty("rules", out var rules) &&
                !rules.EnumerateArray().Any(rule => rule.GetProperty("action").GetString() == "allow" &&
                    rule.GetProperty("os").GetProperty("name").GetString() == "windows"))
                continue;

            var artifact = library.GetProperty("downloads").GetProperty("artifact");
            Artifact("libraries/" + artifact.GetProperty("path").GetString(), artifact);
        }

        foreach (var entry in javaDoc.RootElement.GetProperty("files").EnumerateObject())
        {
            if (entry.Value.GetProperty("type").GetString() == "directory") continue;
            Artifact("runtime/windows-x64/java-runtime-delta/" + entry.Name,
                entry.Value.GetProperty("downloads").GetProperty("raw"));
        }

        foreach (var asset in assetDoc.RootElement.GetProperty("objects").EnumerateObject())
        {
            var hash = asset.Value.GetProperty("hash").GetString()!;
            var suffix = hash[..2] + "/" + hash;
            var path = "assets/objects/" + suffix;
            if (!files.ContainsKey(path))
                Add(path, "https://resources.download.minecraft.net/" + suffix,
                    asset.Value.GetProperty("size").GetInt64(), hash);
        }

        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema = 1, version = release.Id, javaMajor = MinecraftCompatibility.JavaMajor,
            javaComponent = "java-runtime-delta", files = files.Values
        });
    }

    private static JsonDocument Parse(byte[] data, string expected)
    {
        if (Convert.ToHexStringLower(SHA256.HashData(data)) != expected)
            throw new InvalidDataException("El índice oficial no coincide con la versión aprobada.");
        return JsonDocument.Parse(data, new JsonDocumentOptions { AllowDuplicateProperties = false });
    }

    private sealed record Entry(string path, string url, long size, string sha256);
}
