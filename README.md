# GCraft Launcher

Aplicación WPF en desarrollo para Windows. Al abrir GCraft aparece **Modo offline**. Escribe tu nombre y pulsa **Continuar** o Intro para abrir el panel. El launcher recuerda el último nombre local y pide confirmación en cada inicio.

Con el SDK de .NET 10 y acceso a NuGet para la primera restauración, ejecutar desde la raíz en PowerShell

```powershell
dotnet build GCraft.Launcher.slnx -c Release
dotnet test --solution GCraft.Launcher.slnx -c Release --no-build
```

## Perfiles de la fase 07.2

Ejecuta `dotnet run --project src/GCraft.App` desde la raíz. El nombre admite entre 3 y 16 letras ASCII, números o guiones bajos. **Cambiar perfil** vuelve al formulario. En `%LOCALAPPDATA%\GCraft\Config\local-profile.json` solo se guardan la versión del formato y el nombre. Si hay un problema de lectura o escritura, **Continuar sin guardar** permite usar el panel sin sobrescribir ese archivo.

Con el servidor encendido, confirma el nombre y pulsa **Jugar** en Arkeology. El catálogo firmado proporciona el destino de Arkeology, actualmente `Arkeology.aternos.me:34929`. La primera vez, si no hay instancias, GCraft crea y activa **Arkeology**. Si ya hay una activa, la conserva. Si hay varias sin selección, abre **Instancias locales** y activa la que quieras usar.

La pantalla de nombre funciona sin red y Microsoft permanece oculto. **Jugar** requiere consultar el catálogo en línea. Prepara la instalación base de Minecraft 1.21.1 y Java 21, el cargador y los mods del cliente. La primera vez puede tardar varios minutos. La preparación es cancelable.

El perfil local es exclusivo de ese destino en GCraft. El nombre no acredita la identidad del jugador ni la propiedad del juego. Usa el cliente con una licencia válida y con permiso del administrador. No uses el nombre de otra persona.

## Instalación de prueba de la fase 04

En Windows x64, abrir la aplicación desde el repositorio con `dotnet run --project src/GCraft.App`. El botón **Instalar** prepara Minecraft 1.21.1 Vanilla y Java 21 en `artifacts/integration-test/Runtime/`. La ventana muestra el progreso y permite cancelar. Si el destino ya existe, se verifican sus archivos sin reemplazarlos.

Para ejecutar la misma operación desde consola, usar `dotnet run --project tools/GCraft.InstallCheck -c Release`. Se necesita conexión HTTPS para consultar los índices de Mojang. Una instalación limpia requiere aproximadamente 1 GB de descargas. El comprobador se mantiene separado de las pruebas automatizadas para que estas funcionen sin red. Ninguna de las dos vías inicia el juego ni instala Java en el sistema.

## Instancias locales de la fase 05

En **Instancias locales**, escribe un nombre y pulsa **Crear y activar**. Para cambiar de instancia, selecciónala en la lista y pulsa **Activar**. GCraft recuerda la última selección al abrirse de nuevo.

Cada instancia de Vanilla 1.21.1 tiene su propio directorio `%LOCALAPPDATA%\GCraft\Instances\<id>\game`. La selección es local e independiente del perfil. Crear o activar una instancia no descarga ni ejecuta el juego.

## Catálogo remoto de la fase 06

La sección **Servidores** consulta automáticamente el catálogo público al confirmar el nombre. Permite actualizar, cancelar y seleccionar un servidor para consultar su dirección y versión. La selección se conserva durante las actualizaciones de la lista mientras exista el mismo identificador. No se consulta el estado de los servidores ni se inicia una conexión de juego.

### Probar el catálogo público

Desde la raíz del proyecto, ejecuta el perfil opcional que consulta [GusConZ/GCraft.Catalog](https://github.com/GusConZ/GCraft.Catalog).

```powershell
dotnet run --project src/GCraft.App -c Release --launch-profile CatalogoPrueba
```

En **Servidores** deben aparecer **Arkeology**, **Exploración Norte** y **Construcción Sur**. Selecciona el último y pulsa **Actualizar**. Comprueba que se mantiene la selección con `sur.example.org:25566` y Minecraft 1.21.1. Los dos servidores de example.org son ficticios. No hace falta instalar el juego. Si GitHub aún sirve una versión anterior, espera unos minutos y actualiza de nuevo.

El [perfil de prueba](src/GCraft.App/Properties/launchSettings.json) y el ejecutable predeterminado usan la misma clave pública del editor. Se conserva el [ejemplo de esquema 1](docs/catalog.example.json) para catálogos de consulta. El esquema 2 añade el paquete de cliente a las entradas jugables.

### Comprobar una revisión concreta

Se puede definir `GCRAFT_CATALOG_URL` para apuntar a un commit de GitHub Raw. Define también `GCRAFT_CATALOG_PUBLIC_KEY` con el valor de `PublisherKey` en [RemoteServerCatalog.cs](src/GCraft.Infrastructure/Catalog/RemoteServerCatalog.cs). La aplicación rechaza otras claves.

El editor debe proporcionar junto al JSON su firma binaria en la misma URL con el sufijo `.sig`, por ejemplo `catalog.json.sig`. GCraft verifica los bytes exactos del JSON UTF-8 con ECDSA P-256 y SHA-256. La firma usa IEEE P1363 de 64 bytes. La clave pública debe obtenerse por un canal de confianza independiente. La aplicación no necesita la clave privada.

Si falla la red y existe una copia local verificada, la muestra con un aviso. Si la firma o los datos recibidos son inválidos, conserva la lista anterior. Para verificar el flujo sin red, ejecuta las pruebas de la solución. Usan claves efímeras y respuestas HTTP simuladas.

## Conexión directa de la fase 07

En modo local, **Jugar** solo admite la entrada firmada con identificador `arkeology` y un paquete compatible. Tanto los destinos ficticios como los de caché permanecen deshabilitados para el lanzamiento. La ruta de conexión mediante catálogo conserva el requisito de firma y actualización en línea.

El flujo utiliza Minecraft 1.21.1 y Java 21. Requiere una instancia activa compatible, una instalación verificada en la sesión actual y un perfil permitido para ese destino. El catálogo no concede permisos.

Antes de iniciar el cliente se vuelven a comprobar la instalación local, la instancia y la autorización. Cuando se cumplen los requisitos, el cliente recibe el destino seleccionado mediante Quick Play. El servidor debe estar encendido. Solo el juego puede confirmar la entrada al servidor.

## Cargadores y paquetes de la fase 07.3

El [catálogo de Arkeology](https://github.com/GusConZ/GCraft.Catalog/blob/main/catalog.json) selecciona **Fabric 0.20.1** y **Fabric API 0.116.19+1.21.1**. Para un servidor Forge, el editor debe indicar `"loader": "forge"`, `"version": "52.1.20"` y proporcionar su propia lista de mods Forge. Solo se carga una plataforma por ejecución. El cliente no cambia el software ni los mods del servidor de Aternos.

Los inventarios de bibliotecas de ambos cargadores están integrados en GCraft. Las instalaciones se preparan bajo `artifacts/integration-test/Runtime/<inventario>/gcraft-loaders/`. Cada instancia usa `game/gcraft/fabric/` o `game/gcraft/forge/` como directorio de juego. Sus ajustes, mundos y capturas están separados de Vanilla y del otro cargador. El botón **Instalar** solo prepara la base. **Jugar** sincroniza también el paquete.

El manifiesto `pack.mods` incluye archivos JAR de cliente con nombre, URL HTTPS directa de Modrinth, tamaño y SHA-256. GCraft descarga solo los archivos ausentes o modificados. Si cambia el conjunto, conserva el directorio anterior en `.gcraft-backup-<id>` junto a `mods`. Los archivos añadidos a mano se conservan en ese respaldo y quedan fuera del paquete activo. El editor debe comprobar la compatibilidad, las dependencias y los permisos de cada mod.

### Actualizar la firma

Después de editar el JSON en una copia local de GCraft.Catalog, usa PowerShell 7 en Windows con el mismo usuario que firmó esta versión.

```powershell
./tools/Sign-Catalog.ps1 -Catalog artifacts/phase073/catalog/catalog.json
```

Sube el JSON y su firma juntos únicamente cuando esté autorizada su publicación. Conserva `artifacts/catalog-signing/publisher.dpapi` fuera de Git y de cualquier distribución. Está cifrado para este usuario de Windows. Si se pierde, habrá que generar otro par con `-Initialize` y distribuir la nueva clave pública en el cliente.

Consultar [AGENTS.md](AGENTS.md), el [estado del proyecto](docs/PROJECT_STATUS.md) y la [arquitectura](docs/ARCHITECTURE.md).
