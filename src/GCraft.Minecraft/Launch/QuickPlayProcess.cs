using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.ProcessBuilder;
using CmlLib.Core.Rules;
using CmlLib.Core.Version;
using GCraft.Core.Catalog;
using GCraft.Core.Instances;
using GCraft.Minecraft.Installation;
using GCraft.Minecraft.Modpacks;

namespace GCraft.Minecraft.Launch;

internal static class QuickPlayProcess
{
    internal static Process Build(InstanceLocation location, CatalogServer server, MSession session,
        LoaderRuntime? runtime = null, bool joinServer = true)
    {
        var installation = location.Installation;
        var shared = new MinecraftPath(installation.Root);
        var loader = server.Pack?.Loader;
        if (runtime?.Loader != (loader == "vanilla" ? null : loader))
            throw new InvalidDataException("El cargador no coincide con el servidor.");
        var paths = new MinecraftPath(runtime?.GameDirectory ?? location.GameDirectory, installation.Root)
        {
            Library = runtime is null ? shared.Library : Path.Combine(runtime.Root, "libraries"),
            Versions = shared.Versions,
            Resource = shared.Resource,
            Runtime = shared.Runtime
        };

        var digest = installation.DescriptorSha256 ?? VanillaManifest.For(installation.Version.Id).DescriptorSha256;
        var descriptor = shared.GetVersionJsonPath(installation.Version.Id);
        if (new FileInfo(descriptor).Length is 0 or > 1024 * 1024)
            throw new InvalidDataException("Tamaño de descriptor incompatible.");
        var data = File.ReadAllBytes(descriptor);
        if (Convert.ToHexStringLower(SHA256.HashData(data)) != digest)
            throw new InvalidDataException("El descriptor ya no es el verificado.");

        using var document = runtime?.Merge(data) ?? JsonDocument.Parse(data);
        using var version = new JsonVersion(document, new JsonVersionParserOptions { SkipError = false });
        return BuildProcess(paths, installation.JavaExecutable, version, server, session, joinServer);
    }

    internal static Process BuildProcess(MinecraftPath paths, string java, JsonVersion version,
        CatalogServer server, MSession session, bool joinServer = true)
    {
        if (!(server.Pack?.Supports(version.Id) ?? MinecraftCompatibility.SupportsVersion(version.Id)) ||
            version.Type != "release" ||
            version.JavaVersion?.MajorVersion != MinecraftCompatibility.RequiredJava(version.Id).ToString(System.Globalization.CultureInfo.InvariantCulture) ||
            server.MinecraftVersion != version.Id ||
            (joinServer && !version.GetGameArguments(false).Any(a => a.Values.SequenceEqual(
                ["--quickPlayMultiplayer", "${quickPlayMultiplayer}"]))))
            throw new InvalidDataException("La versión no admite el inicio solicitado.");

        var natives = Path.Combine(paths.BasePath, "natives");
        if (Path.Exists(natives) && (!Directory.Exists(natives) ||
            File.GetAttributes(natives).HasFlag(FileAttributes.ReparsePoint)))
            throw new InvalidDataException("Directorio de bibliotecas nativas inválido.");

        // Se conserva explícitamente el puerto 25565. Nunca se interpretan opciones del catálogo.
        var destination = FormattableString.Invariant($"{server.Host}:{server.Port}");
        var options = new MLaunchOption
        {
            Path = paths,
            StartVersion = version,
            JavaPath = java,
            NativesDirectory = natives,
            Session = session,
            ExtraGameArguments = joinServer ? [new MArgument(["--quickPlayMultiplayer", destination])] : []
        };
        var builder = new MinecraftProcessBuilder(new RulesEvaluator(),
            new RulesEvaluatorContext(LauncherOSRule.Current), options);
        var process = builder.CreateProcess();
        process.StartInfo.UseShellExecute = false;
        return process;
    }
}
