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

## Catálogo remoto de la fase 06

La sección **Servidores** carga el catálogo al abrir la aplicación si se configuraron la URL y la clave pública. Permite actualizar, cancelar y seleccionar un servidor para consultar su dirección y versión. La selección se conserva durante las actualizaciones de la lista mientras exista el mismo identificador. No se consulta el estado de los servidores ni se inicia una conexión de juego.

### Probar el catálogo público

Desde la raíz del proyecto, ejecuta el perfil opcional que consulta [GusConZ/GCraft.Catalog](https://github.com/GusConZ/GCraft.Catalog).

```powershell
dotnet run --project src/GCraft.App -c Release --launch-profile CatalogoPrueba
```

En **Servidores** deben aparecer **Exploración Norte** y **Construcción Sur**. Selecciona el segundo y pulsa **Actualizar**. Comprueba que se mantiene la selección con `sur.example.org:25566` y Minecraft 1.21.1. Ambos servidores son ficticios. No hace falta instalar el juego. Si GitHub aún sirve una versión anterior, espera unos minutos y actualiza de nuevo.

El [perfil de prueba](src/GCraft.App/Properties/launchSettings.json) proporciona la URL de `main` y la clave pública de prueba solo al proceso que se inicia. El perfil predeterminado no define estas variables. La clave de prueba se generó para estas dos versiones. Para firmar nuevas versiones se necesitará otro par de claves y actualizar la clave pública de confianza del cliente.

### Configurar otro catálogo

El repositorio incluye un [ejemplo de esquema 1](docs/catalog.example.json). Para consultar otro catálogo, configura las variables en la sesión de PowerShell desde la que arranques GCraft. Sustituye los valores de ejemplo por los de un editor de confianza.

```powershell
$env:GCRAFT_CATALOG_URL = 'https://raw.githubusercontent.com/ORGANIZACION/REPOSITORIO/REFERENCIA/catalog.json'
$env:GCRAFT_CATALOG_PUBLIC_KEY = 'CLAVE_PUBLICA_SPKI_DER_EN_BASE64'
dotnet run --project src/GCraft.App
```

El editor debe proporcionar junto al JSON su firma binaria en la misma URL con el sufijo `.sig`, por ejemplo `catalog.json.sig`. GCraft verifica los bytes exactos del JSON UTF-8 con ECDSA P-256 y SHA-256. La firma usa IEEE P1363 de 64 bytes. La clave pública debe obtenerse por un canal de confianza independiente. La aplicación no necesita la clave privada.

Sin configuración, GCraft omite la consulta. Si falla la red y existe una copia local verificada, la muestra con un aviso. Si la firma o los datos recibidos son inválidos, conserva la lista anterior. Para verificar el flujo sin red, ejecuta las pruebas de la solución. Usan claves efímeras y respuestas HTTP simuladas.

Consultar [AGENTS.md](AGENTS.md), el [estado del proyecto](docs/PROJECT_STATUS.md) y la [arquitectura](docs/ARCHITECTURE.md).
