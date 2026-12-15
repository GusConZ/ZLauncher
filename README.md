# GCraft Launcher

Aplicación WPF en desarrollo para Windows. La ventana permite guardar un nombre de jugador en este equipo. Mientras no exista una política de autorización para el entorno, el perfil permanece inactivo. El inicio de Minecraft sigue pendiente.

Con el SDK de .NET 10 y acceso a NuGet para la primera restauración, ejecutar desde la raíz en PowerShell

```powershell
dotnet build GCraft.Launcher.slnx -c Release
dotnet test --solution GCraft.Launcher.slnx -c Release --no-build
```

Consultar [AGENTS.md](AGENTS.md), el [estado del proyecto](docs/PROJECT_STATUS.md) y la [arquitectura](docs/ARCHITECTURE.md).
