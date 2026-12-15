# Estado

## 2026-12-15 · Fase 03 aprobada

El commit local `3121fc4` registra la fase 02 aprobada en `feature/fase-02`. El perfil local se desarrolló en `feature/fase-03`. No hay remotos configurados ni publicaciones.

### Perfil local

- La ventana WPF permite editar, validar y guardar el nombre de jugador. El ViewModel recibe el almacenamiento y la política de autorización mediante interfaces. Deshabilita la edición durante las operaciones y permite reintentar ante errores de escritura.
- Core acepta provisionalmente nombres de 3 a 16 caracteres con letras ASCII, dígitos y guion bajo. Para crear un perfil con el nombre guardado se requiere una decisión favorable de `ILocalProfilePolicy` para el entorno actual.
- Infrastructure conserva solo el nombre y la versión del esquema en `%LOCALAPPDATA%\GCraft\Config\local-profile.json`. Rechaza archivos incompatibles, enlaces y campos desconocidos. Escribir un permiso en el JSON no habilita un perfil.
- Se añadió `GCraft.App.Tests` para comprobar el ViewModel. No se agregaron paquetes externos ni se modificó el adaptador de Minecraft.

### Resultados

| Verificación | Compilación de 8 proyectos | Core | Infrastructure | Minecraft | App | Total |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Debug, ejecución directa de los ensamblados | 0 errores, 0 advertencias | 15 | 10 | 16 | 4 | 45 correctas |
| Release, `dotnet test --solution GCraft.Launcher.slnx -c Release --no-build --no-restore` | 0 errores, 0 advertencias | 15 | 10 | 16 | 4 | 45 correctas |

En cada configuración hubo 0 fallos y 0 omisiones. Las 26 pruebas nuevas cubren nombres, permisos y revocación simulados, persistencia, conservación de archivos inválidos, cancelación y comportamiento del ViewModel. Las pruebas usaron carpetas temporales dentro del proyecto y datos ficticios. No se inspeccionó visualmente la ventana.

**Pendiente de definición** — La fuente de confianza que autoriza el uso de perfiles locales en cada entorno. Por defecto la aplicación permite guardar la preferencia y mantiene el perfil inactivo. No se generan sesiones ni se acredita la propiedad del juego.

## 2026-12-15 · Fase 02 aprobada

El primer commit local `23a4e68` guarda los 36 archivos de la fase 01 aprobada en `feature/fase-01`. El adaptador de la fase 02 se desarrolló en `feature/fase-02`. No se configuraron remotos ni se publicó contenido.

### Adaptador de Minecraft

- Core define `IMinecraftVersionReader` y `MinecraftVersionInfo` sin paquetes externos ni referencias a WPF. `GCraft.Minecraft` implementa `CmlLibVersionReader` y mantiene Core como única referencia a otro proyecto.
- Se restauró CmlLib.Core 4.1.0 desde NuGet y se comprobó la lectura con su ensamblado `net8.0` en .NET 10. Las dependencias transitivas resueltas son CmlLib.Core.Commons 4.0.0, LZMA-SDK 19.0.0 y SharpZipLib 1.4.2.
- El lector recibe un flujo local, admite cancelación y devuelve identificador, tipo y versión principal de Java si figura en el descriptor. El análisis se ejecuta fuera del hilo de la interfaz. Se rechazan entradas inválidas, propiedades duplicadas y documentos de más de 2 MiB.
- Se añadió `GCraft.Minecraft.Tests` a la solución. Las pruebas usan descriptores sintéticos en memoria, sin consultar servidores ni acceder a una instalación del juego.

### Verificación

| Configuración | Compilación de 7 proyectos | Core | Infrastructure | Minecraft | Total |
| --- | --- | ---: | ---: | ---: | ---: |
| Debug, ejecución directa de los ensamblados | 0 errores, 0 advertencias | 2 | 1 | 16 | 19 correctas |
| Release, `dotnet test --solution GCraft.Launcher.slnx -c Release --no-build --no-restore` | 0 errores, 0 advertencias | 2 | 1 | 16 | 19 correctas |

En ambas configuraciones hubo 0 fallos y 0 omisiones. Se comprobaron la conversión de datos, los requisitos de Java ausentes o inválidos, la conservación del flujo, el límite de tamaño y la cancelación antes y durante la lectura. No quedan bloqueos técnicos para esta entrega.

Al cierre de la fase 02 el lector aún no tenía un consumidor en WPF. Los perfiles, la autenticación, la instalación y el lanzamiento quedaron fuera del alcance del adaptador.

## 2026-12-15 · Fases 00 y 01 completadas

Al cierre de la fase 01 quedaba pendiente la aprobación para iniciar el adaptador de Minecraft.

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
