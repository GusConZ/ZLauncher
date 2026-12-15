namespace GCraft.Core.Minecraft;

public interface IMinecraftVersionReader
{
    /// <summary>Lee los metadatos de una versión desde la posición actual y deja el flujo abierto.</summary>
    /// <exception cref="InvalidDataException">El descriptor es inválido o excede el límite de lectura.</exception>
    Task<MinecraftVersionInfo> ReadAsync(Stream descriptor, CancellationToken cancellationToken = default);
}
