using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using CmlLib.Core;
using GCraft.Core.Minecraft;

namespace GCraft.Minecraft.Installation;

public sealed class MinecraftInstaller : IMinecraftInstaller
{
    private readonly string root;
    private readonly byte[] publicKey;
    private readonly IInstallationSource source;
    private readonly IMinecraftVersionReader reader;
    private readonly bool verifyExisting;

    public MinecraftInstaller(string dataDirectory, ReadOnlySpan<byte> trustedPublicKey,
        IInstallationSource source, IMinecraftVersionReader reader, bool verifyExisting = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        root = Path.GetFullPath(dataDirectory);
        publicKey = trustedPublicKey.ToArray();
        this.source = source;
        this.reader = reader;
        this.verifyExisting = verifyExisting;
    }

    public Task<MinecraftInstallation> InstallAsync(ReadOnlyMemory<byte> manifest,
        ReadOnlyMemory<byte> signature, IProgress<InstallationProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (manifest.Length is 0 or > 16 * 1024 * 1024 || signature.Length != 64)
            throw new InvalidDataException("Tamaño de manifiesto o de firma inválido.");

        return Task.Run(() => InstallCoreAsync(manifest.ToArray(), signature.ToArray(),
            progress, cancellationToken), cancellationToken);
    }

    private async Task<MinecraftInstallation> InstallCoreAsync(byte[] data, byte[] signature,
        IProgress<InstallationProgress>? progress, CancellationToken token)
    {
        var plan = InstallationManifest.Verify(data, signature, publicKey, source);
        token.ThrowIfCancellationRequested();

        CreateDirectory(root);
        var runtime = Path.Combine(root, "Runtime");
        CreateDirectory(runtime);
        var destination = Path.Combine(runtime, Convert.ToHexStringLower(SHA256.HashData(data)));
        if (Path.Exists(destination))
        {
            if (!verifyExisting || !Directory.Exists(destination) || IsLink(destination))
                throw new IOException("El destino de esta instalación ya existe. Se conservó sin cambios.");

            await VerifyExistingAsync(plan, destination, progress, token).ConfigureAwait(false);
            var existing = await CheckVersionAsync(plan, destination, token).ConfigureAwait(false);
            return new MinecraftInstallation(existing, destination,
                Path.GetFullPath(plan.JavaDirectory + "/bin/javaw.exe", destination));
        }

        var staging = Path.Combine(runtime, ".stage-" + Guid.NewGuid().ToString("N"));
        CreateDirectory(staging);
        try
        {
            await DownloadAsync(plan, staging, progress, token).ConfigureAwait(false);
            var version = await CheckVersionAsync(plan, staging, token).ConfigureAwait(false);
            var java = Path.GetFullPath(plan.JavaDirectory + "/bin/javaw.exe", destination);
            token.ThrowIfCancellationRequested();
            Directory.Move(staging, destination);
            return new MinecraftInstallation(version, destination, java);
        }
        catch
        {
            // El directorio temporal es exclusivo de este intento. Nunca se modifica el destino.
            if (Directory.Exists(staging) && !IsLink(staging))
                Directory.Delete(staging, recursive: true);
            throw;
        }
    }

    internal static async Task VerifyExistingAsync(InstallationManifest plan, string directory,
        IProgress<InstallationProgress>? progress, CancellationToken token)
    {
        var runtime = Directory.GetParent(directory) ?? throw new InvalidDataException("Ruta de instalación inválida.");
        if (runtime.Parent is null || IsLink(runtime.Parent.FullName) || IsLink(runtime.FullName) || IsLink(directory))
            throw new InvalidDataException("La instalación no admite enlaces.");
        var total = plan.Files.Sum(f => f.Size);
        long bytes = 0;
        var completed = 0;
        foreach (var file in plan.Files)
        {
            token.ThrowIfCancellationRequested();
            var path = directory;
            foreach (var segment in file.Path.Split('/'))
            {
                path = Path.Combine(path, segment);
                if (!Path.Exists(path) || IsLink(path))
                    throw new InvalidDataException("Falta un archivo de la instalación o se encontró un enlace.");
            }
            await using var input = File.OpenRead(path);
            if (input.Length != file.Size ||
                !Convert.ToHexString(await SHA256.HashDataAsync(input, token).ConfigureAwait(false))
                    .Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("La instalación existente no coincide con el manifiesto.");

            bytes += file.Size;
            completed++;
            progress?.Report(new InstallationProgress(completed, plan.Files.Length, bytes, total, Verifying: true));
        }
    }

    private async Task DownloadAsync(InstallationManifest plan, string staging,
        IProgress<InstallationProgress>? progress, CancellationToken token)
    {
        var buffer = new byte[81920];
        var total = plan.Files.Sum(file => file.Size);
        long received = 0;
        var completed = 0;
        void Report() => progress?.Report(new InstallationProgress(completed, plan.Files.Length, received, total));

        Report();
        foreach (var file in plan.Files)
        {
            token.ThrowIfCancellationRequested();
            var target = PrepareTarget(staging, file.Path);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            try
            {
                await using var input = await source.OpenReadAsync(file.Url, timeout.Token).ConfigureAwait(false);
                await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, bufferSize: 4096, useAsync: true);
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                long remaining = file.Size;
                int count;
                while ((count = await input.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) != 0)
                {
                    remaining -= count;
                    if (remaining < 0)
                        throw new InvalidDataException("La descarga supera el tamaño declarado.");

                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), timeout.Token).ConfigureAwait(false);
                    received += count;
                    Report();
                }

                if (remaining != 0 || !hash.GetHashAndReset().AsSpan().SequenceEqual(Convert.FromHexString(file.Sha256)))
                    throw new InvalidDataException("El tamaño o SHA-256 del archivo no coincide.");
            }
            catch (OperationCanceledException ex) when (!token.IsCancellationRequested &&
                (timeout.IsCancellationRequested || ex.InnerException is TimeoutException))
            {
                throw new TimeoutException("Se agotó el tiempo de descarga de un archivo.", ex);
            }

            completed++;
            Report();
        }
    }

    private async Task<MinecraftVersionInfo> CheckVersionAsync(InstallationManifest plan, string staging,
        CancellationToken token)
    {
        var paths = new MinecraftPath(staging);
        await using var json = File.OpenRead(paths.GetVersionJsonPath(plan.Version));
        var version = await reader.ReadAsync(json, token).ConfigureAwait(false);
        if (version.Id != plan.Version || version.JavaMajorVersion != plan.JavaMajor)
            throw new InvalidDataException("El descriptor de Minecraft no coincide con el manifiesto.");

        json.Position = 0;
        using var doc = await JsonDocument.ParseAsync(json, cancellationToken: token).ConfigureAwait(false);
        if (!doc.RootElement.TryGetProperty("javaVersion", out var java) ||
            java.ValueKind != JsonValueKind.Object || !java.TryGetProperty("component", out var component) ||
            component.ValueKind != JsonValueKind.String || component.GetString() != plan.JavaComponent)
            throw new InvalidDataException("El componente de Java no coincide con el descriptor.");

        var release = Path.Combine(staging, plan.JavaDirectory, "release");
        if (new FileInfo(release).Length > 64 * 1024)
            throw new InvalidDataException("El descriptor de Java es demasiado grande.");

        var lines = await File.ReadAllLinesAsync(release, token).ConfigureAwait(false);
        var entries = lines.Where(line => line.StartsWith("JAVA_VERSION=", StringComparison.Ordinal)).ToArray();
        if (entries.Length != 1 || !MatchesJavaVersion(entries[0], plan.JavaMajor))
            throw new InvalidDataException("La versión del runtime de Java no es compatible.");

        return version;
    }

    private static bool MatchesJavaVersion(string entry, int major)
    {
        const string prefix = "JAVA_VERSION=\"";
        if (!entry.StartsWith(prefix, StringComparison.Ordinal) || !entry.EndsWith('"') ||
            entry.Length <= prefix.Length + 1)
            return false;

        var parts = entry[prefix.Length..^1].Split('.');
        return parts[0] == major.ToString(CultureInfo.InvariantCulture) &&
               parts.All(part => part.Length > 0 && part.All(char.IsAsciiDigit));
    }

    private static string PrepareTarget(string staging, string relative)
    {
        var target = Path.GetFullPath(relative, staging);
        if (!target.StartsWith(staging + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Ruta fuera del directorio temporal.");

        var directory = staging;
        foreach (var segment in relative.Split('/')[..^1])
        {
            directory = Path.Combine(directory, segment);
            CreateDirectory(directory);
        }

        return target;
    }

    private static void CreateDirectory(string path)
    {
        Directory.CreateDirectory(path);
        if (IsLink(path))
            throw new InvalidDataException("La instalación no admite enlaces en el destino.");
    }

    private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
}
