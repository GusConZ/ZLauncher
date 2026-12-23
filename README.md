# ZL

Aplicación WPF en desarrollo para Windows. La primera vez, escribe tu nombre de jugador y pulsa **Continuar** o Intro. ZL guarda el perfil local y abre directamente el panel en los siguientes inicios. Usa **Salir** para volver al formulario y elegir otro nombre.

Los servidores aparecen a la derecha. Selecciona una tarjeta y pulsa **Jugar** para preparar la instancia, instalar o verificar Minecraft y Java, sincronizar el cargador y el paquete e iniciar Minecraft con el servidor seleccionado. Durante la preparación se muestra un panel con el estado y la opción de cancelar. El fondo y los colores siguen la hora local del equipo. El tema claro se usa de 06:00 a 17:59.

Con el SDK de .NET 10 y acceso a NuGet para la primera restauración, ejecutar desde la raíz en PowerShell

```powershell
dotnet build GCraft.Launcher.slnx -c Release
dotnet test --solution GCraft.Launcher.slnx -c Release --no-build
```

El ejecutable de Release es `src/GCraft.App/bin/Release/net10.0-windows/ZLauncher.exe`.

## Perfiles de la fase 07.2

Ejecuta `dotnet run --project src/GCraft.App` desde la raíz. El nombre admite entre 3 y 16 letras ASCII, números o guiones bajos. En `%LOCALAPPDATA%\.zlauncher\Config\local-profile.json` solo se guardan la versión del formato y el nombre. Si hay un problema de lectura o escritura, **Continuar sin guardar** permite usar el panel sin sobrescribir ese archivo.

Con el servidor encendido, selecciona Arkeology y pulsa **Jugar**. El catálogo firmado proporciona el destino de Arkeology, actualmente `Arkeology.aternos.me:34929`. ZL activa la instancia asociada al ID del servidor. Reutiliza la instancia antigua **Arkeology** si estaba sin asociar y es compatible. Si hace falta, crea una nueva para ese modpack y conserva las demás.

Antes de abrir Minecraft, ZL guarda el servidor elegido en el `servers.dat` local de su instancia. Si ya está guardado con la misma dirección, conserva la entrada y la hace visible si estaba oculta. Los demás servidores se conservan. Si falla la conexión directa, puedes volver a **Multijugador** y reintentar desde la lista.

La pantalla de nombre funciona sin red y Microsoft permanece oculto. **Jugar** requiere consultar el catálogo en línea. Prepara la instalación base de Minecraft 1.21.1 y Java 21, el cargador y los mods del cliente. La primera vez puede tardar varios minutos. La preparación es cancelable.

El perfil local es exclusivo de ese destino en GCraft. El nombre no acredita la identidad del jugador ni la propiedad del juego. Usa el cliente con una licencia válida y con permiso del administrador. No uses el nombre de otra persona.

## Instalación de prueba de la fase 04

En Windows x64, **Jugar** prepara también Minecraft 1.21.1 Vanilla y Java 21 en `%LOCALAPPDATA%\.zlauncher\Runtime`. Si el destino ya existe, se verifican sus archivos antes de reutilizarlos. El directorio `artifacts/integration-test/` queda para el comprobador de integración aparte.

Para ejecutar la misma operación desde consola, usar `dotnet run --project tools/GCraft.InstallCheck -c Release`. Se necesita conexión HTTPS para consultar los índices de Mojang. Una instalación limpia requiere aproximadamente 1 GB de descargas. El comprobador se mantiene separado de las pruebas automatizadas para que estas funcionen sin red. Ninguna de las dos vías inicia el juego ni instala Java en el sistema.

## Instancias locales de la fase 05

ZL prepara y activa la instancia desde **Jugar** y recuerda la selección al abrirse de nuevo.

Cada instancia tiene su propio directorio `%LOCALAPPDATA%\.zlauncher\Instances\<id>\game`. La carpeta física usa un GUID y el enlace con el modpack usa el ID del servidor en el catálogo. Los mundos, las configuraciones y los mods quedan separados. Al abrir esta versión por primera vez, ZL renombra la carpeta de datos anterior `%LOCALAPPDATA%\GCraft` a `.zlauncher` si el destino aún no existe. Si ambas carpetas existen, ZL usa `.zlauncher` y conserva `GCraft` íntegra.

## Catálogo remoto de la fase 06

La sección **Servidores** consulta automáticamente el catálogo público al entrar al panel. Permite actualizar, cancelar y seleccionar un servidor para consultar su dirección y versión. La selección se conserva durante las actualizaciones de la lista mientras exista el mismo identificador. No se consulta el estado de los servidores ni se inicia una conexión de juego.

### Probar el catálogo público

Desde la raíz del proyecto, ejecuta el perfil opcional que consulta [GusConZ/GCraft.Catalog](https://github.com/GusConZ/GCraft.Catalog).

```powershell
dotnet run --project src/GCraft.App -c Release --launch-profile CatalogoPrueba
```

En **Servidores** debe aparecer **Arkeology** con Minecraft 1.21.1 y Fabric. Pulsa **Actualizar** para comprobar que se mantiene seleccionado. ZL oculta los destinos de ejemplo del catálogo. Si GitHub aún sirve una versión anterior, espera unos minutos y actualiza de nuevo.

El [perfil de prueba](src/GCraft.App/Properties/launchSettings.json) y el ejecutable predeterminado usan la misma clave pública del editor. Se conserva el [ejemplo de esquema 1](docs/catalog.example.json) para catálogos de consulta. El esquema 2 añade el paquete de cliente a las entradas jugables.

### Comprobar una revisión concreta

Se puede definir `GCRAFT_CATALOG_URL` para apuntar a un commit de GitHub Raw. Define también `GCRAFT_CATALOG_PUBLIC_KEY` con el valor de `PublisherKey` en [RemoteServerCatalog.cs](src/GCraft.Infrastructure/Catalog/RemoteServerCatalog.cs). La aplicación rechaza otras claves.

El editor debe proporcionar junto al JSON su firma binaria en la misma URL con el sufijo `.sig`, por ejemplo `catalog.json.sig`. GCraft verifica los bytes exactos del JSON UTF-8 con ECDSA P-256 y SHA-256. La firma usa IEEE P1363 de 64 bytes. La clave pública debe obtenerse por un canal de confianza independiente. La aplicación no necesita la clave privada.

Si falla la red y existe una copia local verificada, la muestra con un aviso. Si la firma o los datos recibidos son inválidos, conserva la lista anterior. Para verificar el flujo sin red, ejecuta las pruebas de la solución. Usan claves efímeras y respuestas HTTP simuladas.

## Conexión directa de la fase 07

En modo local, **Jugar** admite entradas con un paquete compatible y `"allowLocalProfiles": true` en el catálogo firmado. El administrador debe haber autorizado ese modo en el servidor. Arkeology conserva su autorización si el campo se omite en un catálogo anterior. Para revocarla, publica `"allowLocalProfiles": false`. El inicio requiere un catálogo verificado en línea y una instancia propia por servidor y versión de Minecraft.

El flujo utiliza Minecraft 1.21.1 y Java 21. Requiere una instancia activa compatible, una instalación verificada en la sesión actual y un perfil permitido para ese destino. El catálogo no concede permisos.

Antes de iniciar el cliente se vuelven a comprobar la instalación local, la instancia y la autorización. Cuando se cumplen los requisitos, el cliente recibe el destino seleccionado mediante Quick Play. El servidor debe estar encendido. Solo el juego puede confirmar la entrada al servidor.

## Cargadores y paquetes de la fase 07.3

El [catálogo de Arkeology](https://github.com/GusConZ/GCraft.Catalog/blob/main/catalog.json) selecciona **Fabric 0.20.1** y **Fabric API 0.116.19+1.21.1**. Para un servidor Forge, el editor debe indicar `"loader": "forge"`, `"version": "52.1.20"` y proporcionar su propia lista de mods Forge. Solo se carga una plataforma por ejecución. El cliente no cambia el software ni los mods del servidor de Aternos.

Los inventarios de bibliotecas de ambos cargadores están integrados en ZL. Los cargadores se preparan bajo `%LOCALAPPDATA%\.zlauncher\Runtime\<inventario>\gcraft-loaders\`. Cada instancia usa `game/gcraft/fabric/` o `game/gcraft/forge/` como directorio de juego. Sus ajustes, mundos y capturas quedan separados del otro cargador y de otros modpacks. **Jugar** sincroniza el paquete.

El manifiesto `pack.mods` incluye archivos JAR de cliente con nombre, URL HTTPS directa de Modrinth, tamaño y SHA-256. GCraft descarga solo los archivos ausentes o modificados. Si cambia el conjunto, conserva el directorio anterior en `.gcraft-backup-<id>` junto a `mods`. Los archivos añadidos a mano se conservan en ese respaldo y quedan fuera del paquete activo. El editor debe comprobar la compatibilidad, las dependencias y los permisos de cada mod.

### Publicar Arkeology desde una instancia de pruebas

Con **PublicarModpack.exe** para Windows x64 se puede preparar y publicar sin abrir PowerShell. Copia el EXE en la carpeta `minecraft` de la instancia y ábrelo con doble clic. También puedes seleccionar la carpeta desde la ventana.

1. Elige Arkeology u otro servidor del catálogo. Para agregar uno, indica su ID, nombre, dirección, Minecraft y cargador. Los perfiles externos deben estar publicados y firmados. Activa los perfiles locales solo si el servidor los autoriza.
2. La primera vez, selecciona la clave existente `artifacts/catalog-signing/publisher.dpapi` usando la misma cuenta de Windows que la creó. El EXE usa Git y la sesión existente de GitHub CLI, instalada en el equipo con permisos de escritura en `GusConZ/GCraft.Catalog`.
3. Edita `.zlauncherignore` y, si quieres cambiar el icono del servidor, coloca `icon.png` en la raíz. Se admite PNG de hasta 512 × 512 píxeles y 256 KiB. El icono ausente o excluido deja el que ya está publicado.
4. Pulsa **Preparar** y revisa la vista previa. La primera preparación guarda el servidor existente en esa instancia. Para un servidor nuevo, el destino se guarda cuando se publica. **Publicar** sube los archivos nuevos o modificados y actualiza el catálogo firmado. En ZL, pulsa **Actualizar** para ver el resultado.

El script sigue disponible para preparar perfiles externos locales y para usar el publicador desde línea de comandos.

`tools/Publish-Arkeology.ps1` genera el catálogo firmado para distribuir el modpack desde GitHub Releases. El destino predeterminado es Arkeology. Para preparar otro servidor, agrégalo primero a la copia firmada del catálogo con un `id` único, la dirección de su servidor y su `pack`. Selecciónalo con `-ServerId`; usa `-AllowLocalProfiles` solo si administras u operas con autorización ese modo en el servidor. El script usa el ID del servidor en la etiqueta de cada Release y conserva las demás entradas.

```powershell
.\tools\Publish-Arkeology.ps1 -Instance $instancia -ServerId 'otro-servidor' -AllowLocalProfiles `
    -CatalogDirectory 'D:\ruta\GCraft.Catalog'
```

El catálogo indica `minecraftVersion`, `pack.loader` y `pack.version` (la versión del cargador). Para Vanilla, `pack.loader` vale `vanilla` y `pack.version` es `null`. ZL admite los siguientes perfiles verificados para Windows x64.

| Minecraft | Perfil |
| --- | --- |
| 1.21 | Vanilla |
| 1.21.1 | Vanilla, Fabric 0.20.1, Forge 52.1.20 y NeoForge 21.1.209 |

### Perfiles firmados para Minecraft 1.21.1, 1.21.11 y 26.2

Estos perfiles se preparan fuera del ejecutable. El catálogo apunta a un perfil firmado de instalación y, para un modpack modificado, a otro del cargador. El nombre de cada archivo de perfil es su SHA-256. ZL valida la firma del editor, la huella y la coincidencia de Minecraft, Java y cargador antes de descargar los componentes.

| Minecraft | Java | Perfiles iniciales |
| --- | --- | --- |
| 1.21.1 | 21 | Vanilla, Fabric 0.20.1, Forge 52.1.20 y NeoForge 21.1.209 |
| 1.21.11 | 21 | Vanilla, Fabric 0.20.1, Forge 61.2.1 y NeoForge 21.11.48 |
| 26.2 | 25 | Vanilla, Fabric 0.20.1, Forge 65.1.0 y NeoForge 26.2.0.95 |

Los pares `.json` y `.json.sig` de 1.21.11 y 26.2 están en `artifacts/remote-runtime-profiles/profiles/`. El archivo local `profiles-index.json` contiene sus URL y las versiones de cargador. Para generar un par nuevo a partir de un inventario verificado, usa `tools/Sign-RuntimeProfile.ps1 -Profile ruta.json` con la cuenta de Windows que posee la clave del catálogo.

Los perfiles iniciales de **1.21.1** están preparados localmente en `artifacts/runtime-1.21.1/profiles/`, con su propio `profiles-index.json`. Para seleccionar uno, indica su URL de instalación y, para Fabric, Forge o NeoForge, la URL del cargador y su versión. Una entrada de 1.21.1 que ya usa perfiles firmados conserva esa selección al publicar cambios de contenido sin otros parámetros. Las entradas antiguas conservan los perfiles integrados.

Para probar un cambio de perfil, pasa al script las URL del índice y la carpeta local con los pares firmados. Este ejemplo prepara una vista previa del catálogo de Arkeology para 26.2 con NeoForge. La instancia de origen y el servidor deben usar la misma combinación antes de publicar.

```powershell
$dir = '.\artifacts\remote-runtime-profiles'
$perfiles = Get-Content -LiteralPath "$dir\profiles-index.json" -Raw | ConvertFrom-Json
$perfil = $perfiles.'26.2'
.\tools\Publish-Arkeology.ps1 -Instance $instancia -CatalogDirectory 'D:\ruta\GCraft.Catalog' `
    -MinecraftVersion '26.2' -Loader neoforge -LoaderVersion $perfil.loaders.neoforge.version `
    -InstallationProfileUrl $perfil.installation -LoaderProfileUrl $perfil.loaders.neoforge.url `
    -ProfilesDirectory "$dir\profiles"
```

Para Vanilla, usa `-Loader vanilla` y pasa solo la URL de instalación. Al publicar con `-Publish` en lugar de `-CatalogDirectory`, el script incluye los pares firmados referenciados en el mismo commit que el catálogo. Para actualizar o cambiar de cargador, selecciona otro perfil verificado. Los perfiles integrados de 1.21 y 1.21.1 siguen disponibles y el script conserva la selección vigente si se ejecuta sin parámetros de versiones.

El script conserva el perfil publicado de Arkeology por defecto. Para cambiarlo, agrega `-MinecraftVersion 1.21.1 -Loader neoforge -LoaderVersion 21.1.209` a la vista previa. También puedes usar `-ReadRuntime` para importar los componentes del `mmc-pack.json` de una instancia Prism o ElyPrism. Los perfiles sin inventario verificado se rechazan antes de firmar. Si el catálogo cambia de versión de Minecraft, ZL crea o reutiliza una instancia de esa versión y conserva la anterior.

Desde la raíz de GCraft.Launcher, abre PowerShell 7 con el mismo usuario de Windows que dispone de la clave de firma del catálogo. Apunta `-Instance` a la carpeta `minecraft` completa. El recorrido lee `.zlauncherignore` en esa misma carpeta. También puedes señalar un archivo de exclusiones externo mediante `-IgnoreFile`.

```gitignore
/.fabric/
/coremods/
/data/
/downloads/
/logs/
/saves/
/screenshots/
/server-resource-packs/
/texturepacks/
/icon.png
/servers.dat
**/.index/
**/*.pw.toml
```

Usa una regla por línea. Una barra inicial indica la raíz de `minecraft`; una barra final indica un directorio. `*` y `?` operan dentro de un segmento y `**/` puede coincidir con varios niveles. Las líneas vacías y las que empiezan por `#` se saltan. Si quedan archivos de tipos o ubicaciones que ZL no puede instalar, el script muestra sus rutas y detiene la preparación.

Para preparar sin publicar, indica una copia del catálogo vigente que incluya `catalog.json` y `catalog.json.sig`.

```powershell
$instance = 'C:\ruta\.sklauncher\instances\mimodpack'
.\tools\Publish-Arkeology.ps1 -Instance $instance -CatalogDirectory 'D:\ruta\GCraft.Catalog'
```

Los JAR en el primer nivel de `mods` y los ZIP de `resourcepacks` y `shaderpacks` se descargan individualmente. El script agrupa los demás archivos admitidos por carpeta en ZIP de distribución y prepara otro ZIP para los archivos de la raíz, como `options.txt` o `TrashSlotSaveState.json`. Los ZIP conservan las rutas y pueden dividirse si crecen. ZL comprueba el ZIP contra el SHA-256 del catálogo firmado y lo extrae antes de aplicar cambios. El sincronizador aplica `options.txt` completo cuando publicas una versión distinta. Para retirar un archivo, agrégalo a las exclusiones o retíralo de la carpeta de pruebas. Publica solo archivos cuya licencia permita redistribuirlos. `-Include` sigue disponible como selección manual alternativa y se usa por separado del recorrido con exclusiones.

La preparación deja el catálogo firmado y los binarios nuevos o modificados en `artifacts/arkeology-publication/`. La salida enumera cada grupo de archivos empaquetado. Los ZIP y archivos individuales con el mismo hash conservan su enlace anterior. Si solo cambias una configuración, se publica la parte del ZIP que la contiene. ZL retira de la instancia los extras que instaló y siguen intactos, con respaldo. Conserva las configuraciones editadas y los archivos añadidos localmente.

Cada ZIP cuenta como una descarga. Un modpack de Releases admite hasta 512 descargas, 256 MiB por archivo descargado y 2 GiB de descargas en total. Los ZIP admiten en conjunto hasta 8192 entradas y 2 GiB extraídos, con un máximo de 256 MiB por archivo extraído. Las rutas de instalación, cachés del launcher, mundos y datos personales se excluyen. El lanzador rechaza rutas fuera de la instancia, enlaces y extensiones ejecutables dentro de los ZIP.

Cuando quieras publicar, instala GitHub CLI e inicia sesión con una cuenta con permiso de escritura en `GusConZ/GCraft.Catalog`. Git debe poder autenticar por HTTPS y tener configurado el nombre y correo del autor. Ejecuta el siguiente comando con la misma selección revisada.

```powershell
.\tools\Publish-Arkeology.ps1 -Instance $instance -Publish
```

`-Publish` obtiene `main` en una copia separada, prepara y firma de nuevo contra ese catálogo, publica los archivos nuevos o modificados en una Release con etiqueta propia y sube el catálogo y su firma en un mismo commit. El push es normal. Si `main` cambió durante el proceso y Git rechaza el push, el catálogo vigente sigue intacto. Las Releases anteriores deben conservarse mientras el catálogo enlace archivos de ellas. La instancia de pruebas se usa como origen de solo lectura.

### Configuraciones por modpack

En `GusConZ/GCraft.Catalog`, guarda las configuraciones en `modpacks/<id-del-servidor>/configs/`. El nombre de la carpeta debe coincidir con el `id` de la entrada del catálogo. Arkeology usa `modpacks/arkeology/configs/`. Incluye cada archivo en `pack.configs` con los campos `file`, `url`, `size` en bytes y `sha256`. Por ejemplo, para `client.toml` de Arkeology, la URL sigue el patrón `https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/modpacks/arkeology/configs/client.toml`. Puedes usar el SHA del commit en lugar de `main` para fijar el contenido exacto.

El cliente guarda estas configuraciones en `config/` dentro de la instancia. La ruta anterior `configs/` en la raíz sigue admitida para catálogos existentes. **Jugar** vuelve a consultar y verificar el catálogo antes de sincronizar el paquete. Si el servidor seleccionado desaparece o solo se puede consultar la caché, ZL avisa y detiene el inicio.

### Paquetes de recursos desde GitHub

Un ZIP del repositorio `GusConZ/GCraft.Catalog` puede declararse en `pack.resourcePacks` si está en `modpacks/<id-del-servidor>/resourcepacks/`. Para Arkeology, usa `modpacks/arkeology/resourcepacks/`. La entrada incluye `file`, `url` directa de GitHub Raw, `size` y `sha256`. Conviene fijar la URL al commit que contiene el ZIP. ZL copia el ZIP a `resourcepacks/` de la instancia. El jugador puede activarlo desde Minecraft.

### Actualizar la firma

Después de editar el JSON en una copia local de GCraft.Catalog, usa PowerShell 7 en Windows con el mismo usuario que firmó esta versión.

```powershell
./tools/Sign-Catalog.ps1 -Catalog artifacts/phase073/catalog/catalog.json
```

Sube el JSON y su firma juntos únicamente cuando esté autorizada su publicación. Conserva `artifacts/catalog-signing/publisher.dpapi` fuera de Git y de cualquier distribución. Está cifrado para este usuario de Windows. Si se pierde, habrá que generar otro par con `-Initialize` y distribuir la nueva clave pública en el cliente.

## Instalador y actualizaciones locales de la Fase 12

`dotnet tool restore` restaura el empaquetador local `vpk` 1.2.161. Desde la raíz, PowerShell 7 puede preparar una versión de prueba con una clave efímera.

```powershell
$key = [Security.Cryptography.ECDsa]::Create([Security.Cryptography.ECCurve+NamedCurves]::nistP256)
try {
    ./tools/Pack-ZLauncher.ps1 -Version 0.12.0 -SigningKey $key
    Copy-Item -LiteralPath artifacts/velopack/releases/ZLauncher-win-x64-Portable.zip -Destination artifacts/velopack/portable-0.12.0.zip
    ./tools/Pack-ZLauncher.ps1 -Version 0.12.1 -SigningKey $key
} finally { $key.Dispose() }
```

El directorio `artifacts/velopack/releases/` incluye el instalador x64 de última versión, el paquete completo `.nupkg` y el índice firmado `releases.win-x64.json` con su archivo `.sig`. Los binarios incluyen el runtime de .NET. La firma del índice protege el SHA-256 de cada actualización. El instalador de prueba no lleva firma Authenticode.

Para probar desde la primera versión, extrae su paquete portátil en una carpeta aparte. Define `ZL_UPDATE_FEED` con la ruta absoluta a `artifacts/velopack/releases/` y abre la copia portátil desde ese proceso. ZL comprueba la firma con la clave pública incluida al empaquetar, prepara la versión nueva y reinicia. **Omitir** deja abrir la versión instalada. Release desde `bin` es una compilación de desarrollo. Los datos de juego se mantienen en `%LOCALAPPDATA%\.zlauncher`.

## GitHub Actions y Releases

El workflow de publicación empaqueta una etiqueta `vX.Y.Z`, fija el repositorio de actualizaciones en esos binarios y crea un borrador en GitHub Releases. Después de publicar el borrador como última versión estable, las copias instaladas pueden buscar actualizaciones en ese repositorio. La configuración del entorno, la firma y la revisión del borrador se describen en la [guía de releases](.github/workflows/README.md).

Consultar [AGENTS.md](AGENTS.md), el [estado del proyecto](docs/PROJECT_STATUS.md) y la [arquitectura](docs/ARCHITECTURE.md).
