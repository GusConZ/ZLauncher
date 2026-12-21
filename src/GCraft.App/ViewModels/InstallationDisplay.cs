using GCraft.Core.Minecraft;

namespace GCraft.App.ViewModels;

internal static class InstallationDisplay
{
    internal static int? Percent(InstallationProgress progress)
    {
        var phase = Phase(progress);
        var useBytes = progress.TotalBytes > 0 &&
            (phase == InstallationPhase.Downloading || progress.TotalFiles <= 0);
        var (completed, total) = useBytes
            ? (progress.Bytes, progress.TotalBytes)
            : ((long)progress.CompletedFiles, (long)progress.TotalFiles);
        return total > 0 ? (int)(100d * Math.Clamp(completed, 0, total) / total) : null;
    }

    internal static string Text(InstallationProgress progress)
    {
        var stage = Phase(progress) switch
        {
            InstallationPhase.Verifying => "Verificando…",
            InstallationPhase.Downloading => "Descargando…",
            InstallationPhase.Installing => "Instalando…",
            InstallationPhase.Updating => "Actualizando…",
            _ => "Preparando la instalación…"
        };
        return Percent(progress) is { } percent ? $"{stage} {percent} %" : stage;
    }

    private static InstallationPhase Phase(InstallationProgress progress) => progress.Phase ??
        (progress.Verifying ? InstallationPhase.Verifying :
            progress.TotalBytes > 0 ? InstallationPhase.Downloading : InstallationPhase.Preparing);
}
