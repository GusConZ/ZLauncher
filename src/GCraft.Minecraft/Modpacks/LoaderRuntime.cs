using System.Text.Json;
using System.Text.Json.Nodes;

namespace GCraft.Minecraft.Modpacks;

internal sealed record LoaderLibrary(string Name, string Path, long Size, string Sha256, string Url, bool Runtime);

internal sealed record LoaderRuntime(string Root, string GameDirectory, string Loader, LoaderLibrary[] Libraries)
{
    internal SignedLoaderProfile? Profile { get; init; }
    // Solo se combinan el descriptor base verificado y los datos fijados en este ensamblado.
    // El catálogo no proporciona clases principales, argumentos de proceso ni rutas de bibliotecas.
    internal JsonDocument Merge(byte[] vanilla)
    {
        var profile = JsonNode.Parse(vanilla)!.AsObject();
        var args = profile["arguments"]!;
        var jvm = args["jvm"]!.AsArray();
        if (Profile is { } signed)
        {
            profile["mainClass"] = signed.MainClass;
            var index = 0;
            foreach (var argument in signed.JvmArguments)
                jvm.Insert(index++, argument
                    .Replace("${library_directory}", Path.Combine(Root, "libraries"), StringComparison.Ordinal)
                    .Replace("${classpath_separator}", Path.PathSeparator.ToString(), StringComparison.Ordinal)
                    .Replace("${version_name}", profile["id"]!.GetValue<string>(), StringComparison.Ordinal));
            foreach (var argument in signed.GameArguments) args["game"]!.AsArray().Add(argument);
        }
        else if (Loader == "fabric")
        {
            profile["mainClass"] = "net.fabricmc.loader.impl.launch.knot.KnotClient";
            jvm.Insert(0, "-XX:+UnlockDiagnosticVMOptions");
            jvm.Insert(1, "-XX:-UseBASE64Intrinsics");
            jvm.Insert(2, "-DFabricMcEmu= net.minecraft.client.main.Main ");
        }
        else if (Loader == "forge")
        {
            profile["mainClass"] = "net.minecraftforge.bootstrap.ForgeBootstrap";
            jvm.Insert(0, "-Djava.net.preferIPv6Addresses=system");
            args["game"]!.AsArray().Add("--launchTarget");
            args["game"]!.AsArray().Add("forge_client");
        }
        else if (Loader == "neoforge")
        {
            using var stream = typeof(LoaderRuntime).Assembly
                .GetManifestResourceStream("GCraft.Minecraft.Modpacks.NeoForgeProfile.json")
                ?? throw new InvalidDataException("Faltan los argumentos verificados de NeoForge.");
            using var neo = JsonDocument.Parse(stream);
            var launch = neo.RootElement;
            profile["mainClass"] = launch.GetProperty("mainClass").GetString();
            var arguments = launch.GetProperty("arguments");
            var index = 0;
            foreach (var argument in arguments.GetProperty("jvm").EnumerateArray())
                jvm.Insert(index++, argument.GetString()!
                    .Replace("${library_directory}", Path.Combine(Root, "libraries"), StringComparison.Ordinal)
                    .Replace("${classpath_separator}", Path.PathSeparator.ToString(), StringComparison.Ordinal)
                    .Replace("${version_name}", profile["id"]!.GetValue<string>(), StringComparison.Ordinal));
            foreach (var argument in arguments.GetProperty("game").EnumerateArray())
                args["game"]!.AsArray().Add(argument.GetString());
        }
        else throw new InvalidDataException("Cargador no admitido.");

        var libraries = new JsonArray();
        var overrideNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var lib in Libraries.Where(l => l.Runtime))
        {
            overrideNames.Add(Coordinate(lib.Name));
            libraries.Add(new JsonObject
            {
                ["name"] = lib.Name,
                ["downloads"] = new JsonObject
                {
                    ["artifact"] = new JsonObject { ["path"] = lib.Path, ["size"] = lib.Size, ["url"] = lib.Url }
                }
            });
        }
        foreach (var item in profile["libraries"]!.AsArray())
            if (!overrideNames.Contains(Coordinate(item!["name"]!.GetValue<string>())))
                libraries.Add(item.DeepClone());
        profile["libraries"] = libraries;
        return JsonDocument.Parse(profile.ToJsonString());
    }

    private static string Coordinate(string name)
    {
        var parts = name.Split(':');
        return parts[0] + ":" + parts[1] + (parts.Length > 3 ? ":" + parts[3] : "");
    }
}
