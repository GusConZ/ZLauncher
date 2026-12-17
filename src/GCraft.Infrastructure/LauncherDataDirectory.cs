namespace GCraft.Infrastructure;

public static class LauncherDataDirectory
{
    public static string Prepare(string localApplicationData)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(localApplicationData);
        var parent = Path.GetFullPath(localApplicationData);
        var destination = Path.Combine(parent, ".zlauncher");
        var legacy = Path.Combine(parent, "GCraft");

        if (IsDataDirectory(destination)) return destination;
        if (IsDataDirectory(legacy)) Directory.Move(legacy, destination);
        return destination;
    }

    private static bool IsDataDirectory(string path)
    {
        if (!Path.Exists(path)) return false;
        var attributes = File.GetAttributes(path);
        if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
            throw new InvalidDataException("La carpeta de datos no es un directorio local válido.");
        return true;
    }
}
