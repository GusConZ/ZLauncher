using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GCraft.Publisher;

internal sealed class GitHubPublication(string workspace, string instance)
{
    private const string Repository = "GusConZ/GCraft.Catalog";
    private const string Remote = "https://github.com/" + Repository + ".git";

    internal async Task<Snapshot> FetchAsync(string directory, CancellationToken token)
    {
        await RunAsync("git", ["-c", "core.autocrlf=false", "clone", "--depth", "1", "--branch", "main", "--",
            Remote, directory], "Descargar el catálogo", token);
        var head = await RunAsync("git", ["-C", directory, "rev-parse", "HEAD"], "Leer la revisión", token);
        if (!Regex.IsMatch(head, @"\A[a-f0-9]{40}\z"))
            throw new InvalidDataException("Revisión de catálogo inválida.");
        return new PublisherCatalog().Read(directory, head);
    }

    internal async Task PublishAsync(Snapshot snapshot, Publication plan, IProgress<string> progress, CancellationToken token)
    {
        if (!plan.HasChanges) return;
        if (plan.Catalog != snapshot.Directory)
            throw new InvalidOperationException("Vuelve a preparar la vista previa del catálogo.");
        var local = await GitAsync(["rev-parse", "HEAD"], "Comprobar revisión local");
        if (local != snapshot.Head)
            throw new InvalidOperationException("La vista previa ya se utilizó. Recarga el catálogo y vuelve a prepararla.");
        var remote = await GitAsync(["ls-remote", "--", Remote, "refs/heads/main"], "Comprobar revisión de GitHub");
        if (remote != snapshot.Head + "\trefs/heads/main")
            throw new InvalidOperationException("El catálogo cambió en GitHub. Recárgalo antes de publicar.");
        await RunAsync("gh", ["auth", "status", "--hostname", "github.com"], "Comprobar la sesión de GitHub CLI", token);
        foreach (var asset in plan.Assets)
        {
            var match = Regex.Match(Path.GetFileName(asset), @"-([a-f0-9]{64})\.[a-z]+\z");
            await using var stream = InstanceFiles.OpenRead(asset);
            if (!match.Success || stream.Length is <= 0 or > InstanceFiles.MaxFile ||
                Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, token)) != match.Groups[1].Value)
                throw new InvalidDataException("Un archivo preparado cambió. Genera otra vista previa.");
        }
        foreach (var relative in plan.Paths)
        {
            var source = Path.Combine(plan.Staging, relative);
            var destination = Path.Combine(plan.Catalog, relative);
            var parent = Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            InstanceFiles.CheckLocal(parent);
            if (File.Exists(destination)) InstanceFiles.CheckLocal(new FileInfo(destination));
            File.Copy(source, destination, overwrite: true);
        }
        var updated = new PublisherCatalog().Read(plan.Catalog, snapshot.Head);
        if (plan.Paths.Contains($"servers/{plan.Server}/icon.png"))
        {
            var icon = updated.Icons[plan.Server];
            var bytes = InstanceFiles.ReadBounded(Path.Combine(plan.Catalog, "servers", plan.Server, "icon.png"), icon.Size);
            if (bytes.Length != icon.Size || PublisherCatalog.Hash(bytes) != icon.Sha256)
                throw new InvalidDataException("El icono de staging no coincide con el índice firmado.");
        }
        await GitAsync(["add", "--", .. plan.Paths], "Preparar el commit");
        var staged = await GitAsync(["diff", "--cached", "--name-only"], "Revisar el contenido del commit");
        var stagedPaths = staged.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (stagedPaths.Length == 0 || stagedPaths.Except(plan.Paths, StringComparer.Ordinal).Any())
            throw new InvalidDataException("El commit contiene archivos distintos a los de la vista previa.");
        await GitAsync(["-c", "core.whitespace=cr-at-eol", "diff", "--cached", "--check"],
            "Validar el diff del catálogo");
        await GitAsync(["-c", "core.hooksPath=NUL", "-c", "commit.gpgsign=false", "commit", "-m",
            $"Actualizar modpack {plan.Server} ({plan.Tag})"], "Crear el commit del catálogo");

        try
        {
            if (plan.Assets.Count > 0)
            {
                progress.Report("Creando la Release de archivos...");
                await GhAsync(["release", "create", plan.Tag, "--repo", Repository, "--draft", "--latest=false",
                    "--target", snapshot.Head, "--title", plan.Tag, "--notes", "Archivos nuevos o modificados del modpack."],
                    "Crear el borrador de la Release");
                var count = 0;
                foreach (var batch in plan.Assets.Chunk(12))
                {
                    progress.Report($"Subiendo archivos {count + 1}–{count + batch.Length} de {plan.Assets.Count}...");
                    await GhAsync(["release", "upload", plan.Tag, "--repo", Repository, .. batch],
                        "Subir archivos al borrador");
                    count += batch.Length;
                }
                await GhAsync(["release", "edit", plan.Tag, "--repo", Repository, "--draft=false", "--latest=false"],
                    "Publicar la Release");
            }
            progress.Report("Actualizando el catálogo firmado...");
            await GitAsync(["push", "--", Remote, "HEAD:refs/heads/main"], "Subir el catálogo");
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or OperationCanceledException)
        {
            throw new IOException($"La publicación no se completó. Revisa el catálogo y la Release {plan.Tag} en GitHub antes de reintentar.", exception);
        }

        Task<string> GitAsync(string[] args, string step) =>
            RunAsync("git", ["-c", "core.autocrlf=false", "-C", plan.Catalog, .. args], step, token);

        Task<string> GhAsync(string[] args, string step) => RunAsync("gh", args, step, token);
    }

    private async Task<string> RunAsync(string tool, string[] args, string step, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(step == "Subir archivos al borrador" ? 30 : 3));
        var start = new ProcessStartInfo(FindExecutable(tool))
        {
            WorkingDirectory = workspace,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.Environment["GH_PROMPT_DISABLED"] = "1";
        start.Environment["GIT_TERMINAL_PROMPT"] = "0";
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new IOException($"No se pudo iniciar {tool}.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync(deadline.Token); }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            await process.WaitForExitAsync(CancellationToken.None);
            token.ThrowIfCancellationRequested();
            throw new IOException($"{step} superó el tiempo de espera.");
        }
        await error;
        if (process.ExitCode != 0)
            throw new IOException($"{step} falló. Comprueba la conexión, la sesión de GitHub y tus permisos ({tool}, código {process.ExitCode}).");
        return (await output).Trim();
    }

    private string FindExecutable(string tool)
    {
        var excluded = instance.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var directory in paths)
        {
            if (!Path.IsPathFullyQualified(directory)) continue;
            var path = Path.GetFullPath(Path.Combine(directory, tool + ".exe"));
            if (!path.StartsWith(excluded, StringComparison.OrdinalIgnoreCase) && File.Exists(path)) return path;
        }
        throw new IOException($"Instala {tool switch { "gh" => "GitHub CLI (gh)", _ => "Git para Windows" }} y vuelve a abrir PublicarModpack.");
    }
}

internal sealed record PublisherSettings(string? ServerId)
{
    internal static PublisherSettings Load(string root)
    {
        var path = Path.Combine(root, InstanceFiles.SelectionFile);
        if (!File.Exists(path)) return new(ServerId: null);
        var result = JsonSerializer.Deserialize<PublisherSettings>(InstanceFiles.ReadBounded(path, 4096));
        return result ?? throw new InvalidDataException("La selección guardada de la instancia está dañada.");
    }

    internal void Save(string root)
    {
        var path = Path.Combine(root, InstanceFiles.SelectionFile);
        var temporary = path + ".tmp";
        InstanceFiles.CheckLocal(new DirectoryInfo(root));
        using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            JsonSerializer.Serialize(file, this);
        try { File.Move(temporary, path, overwrite: true); }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }
}
