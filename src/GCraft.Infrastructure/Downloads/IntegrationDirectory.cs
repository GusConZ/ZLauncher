namespace GCraft.Infrastructure.Downloads;

public static class IntegrationDirectory
{
    public static string Find()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "GCraft.Launcher.slnx")))
            directory = directory.Parent;

        if (directory is null)
            throw new InvalidOperationException("La prueba solo está disponible dentro del repositorio de GCraft.");

        var path = directory.FullName;
        foreach (var segment in new[] { "artifacts", "integration-test" })
        {
            path = Path.Combine(path, segment);
            if (Path.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("La carpeta de integración no admite enlaces.");
        }

        return path;
    }
}
