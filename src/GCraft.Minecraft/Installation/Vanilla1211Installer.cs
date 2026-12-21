using GCraft.Core.Catalog;
using GCraft.Core.Minecraft;

namespace GCraft.Minecraft.Installation;

public sealed class Vanilla1211Installer(string dataDirectory, IInstallationSource source, SignedRuntimeFiles? profiles = null)
    : IVanillaInstaller, IInstallationVerifier
{
    private sealed record Verified(MinecraftInstallation Installation, InstallationManifest Plan);
    private volatile Verified? verified;

    public Task VerifyAsync(MinecraftInstallation installation, IProgress<InstallationProgress> progress,
        CancellationToken token) => Task.Run(async () =>
    {
        await MinecraftInstaller.VerifyExistingAsync(GetVerifiedPlan(installation), installation.Root, progress, token)
            .ConfigureAwait(false);
    }, token);

    internal InstallationManifest GetVerifiedPlan(MinecraftInstallation installation)
    {
        var snapshot = verified;
        return snapshot is not null && snapshot.Installation == installation
            ? snapshot.Plan
            : throw new InvalidDataException("Verifica primero esta instalación.");
    }

    public Task<MinecraftInstallation> InstallAsync(IProgress<InstallationProgress> progress,
        CancellationToken cancellationToken) =>
        InstallAsync(MinecraftCompatibility.DefaultVersion, progress, cancellationToken);

    public Task<MinecraftInstallation> InstallAsync(string version, IProgress<InstallationProgress> progress,
        CancellationToken cancellationToken) =>
        Task.Run(() => PrepareAsync(VanillaManifest.For(version), progress, cancellationToken), cancellationToken);

    public Task<MinecraftInstallation> InstallAsync(CatalogServer server, IProgress<InstallationProgress> progress,
        CancellationToken cancellationToken) => server.Pack?.RuntimeProfiles is { } profile
        ? Task.Run(() => PrepareProfileAsync(server, profile.Installation, progress, cancellationToken), cancellationToken)
        : InstallAsync(server.MinecraftVersion, progress, cancellationToken);

    private async Task<MinecraftInstallation> PrepareProfileAsync(CatalogServer server, string url,
        IProgress<InstallationProgress> progress, CancellationToken token)
    {
        server.Pack!.Validate(server.MinecraftVersion, server.Id);
        if (profiles is null) throw new InvalidDataException("Los perfiles remotos no están configurados.");
        verified = null;
        var (data, signature) = await profiles.ReadAsync(url, 16 * 1024 * 1024, token).ConfigureAwait(false);
        var plan = InstallationManifest.Verify(data, signature, profiles.PublicKey, source);
        if (plan.Version != server.MinecraftVersion || plan.JavaMajor != MinecraftCompatibility.RequiredJava(plan.Version))
            throw new InvalidDataException("La instalación firmada no coincide con la versión del catálogo.");
        var installer = new MinecraftInstaller(dataDirectory, profiles.PublicKey, source,
            new CmlLibVersionReader(), verifyExisting: true);
        var installation = await installer.InstallAsync(data, signature, progress, token).ConfigureAwait(false);
        installation = installation with
        {
            RuntimeProfileUrl = url,
            DescriptorSha256 = plan.Files.Single(f => f.Path == plan.VersionBase + ".json").Sha256.ToLowerInvariant()
        };
        verified = new Verified(installation, plan);
        return installation;
    }

    private async Task<MinecraftInstallation> PrepareAsync(VanillaManifest.Release release, IProgress<InstallationProgress> progress,
        CancellationToken token)
    {
        verified = null;
        progress.Report(new InstallationProgress(0, 3, 0, 0));
        var version = await ReadMetadataAsync(release.DescriptorUrl, token).ConfigureAwait(false);
        progress.Report(new InstallationProgress(1, 3, 0, 0));
        var assets = await ReadMetadataAsync(release.AssetsUrl, token).ConfigureAwait(false);
        progress.Report(new InstallationProgress(2, 3, 0, 0));
        var java = await ReadMetadataAsync(VanillaManifest.JavaUrl, token).ConfigureAwait(false);
        progress.Report(new InstallationProgress(3, 3, 0, 0));

        using var hashes = OpenHashes("Vanilla1211.sha256");
        using var extra = release.ExtraHashes is { } name ? OpenHashes(name) : null;
        var manifest = VanillaManifest.Build(release, version, assets, java, hashes, extra);
        var publicKey = Convert.FromBase64String(release.PublicKey);
        var signature = Convert.FromBase64String(release.Signature);
        var plan = InstallationManifest.Verify(manifest, signature, publicKey, source);
        var installer = new MinecraftInstaller(dataDirectory, publicKey,
            source, new CmlLibVersionReader(), verifyExisting: true);
        var installation = await installer.InstallAsync(manifest, signature, progress, token)
            .ConfigureAwait(false);
        verified = new Verified(installation, plan);
        return installation;
    }

    private static StreamReader OpenHashes(string name) => new(typeof(Vanilla1211Installer).Assembly
        .GetManifestResourceStream("GCraft.Minecraft.Installation." + name)
        ?? throw new InvalidDataException("Falta el inventario de Minecraft."));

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
