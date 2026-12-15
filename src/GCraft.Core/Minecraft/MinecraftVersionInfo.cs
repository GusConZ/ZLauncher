namespace GCraft.Core.Minecraft;

/// <summary>Datos declarados en una versión, sin resolver herencia ni comprobar la instalación.</summary>
public sealed record MinecraftVersionInfo(string Id, string Type, int? JavaMajorVersion);
