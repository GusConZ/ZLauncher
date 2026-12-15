# GCraft Launcher

Aplicación WPF en desarrollo para Windows. La fase 01 incluye una ventana MVVM y pruebas de arquitectura. El inicio de Minecraft sigue pendiente.

Con el SDK de .NET 10 y acceso a NuGet para la primera restauración, ejecutar desde la raíz en PowerShell

```powershell
dotnet build GCraft.Launcher.slnx -c Release
dotnet test --solution GCraft.Launcher.slnx -c Release --no-build
```

Consultar [AGENTS.md](AGENTS.md), el [estado del proyecto](docs/PROJECT_STATUS.md) y la [arquitectura](docs/ARCHITECTURE.md).
