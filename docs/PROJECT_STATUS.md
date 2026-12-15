# Estado

## 2026-12-15 · Fases 00 y 01 completadas

**Siguiente paso** — Esperar la aprobación de la fase 02. El adaptador de Minecraft sigue pendiente.

### Entorno y compatibilidad

- Windows 10 Pro x64, compilación 19045.6466. Git 2.50.0.windows.1, SDK .NET 10.0.403, MSBuild 18.9.15 y Microsoft.WindowsDesktop.App 10.0.14.
- Se comprobaron `git --version`, `dotnet --info` y `dotnet new list wpf`. Una aplicación temporal de la plantilla WPF compiló en Release con 0 errores y 0 advertencias.
- NuGet calcula compatibilidad de [CmlLib.Core 4.1.0](https://www.nuget.org/packages/CmlLib.Core) con `net10.0` a partir de sus destinos, entre ellos `net8.0`. [Velopack 1.2.161](https://www.nuget.org/packages/Velopack/1.2.161) incluye `net10.0`. La revisión se limitó a los metadatos. Ambos paquetes siguen sin instalar ni fijar.

### Solución y pruebas

- Git local inicializado en `feature/fase-01`, sin commits ni remotos al cierre de la sesión.
- `GCraft.Launcher.slnx` contiene App, Core, Minecraft, Infrastructure y los proyectos de pruebas de Core e Infrastructure. App muestra una ventana WPF mínima con MVVM. Las tres bibliotecas quedan sin lógica funcional.
- Las referencias resueltas coinciden con [ARCHITECTURE.md](ARCHITECTURE.md). App referencia las tres bibliotecas. Minecraft e Infrastructure solo referencian Core. Core no referencia otros proyectos. Cada proyecto de pruebas referencia su módulo. No hay ciclos ni paquetes NuGet de producción.
- Único paquete directo de pruebas `xunit.v3.mtp-v2` 4.0.4. Configuración compartida de pruebas en `tests/Directory.Build.props` y selección del ejecutor en `global.json`.

| Verificación | Resultado |
| --- | --- |
| Compilación de los seis proyectos en Debug y Release | 0 errores y 0 advertencias en ambas configuraciones |
| `dotnet test --solution GCraft.Launcher.slnx -c Release --no-build --no-restore` | 3 correctas, 0 fallidas, 0 omitidas |
| Ejecución directa de los dos ensamblados de pruebas en Debug | 2 correctas en Core y 1 en Infrastructure |

Las pruebas inspeccionan las declaraciones de los archivos `.csproj`. Comprueban el aislamiento de Core frente a referencias a proyectos y paquetes, la ausencia de WPF en Core y la referencia exclusiva de Infrastructure a Core entre los proyectos. La validación de WPF cubrió la compilación, sin abrir la ventana.

### Incidencias resueltas

El entorno aislado rechazó la conexión a NuGet y la comunicación local entre procesos de `dotnet test`. La restauración y la ejecución en Release finalizaron correctamente con los permisos correspondientes. Las cachés de esta sesión se dirigieron a `artifacts/`, excluido de Git. No quedan bloqueos técnicos para la fase 01.

## Registro inicial de planificación

Fase 00 pendiente de validación local. Paquete de planificación creado.
No existe solución compilable, repositorio remoto ni dependencias instaladas verificadas.
Siguiente tarea: comprobar entorno y crear solución mínima según PROMPT-CODEX.md.
Registrar por tarea: fecha, cambios, compilación, pruebas, bloqueos y siguiente paso.
