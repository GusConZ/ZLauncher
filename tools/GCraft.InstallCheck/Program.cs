using System.Text.Json;
using GCraft.Core.Minecraft;
using GCraft.Infrastructure.Downloads;
using GCraft.Minecraft.Installation;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

var root = IntegrationDirectory.Find();
using var source = new MojangFileSource(Path.Combine(root, "objects"));
var installer = new Vanilla1211Installer(root, source);
var progress = new ConsoleProgress();
var started = DateTimeOffset.UtcNow;
var installed = await installer.InstallAsync(progress, cancellation.Token);
var summary = new
{
    started,
    finished = DateTimeOffset.UtcNow,
    installed.Version,
    directory = Path.GetFileName(installed.Root),
    java = Path.GetRelativePath(installed.Root, installed.JavaExecutable),
    progress.Last
};
Console.WriteLine(JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));

sealed class ConsoleProgress : IProgress<InstallationProgress>
{
    public InstallationProgress? Last { get; private set; }
    public void Report(InstallationProgress value)
    {
        if (Last?.CompletedFiles != value.CompletedFiles &&
            (value.CompletedFiles % 500 == 0 || value.CompletedFiles == value.TotalFiles))
            Console.WriteLine($"{value.CompletedFiles}/{value.TotalFiles} archivos, {value.Bytes}/{value.TotalBytes} bytes");
        Last = value;
    }
}
