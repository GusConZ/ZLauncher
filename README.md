# GCraft Launcher

Aplicación WPF en desarrollo para Windows. La ventana permite guardar un nombre de jugador en este equipo. Mientras no exista una política de autorización para el entorno, el perfil permanece inactivo. El inicio de Minecraft sigue pendiente.

Con el SDK de .NET 10 y acceso a NuGet para la primera restauración, ejecutar desde la raíz en PowerShell

```powershell
dotnet build GCraft.Launcher.slnx -c Release
dotnet test --solution GCraft.Launcher.slnx -c Release --no-build
```

## Instalación de prueba de la fase 04

En Windows x64, abrir la aplicación desde el repositorio con `dotnet run --project src/GCraft.App`. El botón **Instalar** prepara Minecraft 1.21.1 Vanilla y Java 21 en `artifacts/integration-test/Runtime/`. La ventana muestra el progreso y permite cancelar. Si el destino ya existe, se verifican sus archivos sin reemplazarlos.

Para ejecutar la misma operación desde consola, usar `dotnet run --project tools/GCraft.InstallCheck -c Release`. Se necesita conexión HTTPS para consultar los índices de Mojang. Una instalación limpia requiere aproximadamente 1 GB de descargas. El comprobador se mantiene separado de las pruebas automatizadas para que estas funcionen sin red. Ninguna de las dos vías inicia el juego ni instala Java en el sistema.

## Instancias locales de la fase 05

En **Instancias locales**, escribe un nombre y pulsa **Crear y activar**. Para cambiar de instancia, selecciónala en la lista y pulsa **Activar**. GCraft recuerda la última selección al abrirse de nuevo.

Cada instancia de Vanilla 1.21.1 tiene su propio directorio `%LOCALAPPDATA%\GCraft\Instances\<id>\game`. La selección es local e independiente del perfil. Crear o activar una instancia no descarga ni ejecuta el juego.

Consultar [AGENTS.md](AGENTS.md), el [estado del proyecto](docs/PROJECT_STATUS.md) y la [arquitectura](docs/ARCHITECTURE.md).
