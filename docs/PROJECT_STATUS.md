# Estado

## 2026-12-16 · Fase 05 aprobada, instancias locales

El commit local `ccc5cea` registra la fase 04 aprobada en `feature/fase-04`. La fase 05 se implementó y verificó el 15 de diciembre en `feature/fase-05`.

### Instancias locales

- La ventana WPF permite crear y activar instancias de Vanilla 1.21.1, cambiar entre ellas y recuperar la última selección. El gestor rechaza nombres inválidos o duplicados.
- Core define el modelo y los contratos. Infrastructure guarda los metadatos en `Instances/<id>/instance.json` y la selección en `Instances/active.json`. Cada carpeta `game` mantiene separados mundos, capturas, recursos, configuración y registros. La aplicación usa `%LOCALAPPDATA%/GCraft` como raíz y las pruebas inyectan rutas del repositorio.
- El gestor de Minecraft asocia la instancia activa a una instalación verificada compatible con Minecraft 1.21.1 y Java 21. Las instancias comparten los binarios. No se añadieron dependencias.

### Verificación de la fase 05

- La solución compiló en Debug y Release con 0 advertencias y 0 errores. Pasaron 126 de 126 pruebas en cada configuración, sin omisiones. Se añadieron 33 pruebas. El total se distribuye en Core (29), Infrastructure (30), Minecraft (56) y App (11). En Debug se ejecutaron los cuatro ensamblados directamente y en Release se usó `dotnet test --solution GCraft.Launcher.slnx -c Release --no-build --no-restore`.
- En la primera ejecución de Debug falló de forma intermitente `SuccessfulVerificationAllowsRepeatingTheCheck`. Sin contexto de interfaz, una notificación tardía de progreso podía sobrescribir el resultado final. Se corrigió la entrega de progreso y se repitieron además las 11 pruebas de App tres veces con éxito.
- En una ventana WPF fuera de pantalla se crearon **Exploración** y **Construcción** bajo `artifacts/phase05-check/`. Se escribió un archivo de prueba en `saves` de Exploración y se comprobó que no aparecía en Construcción. Al volver a activar Exploración y cargar un gestor nuevo, se conservaron la selección y el archivo.
- Se leyeron con CmlLib.Core los metadatos de la instalación de la fase 04 en `artifacts/integration-test/` y se comprobó la presencia de `javaw.exe`. Ambas instancias resolvieron la misma instalación y directorios de juego distintos. No se repitió el cálculo completo de hashes, no se ejecutaron Java ni Minecraft y no se modificó `.minecraft`.
- La captura `artifacts/phase05-check/instances.png` y el informe `artifacts/phase05-check/verification.json` quedan disponibles localmente y excluidos de Git.

## 2026-12-15 · Fase 04 aprobada, instalación real verificada

El commit local `b218c8d` registra la fase 03 aprobada en `feature/fase-03`. El instalador se desarrolló en `feature/fase-04`. No se configuraron remotos ni se publicó contenido.

### Alcance

- Core define los contratos de instalación y descarga, el progreso y el resultado. Continúa sin referencias a WPF ni a proveedores externos.
- Infrastructure limita las descargas a orígenes HTTPS permitidos, sin redirecciones automáticas ni cookies. Minecraft coordina lectura asíncrona, cancelación, límites de tiempo y progreso por archivo y por bytes.
- El instalador para Windows x64 valida la firma del manifiesto de GCraft, el esquema, las rutas, los tamaños y los hashes SHA-256. Comprueba el identificador de Minecraft, el componente de Java y la versión principal del runtime. El [README del módulo](../src/GCraft.Minecraft/README.md) describe el formato provisional.
- El instalador mueve el directorio temporal al destino definitivo solo tras verificar los archivos. Si hay un error o una cancelación, descarta el intento. Conserva cualquier destino preexistente. No se añadieron paquetes ni se modificaron perfiles.

### Prueba real de Minecraft 1.21.1 Vanilla y Java 21

El [índice de versiones de Mojang](https://piston-meta.mojang.com/mc/game/version_manifest_v2.json) identificó el [descriptor de Minecraft 1.21.1](https://piston-meta.mojang.com/v1/packages/d880a18e33c5cd5b89d659ea9534e2e401e65d42/1.21.1.json). Declara Java 21 y el componente `java-runtime-delta`. El [índice de Java](https://launchermeta.mojang.com/v1/products/java-runtime/2ec0cc96c44e5a76b9c8b7c39df7210883d12871/all.json) proporcionó el paquete `21.0.13.1-1` para Windows x64. El archivo `release` instalado declara `JAVA_VERSION="21.0.13.1"`.

1. Se descargaron desde los orígenes oficiales 4.159 objetos únicos (1.022.955.211 bytes) a `artifacts/integration-test/objects/`. Se cotejaron los tamaños y los identificadores SHA-1 de Mojang, se calcularon los SHA-256 y se firmó el manifiesto local de prueba con una clave efímera.
2. El comprobador de consola ejecutó el instalador de GCraft entre las 19:00:20 y las 19:01:49 de Bolivia. Reutilizó la caché inicial, consultó los índices oficiales por HTTPS y obtuvo las bibliotecas restantes. El lector de CmlLib.Core confirmó la compatibilidad de la versión. Los 89 segundos corresponden a la instalación con caché preparada.
3. Una lectura independiente desde disco confirmó los tamaños y SHA-256 de los 4.366 archivos (1.023.451.950 bytes). Se abrió el JAR como ZIP para comprobar que contiene `net/minecraft/client/main/Main.class`. Se encontraron 0 enlaces y 0 directorios de preparación pendientes.
4. En la ventana WPF fuera de pantalla se invocó la cancelación y luego se repitió la verificación de la instalación existente hasta el 100 %. Se comprobó la actualización de archivos, bytes, porcentaje y estado de los botones.

| Contenido instalado | Archivos |
| --- | ---: |
| Cliente JAR y descriptor | 2 |
| Bibliotecas para Windows según las reglas del descriptor | 70 |
| Runtime de Java | 402 |
| Objetos de recursos, índice 17 y configuración de registro | 3.892 |

**Evidencias locales** — Bajo `artifacts/integration-test/` están `verification.json`, `installation.json`, `installation.sig`, `installation.spki` y las capturas `before.png`, `during.png` y `verified.png`. El directorio final es `Runtime/b6a04142d05a2e98ca6d3aa8848ec2f4107f53785c5940f32b45a4f66064c57a/`. El nombre corresponde al SHA-256 del manifiesto. Git excluye los artefactos y los binarios descargados.

Para repetir la comprobación desde la raíz, ejecutar `dotnet run --project tools/GCraft.InstallCheck -c Release`. La verificación de un destino existente es de solo lectura y requiere HTTPS para consultar los tres descriptores fijados.

### Resultados automatizados

| Verificación | Compilación de 8 proyectos | Core | Infrastructure | Minecraft | App | Total |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Debug, ejecución directa de los ensamblados | 0 errores, 0 advertencias | 15 | 20 | 50 | 8 | 93 correctas |
| Release, `dotnet test --solution GCraft.Launcher.slnx -c Release --no-build --no-restore` | 0 errores, 0 advertencias | 15 | 20 | 50 | 8 | 93 correctas |

En cada configuración hubo 0 fallos y 0 omisiones. Los 48 casos nuevos desde la fase 03 cubren orígenes, firmas, archivos alterados, rutas, versiones incompatibles, progreso, cancelación, fallos simulados, conservación de archivos anteriores, verificación repetida y el ViewModel. La suite automatizada usa datos sintéticos. La instalación real se realizó aparte.

**Límites de la prueba** — No se modificó `.minecraft`, no se instaló Java globalmente ni se ejecutaron Java o el cliente. La firma es local para este inventario. Para producción quedan pendientes la clave de confianza y su rotación.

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
