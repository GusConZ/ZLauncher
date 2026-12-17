using GCraft.Core.Minecraft;

namespace GCraft.Minecraft.Installation;

public sealed class Vanilla1211Installer(string dataDirectory, IInstallationSource source)
    : IVanillaInstaller, IInstallationVerifier
{
    private sealed record Verified(MinecraftInstallation Installation, byte[] Manifest);
    private volatile Verified? verified;

    public Task VerifyAsync(MinecraftInstallation installation, IProgress<InstallationProgress> progress,
        CancellationToken token) => Task.Run(async () =>
    {
        var snapshot = verified;
        if (snapshot is null || snapshot.Installation != installation)
            throw new InvalidDataException("Verifica primero esta instalación.");

        var plan = InstallationManifest.Verify(snapshot.Manifest, Convert.FromBase64String(Signature),
            Convert.FromBase64String(PublicKey), source);
        await MinecraftInstaller.VerifyExistingAsync(plan, installation.Root, progress, token).ConfigureAwait(false);
    }, token);

    // Firma local de prueba del inventario de Windows x64. La clave privada no se conserva.
    private const string PublicKey =
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEF1m1ee5EuH/0wjRGx4oBBjoipvl6AMf7PxWDMMRB0Yq+QZsFs70LgsEXSa34p+yUkXrFftnlIR0wgeKKNUPN8A==";
    private const string Signature =
        "xUszirmoLExdAXVS41f/P2FjzO+z5wgMOmYaHiVtv32nf91m5H/pa/DYvLnwgywZ09Edo1Cvl4IRYH/RwICVkQ==";

    public Task<MinecraftInstallation> InstallAsync(IProgress<InstallationProgress> progress,
        CancellationToken cancellationToken) =>
        Task.Run(() => PrepareAsync(progress, cancellationToken), cancellationToken);

    private async Task<MinecraftInstallation> PrepareAsync(IProgress<InstallationProgress> progress,
        CancellationToken token)
    {
        verified = null;
        progress.Report(new InstallationProgress(0, 3, 0, 0));
        var version = await ReadMetadataAsync(VanillaManifest.VersionUrl, token).ConfigureAwait(false);
        progress.Report(new InstallationProgress(1, 3, 0, 0));
        var assets = await ReadMetadataAsync(VanillaManifest.AssetsUrl, token).ConfigureAwait(false);
        progress.Report(new InstallationProgress(2, 3, 0, 0));
        var java = await ReadMetadataAsync(VanillaManifest.JavaUrl, token).ConfigureAwait(false);
        progress.Report(new InstallationProgress(3, 3, 0, 0));

        using var hashes = new StreamReader(typeof(Vanilla1211Installer).Assembly
            .GetManifestResourceStream("GCraft.Minecraft.Installation.Vanilla1211.sha256")
            ?? throw new InvalidDataException("Falta el inventario de Minecraft 1.21.1."));
        var manifest = VanillaManifest.Build(version, assets, java, hashes);
        var installer = new MinecraftInstaller(dataDirectory, Convert.FromBase64String(PublicKey),
            source, new CmlLibVersionReader(), verifyExisting: true);
        var installation = await installer.InstallAsync(manifest, Convert.FromBase64String(Signature), progress, token)
            .ConfigureAwait(false);
        verified = new Verified(installation, manifest);
        return installation;
    }

    private async Task<byte[]> ReadMetadataAsync(string url, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        try
        {
            await using var input = await source.OpenReadAsync(new Uri(url), timeout.Token).ConfigureAwait(false);
            using var output = new MemoryStream();
            var buffer = new byte[16384];
            int read;
            while ((read = await input.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
            {
                if (output.Length + read > 1024 * 1024)
                    throw new InvalidDataException("Descriptor oficial demasiado grande.");
                output.Write(buffer, 0, read);
            }
            return output.ToArray();
        }
        catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("Se agotó el tiempo de lectura de los índices.", ex);
        }
    }
}
