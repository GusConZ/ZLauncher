using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;
using GCraft.Minecraft.Installation;

namespace GCraft.Minecraft.Modpacks;

internal sealed record LoaderExecutable(string Url, long Size, string Sha256);

internal sealed record SignedLoaderProfile(int Schema, string Minecraft, string Loader, string Version,
    string MainClass, string[] JvmArguments, string[] GameArguments, LoaderLibrary[] Libraries,
    LoaderExecutable? Installer)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    internal static async Task<SignedLoaderProfile> ReadAsync(SignedRuntimeFiles reader, string url,
        string minecraft, ClientPack pack, IInstallationSource source, CancellationToken token)
    {
        var (data, _) = await reader.ReadAsync(url, 512 * 1024, token).ConfigureAwait(false);
        try
        {
            var profile = JsonSerializer.Deserialize<SignedLoaderProfile>(data, Json)
                ?? throw new InvalidDataException("Perfil de cargador vacío.");
            profile.Validate(minecraft, pack, source);
            return profile;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Perfil de cargador inválido.", ex);
        }
    }

    internal void Validate(string minecraft, ClientPack pack, IInstallationSource source)
    {
        var installUrl = Loader switch
        {
            "forge" => $"https://maven.minecraftforge.net/net/minecraftforge/forge/{Minecraft}-{Version}/forge-{Minecraft}-{Version}-installer.jar",
            "neoforge" => $"https://maven.neoforged.net/releases/net/neoforged/neoforge/{Version}/neoforge-{Version}-installer.jar",
            _ => null
        };
        var mainAllowed = (Loader, MainClass) is
            ("fabric", "net.fabricmc.loader.impl.launch.knot.KnotClient") or
            ("forge", "net.minecraftforge.bootstrap.ForgeBootstrap") or
            ("forge", "cpw.mods.bootstraplauncher.BootstrapLauncher") or
            ("neoforge", "cpw.mods.bootstraplauncher.BootstrapLauncher") or
            ("neoforge", "net.neoforged.fml.startup.Client");
        if (Schema != 1 || Minecraft != minecraft || Loader != pack.Loader || Version != pack.Version ||
            !mainAllowed || Libraries is not { Length: > 0 and <= 512 } ||
            JvmArguments is not { Length: <= 128 } || GameArguments is not { Length: <= 64 } ||
            (installUrl is null ? Installer is not null :
                Installer is null || Installer.Url != installUrl || !AllowedArtifact(Installer.Url, source) ||
                !ValidArtifact(Installer.Size, Installer.Sha256)))
            throw new InvalidDataException("El cargador firmado no coincide con la receta admitida.");

        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var file in Libraries)
        {
            if (file is null || !ValidArtifact(file.Size, file.Sha256) || (total += file.Size) > 2L * 1024 * 1024 * 1024 ||
                !Regex.IsMatch(file.Name, @"\A[A-Za-z0-9_.+\-]+(?::[A-Za-z0-9_.+\-]+){2,3}(?:@[A-Za-z0-9.]+)?\z") ||
                file.Path.Length > 240 || (file.Runtime ? !file.Path.EndsWith(".jar", StringComparison.Ordinal) :
                    Path.GetExtension(file.Path) is not (".jar" or ".zip" or ".lzma" or ".txt")) ||
                !SafePath(file.Path) || !paths.Add(file.Path) ||
                (file.Url.Length == 0 ? Installer is null :
                    !AllowedArtifact(file.Url, source) ||
                    !Uri.UnescapeDataString(new Uri(file.Url).AbsolutePath).EndsWith("/" + file.Path, StringComparison.Ordinal)))
                throw new InvalidDataException("Biblioteca no permitida en el perfil firmado.");
        }
        if (!Libraries.Any(lib => lib.Runtime)) throw new InvalidDataException("Faltan bibliotecas del cargador.");
        ValidateArguments(paths);
    }

    private void ValidateArguments(HashSet<string> paths)
    {
        const string assetPaths = @"(?:\$\{library_directory\}/[A-Za-z0-9_./+\-]+)(?:\$\{classpath_separator\}\$\{library_directory\}/[A-Za-z0-9_./+\-]+)*";
        for (var i = 0; i < JvmArguments.Length; i++)
        {
            var arg = JvmArguments[i];
            if (arg is not { Length: <= 8192 }) throw new InvalidDataException("Argumento JVM inválido.");
            if (arg is "-p" or "--module-path" or "--class-path" or "-cp")
            {
                if (++i >= JvmArguments.Length || !Regex.IsMatch(JvmArguments[i], @"\A" + assetPaths + @"\z") ||
                    !JvmArguments[i].Split("${classpath_separator}", StringSplitOptions.None)
                        .All(path => paths.Contains(path["${library_directory}/".Length..])))
                    throw new InvalidDataException("La ruta de módulos no pertenece al inventario firmado.");
                continue;
            }
            if (arg is "--add-modules" or "--add-opens" or "--add-exports" or "--add-reads" or "--enable-native-access")
            {
                if (++i >= JvmArguments.Length || !Regex.IsMatch(JvmArguments[i], @"\A[A-Za-z0-9_.=,/\-]{1,256}\z"))
                    throw new InvalidDataException("Opción modular JVM inválida.");
                continue;
            }
            if (arg is "-XX:+UseCompactObjectHeaders" or "-XX:+UnlockDiagnosticVMOptions" or "-XX:-UseBASE64Intrinsics" or
                "-Djava.net.preferIPv6Addresses=system" or "-DlibraryDirectory=${library_directory}" or
                "-DFabricMcEmu= net.minecraft.client.main.Main " or "-DFabricMcEmu=net.minecraft.client.main.Main" ||
                Regex.IsMatch(arg, @"\A-D(ignoreList|mergeModules|fml\.ignoreList|forgewrapper\.librariesDir)=[A-Za-z0-9_.+,$\{\}\-]{1,512}\z") ||
                Regex.IsMatch(arg, @"\A--(enable-native-access|add-modules|add-opens|add-exports|add-reads)=[A-Za-z0-9_.=,/\-]{1,256}\z"))
                continue;
            throw new InvalidDataException("Opción JVM no admitida en el perfil firmado: " + arg);
        }
        if (GameArguments.Length % 2 != 0) throw new InvalidDataException("Argumentos del cargador incompletos.");
        for (var i = 0; i < GameArguments.Length; i += 2)
            if (!Regex.IsMatch(GameArguments[i], @"\A--(?:launchTarget|fml\.[A-Za-z]+Version)\z") ||
                !Regex.IsMatch(GameArguments[i + 1], @"\A[A-Za-z0-9_.+\-]{1,96}\z"))
                throw new InvalidDataException("Opción de juego ajena al cargador.");
    }

    private static bool SafePath(string path) => path.Split('/').All(part =>
        Regex.IsMatch(part, @"\A[A-Za-z0-9_][A-Za-z0-9_.+\-]*\z") && !part.EndsWith('.') &&
        !Regex.IsMatch(part, @"\A(?:CON|NUL|AUX|PRN|COM[0-9]|LPT[0-9])(?:\.|\z)", RegexOptions.IgnoreCase));

    private static bool ValidArtifact(long size, string sha256) => size is > 0 and <= 512L * 1024 * 1024 &&
        sha256.Length == 64 && sha256.All(char.IsAsciiHexDigit);

    private static bool AllowedArtifact(string url, IInstallationSource source) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && source.IsAllowed(uri) &&
        uri.IdnHost is "maven.fabricmc.net" or "maven.minecraftforge.net" or "maven.neoforged.net" or "libraries.minecraft.net";
}
