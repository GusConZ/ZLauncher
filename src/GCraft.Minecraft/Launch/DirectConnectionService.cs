using CmlLib.Core.Auth;
using GCraft.Core.Catalog;
using GCraft.Core.Instances;
using GCraft.Core.Minecraft;
using GCraft.Core.Profiles;
using GCraft.Minecraft.Installation;
using GCraft.Minecraft.Modpacks;

namespace GCraft.Minecraft.Launch;

/// <summary>Entrega una sesión ya autorizada para el perfil y el servidor. No crea identidades locales.</summary>
public interface IAuthorizedSessionProvider
{
    MSession? GetAuthorizedSession(LocalProfile profile, CatalogServer server);
}

public sealed class DirectConnectionService(
    IInstanceManager instances, IInstallationVerifier verifier, ILocalProfilePolicy policy,
    IAuthorizedSessionProvider? sessions, IInstallationSource? packSource = null,
    SignedRuntimeFiles? profiles = null) : IDirectConnectionService
{
    private int starting;

    public async Task<IRunningGame> StartAsync(DirectConnection request, IProgress<InstallationProgress> progress,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (request.Requirement != ConnectionRequirement.Ready || request.Profile is not { } profile ||
            request.Server is not { } server || request.Installation is not { } installation ||
            sessions is null || !policy.Allows(profile.Name))
            throw new InvalidOperationException("No se cumplen los requisitos de conexión.");

        if (Interlocked.Exchange(ref starting, 1) != 0)
            throw new InvalidOperationException("Ya hay un inicio en curso.");
        try
        {
            await verifier.VerifyAsync(installation, progress, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (!policy.Allows(profile.Name))
                throw new InvalidOperationException("El perfil ya no está autorizado.");
            var location = await instances.ResolveActiveAsync(installation, token).ConfigureAwait(false);
            if (location.Instance != request.Instance || location.Installation != installation)
                throw new InvalidOperationException("Cambió la instancia activa.");

            LoaderRuntime? runtime = null;
            if (server.Pack is { } pack)
            {
                if (packSource is null) throw new InvalidOperationException("Falta el origen del modpack.");
                if (pack.Loader == "vanilla")
                    await Task.Run(() => new ModSynchronizer(packSource)
                        .SynchronizeAsync(location.GameDirectory, pack, progress, token, server.Id, server.MinecraftVersion),
                        token).ConfigureAwait(false);
                else
                    runtime = await Task.Run(() => new PackInstaller(packSource, profiles)
                        .PrepareAsync(location, pack, server.Id, progress, token,
                            pack.RuntimeProfiles is null ? null : (verifier as Vanilla1211Installer)?.GetVerifiedPlan(installation)),
                        token).ConfigureAwait(false);
                if (await instances.ResolveActiveAsync(installation, token).ConfigureAwait(false) != location)
                    throw new InvalidOperationException("Cambió la instancia activa.");
            }
            return await Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();
                var session = sessions.GetAuthorizedSession(profile, server);
                if (session is null || session.Username != profile.Name.Value || !session.CheckIsValid())
                    throw new InvalidOperationException("Falta una sesión autorizada.");

                var process = QuickPlayProcess.Build(location, server, session, runtime, request.JoinServer);
                try
                {
                    token.ThrowIfCancellationRequested();
                    if (!policy.Allows(profile.Name))
                        throw new InvalidOperationException("El perfil ya no está autorizado.");
                    MultiplayerServerList.EnsureSaved(runtime?.GameDirectory ?? location.GameDirectory, server, token);
                    token.ThrowIfCancellationRequested();
                    if (!process.Start()) throw new InvalidOperationException("No se pudo iniciar Minecraft.");
                    return new RunningGame(process);
                }
                catch
                {
                    process.Dispose();
                    throw;
                }
            }, token).ConfigureAwait(false);
        }
        finally
        {
            Volatile.Write(ref starting, 0);
        }
    }

    private sealed class RunningGame(System.Diagnostics.Process process) : IRunningGame
    {
        public Task WaitForExitAsync(CancellationToken token) => process.WaitForExitAsync(token);

        public bool RequestClose()
        {
            if (process.HasExited) return true;
            process.Refresh();
            return process.CloseMainWindow();
        }

        public void Dispose() => process.Dispose();
    }
}
