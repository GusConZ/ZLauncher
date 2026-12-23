# Decisiones

## Inicio asistido de servidores Aternos

**Jugar** usa una consulta nueva sobre la entrada del catálogo verificado. Una consulta inconclusa ofrece **Reintentar**. Un resultado de desconexión para un host de Aternos ofrece **Encender servidor**, que abre el panel oficial para que una persona con permiso de inicio pulse **Iniciar**. La espera es cancelable y requiere dos respuestas consecutivas en línea. ZL verifica de nuevo la autorización y el destino del catálogo antes de seguir con el lanzamiento.

La ventana usa WebView2 y permite guardar por usuario la preferencia de abrir el navegador predeterminado. El perfil web queda en los datos locales de ZL y las credenciales se gestionan en el navegador. La vista integrada restringe la navegación principal a HTTPS en Aternos y permite salir al navegador del sistema desde el diálogo.

**Omitir y jugar** aparece en el panel principal cuando hay un servidor seleccionado y Minecraft está cerrado y sin preparar. La opción sigue visible al cancelar la espera de Aternos. Reutiliza la validación del catálogo, la autorización del perfil y la preparación de la instancia seleccionada. Guarda el servidor en Multijugador y abre el menú de Minecraft sin solicitar conexión automática. La vista integrada comunica una preferencia de color oscuro a Aternos.

## Estado de los servidores

Después de validar el catálogo, ZL consulta en segundo plano el estado de Minecraft Java en el host y puerto publicados. Usa el protocolo de la versión del catálogo cuando la reconoce. Al cargar la lista y al pulsar **Actualizar**, realiza hasta tres intentos por servidor, con una pausa de 350 ms entre intentos fallidos. La consulta es informativa y queda separada de la acción **Jugar**. La tarjeta muestra tres puntos animados mientras espera. Una respuesta válida puede incluir los jugadores y plazas, una respuesta de apagado o una conexión rechazada se muestra como «Desconectado» y, si se agotan los intentos, aparece «Sin respuesta».

## Actualización automática al abrir ZL

A partir de 0.15.2, ZL consulta las actualizaciones en segundo plano mientras abre el launcher. Solo abre la ventana de progreso si encuentra una versión superior en el índice firmado. El texto de la ventana es «Descargando actualización…». Espera a que finalicen las operaciones del launcher y a que Minecraft se cierre antes de mostrar la ventana e iniciar la descarga. La consulta y la descarga tienen plazos independientes de la espera, y el paquete se verifica antes de que Velopack reinicie ZL.

Los estados de preparación del juego muestran el porcentaje de la etapa actual. La descarga usa bytes cuando conoce su total y la verificación usa el número de archivos. Las etapas sin total conservan la barra animada.

## Publicador gráfico de modpacks

`PublicarModpack.exe` usa la carpeta donde se ejecuta o la instancia que seleccione el editor. Guarda el ID del servidor en `.zlauncher-publisher.json` dentro de esa carpeta. Omite ese archivo, el propio ejecutable y las rutas de `.zlauncherignore`. `icon.png` se prepara para el índice firmado de iconos como recurso del servidor.

La vista previa crea ZIP deterministas y comprueba el catálogo firmado. Los archivos iguales reutilizan sus URL en Releases. El EXE usa Git y GitHub CLI ya autenticado, y firma con la clave DPAPI existente sin exportarla. Solo la acción **Publicar** crea la Release y sube el commit. Antes de subirlo, comprueba que la rama remota siga en la revisión usada en la vista previa.

**Quitar servidor** prepara la retirada en staging, muestra el nombre y el ID, y avisa si se quita la última tarjeta visible. Firma el catálogo y actualiza el índice firmado cuando el servidor tiene icono. **Publicar** pide confirmación para la retirada y usa el mismo control de revisión remota. Se conservan los archivos de Releases, la imagen del icono y las instancias locales.

## Iconos de servidores

ZL consulta `server-icons.json` y `server-icons.json.sig` junto al catálogo al cargar o pulsar **Actualizar**. El índice opcional usa la misma clave pública que el catálogo. `catalog.json` conserva su formato para las versiones anteriores del launcher.

Cada clave de `icons` corresponde al ID de un servidor. La entrada declara `url`, `size` en bytes y `sha256`. Los PNG y JPG se alojan en `servers/<id>/icon.png` o `servers/<id>/icon.jpg` de `GCraft.Catalog`. ZL verifica la firma del índice, la ruta, el tamaño y el hash, y admite imágenes de hasta 256 KiB y 512 × 512 píxeles. La tarjeta sigue disponible si falta la imagen.

## Perfiles locales y Releases por servidor

El catálogo firmado habilita el modo local por servidor con `allowLocalProfiles`. La sesión local exige la entrada exacta del catálogo verificado en línea. Arkeology conserva la autorización de catálogos anteriores cuando el campo está ausente. Un valor explícito `false` revoca la autorización.

Las Releases usan etiquetas `<id-del-servidor>-<id-de-publicación>`. Las URL firmadas deben pertenecer al mismo servidor, a la categoría y al SHA-256 declarados. El publicador selecciona la entrada mediante `-ServerId`. Las instancias siguen identificándose por servidor y versión.

## Perfiles externos firmados para Minecraft 1.21.1, 1.21.11 y 26.2

Minecraft 1.21.1 también admite perfiles externos firmados de instalación y cargador. El catálogo puede seleccionar la versión compatible de Fabric, Forge o NeoForge mediante el perfil firmado correspondiente. Se mantiene el flujo integrado cuando la entrada de 1.21.1 carece de referencias externas.

El catálogo contiene referencias por SHA-256 a la instalación y al cargador. Los perfiles se firman con el ancla del catálogo y se sirven como archivos de contenido fijo en `profiles/` del repositorio permitido. Se conservan los inventarios integrados para los perfiles anteriores. Una versión nueva del cargador puede distribuirse con su propio perfil si usa una receta soportada.

ZL permite los orígenes oficiales de objetos y bibliotecas. Las recetas de Forge y NeoForge fijan los argumentos del instalador offline y exigen las huellas de sus salidas. El perfil de arranque solo admite clases, rutas de módulos y parámetros propios de cada cargador. El directorio de bibliotecas del cargador externo se identifica por la huella de su perfil.

## Perfiles de ejecución seleccionados desde el catálogo

El catálogo selecciona una combinación de Minecraft y cargador mediante identificadores. Los perfiles admitidos tienen inventarios SHA-256 integrados. El catálogo no proporciona URL de instaladores, argumentos JVM ni clases de arranque. Vanilla 1.21.1 mantiene su inventario firmado original. Vanilla 1.21 reutiliza los hashes comunes y añade el inventario de objetos que cambian. Forge y NeoForge usan instaladores oficiales fijados por SHA-256 en staging. Las instancias se vinculan al servidor y a la versión de Minecraft.

## ZIP de distribución para modpacks

Los catálogos de Releases pueden declarar `pack.bundles`. Cada entrada fija el origen, tamaño y SHA-256 del ZIP. El publicador genera archivos estables por grupo, con rutas relativas a la instancia y marcas de tiempo fijas para reutilizar el enlace si el contenido sigue igual. Los JAR de mods y los ZIP de recursos o shaders se conservan como archivos individuales.

El sincronizador verifica y extrae en staging, y lleva los archivos extraídos al mismo proceso de respaldo y aplicación que usa para los extras individuales. El número de entradas extraídas tiene su propio límite, separado de los archivos que identifica el catálogo.

## Fase 13 · Compilación continua y borradores de Release

- CI compila y prueba en Windows con .NET 10.0.403. El empaquetado de releases solo se inicia manualmente desde etiquetas estables sobre la rama predeterminada y usa un entorno de firma. Un trabajo separado obtiene los entregables y crea el borrador con permiso de escritura. La publicación del borrador es manual.
- Las compilaciones de release fijan el repositorio de GitHub y la clave pública P-256 del editor. ZL accede al índice y al paquete por HTTPS, con redirecciones limitadas al repositorio de origen y a los dominios de archivos de GitHub. Se mantienen la firma del índice y el SHA-256 del paquete antes de aplicar. La fuente local de la Fase 12 sigue disponible en paquetes que se preparen sin repositorio fijado.

## Fase 12 · Instalador y fuente local de actualizaciones

- Se fija Velopack y `vpk` 1.2.161. Velopack se usa en Infrastructure para el intercambio de versiones y el arranque WPF llama a sus hooks antes de crear la aplicación. Los paquetes de prueba son autocontenidos para Windows x64, con ID `ZLauncher` y canal `win-x64`.
- Al arrancar una copia gestionada por Velopack con fuente local y clave pública configuradas, ZL consulta el índice antes de abrir el panel. El usuario puede omitir la comprobación. El chequeo tiene un límite de dos minutos. Un error conserva la versión instalada.
- La clave pública P-256 se fija al compilar el paquete y es independiente de la del catálogo. Se verifica el índice y el SHA-256 de los paquetes completos, también si el archivo ya estaba preparado. Se desactiva la aplicación automática de paquetes pendientes al iniciar Velopack. Los deltas y los descensos de versión quedan fuera de este canal.
- La fuente de prueba es una carpeta local elegida mediante `ZL_UPDATE_FEED`. Los instaladores de prueba no llevan firma Authenticode. El origen público, la aprobación de publicaciones y el proceso de firma de producción quedan para su configuración antes de distribuir.

## Fase 11 · Acceso desde Jugar y tema horario

**Jugar** reúne la selección de instancia y la preparación del juego para el servidor autorizado. Se conserva la instancia activa. Si falta, se activa la instancia del servidor por nombre o la única compatible. Cuando no hay una elección clara, se crea una instancia nueva para el servidor. Se preservan las demás instancias y sus archivos. El ejecutable conserva el almacenamiento de integración dentro del repositorio y usa `%LOCALAPPDATA%\GCraft\Runtime` al ejecutarse fuera.

La vista cambia entre tema claro y oscuro con el reloj local de Windows. Se usa el tema claro desde las 06:00 hasta las 17:59 y el oscuro el resto del día. La ventana comprueba el horario cada minuto. Los fondos aportados por el administrador se incluyen como recursos WPF.

## Fase 11 · Reutilización del perfil local

El inicio abre el panel con el perfil offline guardado y carga el catálogo y las instancias. El formulario se muestra cuando falta un perfil válido o cuando el usuario pulsa **Cambiar perfil**. Se conserva el formato de almacenamiento y se aplica la misma política de acceso al juego después de recuperar el perfil.

## Decisiones iniciales
- Aceptado: launcher propio sobre CmlLib.Core, C# y WPF, GitHub como infraestructura inicial.
- Se mantienen como propuestas Velopack y los repositorios separados.
- Provisional: nombre GCraft, Windows x64, rutas y esquema JSON v1.
- Pendiente: versiones exactas, licencia del código propio, política de autenticación, firma de manifiestos, límites de descargas y compatibilidad de servidores.

## 2026-12-15 · Fase 01

- Se adoptan .NET 10, C# con referencias anulables, MVVM y cuatro proyectos de producción en una solución `.slnx`. Solo App usa WPF y `net10.0-windows`. Las bibliotecas y pruebas usan `net10.0`.
- La vista inicial usa enlaces WPF a propiedades de solo lectura. Por ahora no se necesita un paquete MVVM ni un contenedor de servicios.
- Se adoptan xUnit v3 y Microsoft.Testing.Platform para los dos proyectos de pruebas. El paquete directo [xunit.v3.mtp-v2 4.0.4](https://www.nuget.org/packages/xunit.v3.mtp-v2/4.0.4) se declara en `tests/Directory.Build.props`. La plantilla local incluye [xUnit 2.9.3](https://www.nuget.org/packages/xunit), que NuGet marca como obsoleto. El [ejecutor nativo de xUnit](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform) permite prescindir del adaptador VSTest.
- Las versiones definitivas de CmlLib.Core y Velopack se decidirán en las fases 02 y 12, respectivamente, tras comprobar la integración correspondiente.

## 2026-12-15 · Fase 02

- Se adopta [CmlLib.Core 4.1.0](https://www.nuget.org/packages/CmlLib.Core/4.1.0) como referencia directa solo en GCraft.Minecraft. NuGet selecciona el ensamblado `net8.0` para `net10.0`. Se verificó su uso con descriptores de versión en memoria.
- La primera operación del adaptador es la lectura de metadatos de una versión individual. Core define `IMinecraftVersionReader` y `MinecraftVersionInfo`. El consumidor aporta el flujo y conserva su propiedad. Esto permite probar la integración sin acceder a directorios personales ni a la red.
- Se limita cada descriptor a 2 MiB para acotar el uso de memoria. Es una decisión local del lector, revisable con datos reales. La ausencia de un requisito de Java se representa con `null`. La instalación, la resolución de herencia y el uso de perfiles quedan fuera de esta fase.

## 2026-12-15 · Fase 03

- Se separa la preferencia de nombre de la autorización del entorno. El nombre conserva mayúsculas y minúsculas. Como regla provisional de GCraft se admiten de 3 a 16 caracteres entre letras ASCII, dígitos y guion bajo. No se recortan ni sustituyen caracteres.
- Core crea un `LocalProfile` únicamente si la política `ILocalProfilePolicy` permite ese nombre en el entorno actual. La aplicación deniega el uso por defecto hasta definir una fuente de autorización de confianza. Las pruebas simulan permisos y revocaciones. El perfil no acredita una licencia ni identifica al titular de una cuenta.
- Infrastructure guarda solo `version` y `name` en `%LOCALAPPDATA%\GCraft\Config\local-profile.json`. El esquema 1 limita el JSON a 1 KiB y rechaza campos adicionales o duplicados. Se escribe un archivo temporal en el mismo directorio y luego se renombra. Se conserva cualquier configuración incompatible para su revisión.

## 2026-12-15 · Fase 04

- El primer instalador admite Java y Minecraft para Windows x64 a partir de una lista de archivos firmada. La lista es un formato provisional de GCraft. El descriptor de versión de Minecraft se verifica por separado con el lector de la fase 02. El instalador no ejecuta los archivos recibidos.
- El instalador recibe la clave pública de confianza desde fuera del manifiesto. Se propone ECDSA P-256 con SHA-256, clave pública en formato SPKI DER y firma separada de 64 bytes en formato IEEE P1363 sobre los bytes exactos del JSON. Las claves de prueba son efímeras. Quedan pendientes la gestión y rotación de claves de producción y la generación de manifiestos reales.
- Se admiten hasta 16 MiB de manifiesto, 20 000 archivos, 512 MiB por archivo y 4 GiB en total. Son límites provisionales para esta entrega. Las descargas se realizan de una en una, con 15 segundos para conectar, 30 segundos para recibir las cabeceras y 5 minutos por archivo.
- Para evitar mezclar instalaciones parciales con archivos ya verificados, se prepara el árbol de CmlLib bajo `Runtime/.stage-<id>` y se renombra a `Runtime/<sha256-del-manifiesto>` al finalizar. Cada instalación conserva sus bibliotecas y recursos dentro de ese árbol. Un destino existente se conserva. El instalador genérico avisa del conflicto y el de Vanilla 1.21.1 solicita una verificación de solo lectura. Compartir archivos o reparar instalaciones queda pendiente.

### Integración con Mojang para la prueba real

- La ventana y el comprobador de consola buscan el repositorio desde la ubicación de sus ensamblados. La prueba se limita a `artifacts/integration-test/`. Los perfiles permanecen independientes de la instalación.
- Se eligieron las revisiones de Minecraft 1.21.1, recursos 17 y Java 21 para Windows x64 a partir de los índices oficiales. El identificador SHA-1 de Mojang permite localizar los objetos en la caché. GCraft contrasta cada tamaño y SHA-256 con el manifiesto firmado, incluso cuando lee desde la caché.
- La firma se generó localmente con una clave efímera para esta entrega de prueba. Solo se incorpora la clave pública y la firma del inventario. La firma expresa la selección de archivos de esta prueba y no debe atribuirse a Mojang. Antes de distribuir el launcher sigue pendiente establecer la identidad del editor y la rotación de claves.

## 2026-12-15 · Fase 05

- Cada instancia local tiene un GUID generado por GCraft. La carpeta usa los 32 dígitos hexadecimales del identificador. El nombre visible admite de 1 a 48 caracteres, letras, números, espacios interiores y guiones. Se exige al menos una letra o un número. No se permiten nombres duplicados al comparar sin distinguir mayúsculas.
- `Instances/<id>/instance.json` guarda el esquema 1, el identificador, el nombre y la versión de Minecraft. La selección se guarda por separado en `Instances/active.json`. Ningún archivo de configuración aporta rutas. Se prepara cada instancia en una carpeta temporal y se renombra sin reemplazar carpetas previas.
- `Instances/<id>/game/` separa los mundos, capturas, paquetes de recursos, configuración y registros. El gestor de Minecraft recibe una instalación ya verificada y comprueba la compatibilidad con Vanilla 1.21.1 y Java 21. La comparte entre instancias sin duplicar los binarios. La creación y la selección local pueden realizarse sin red.
- El almacén de la aplicación usa `%LOCALAPPDATA%/GCraft`. Las pruebas inyectan directorios aislados del repositorio. Se mantienen fuera de esta entrega el catálogo remoto y el lanzamiento del juego.

## 2026-12-16 · Fase 06

- Core valida catálogos de hasta 128 servidores. El esquema 1 incluye `schema` y `servers`. Cada entrada exige un identificador único de hasta 48 caracteres ASCII en minúscula, dígitos o guiones interiores, un nombre visible de hasta 64 caracteres, un dominio ASCII o IPv4, un puerto de 1 a 65535 y una versión numérica de Minecraft de dos o tres componentes. Una lista vacía es válida. Un error invalida el documento completo.
- Para esta fase, App recibe la URL y la clave pública mediante variables de entorno del proceso. No se acordó todavía un repositorio ni una clave de producción. El origen admitido es `https://raw.githubusercontent.com/` con ruta directa al JSON, sin credenciales, consultas, fragmentos, cookies ni redirecciones. Se permiten 8 segundos para conectar y 20 segundos en total para obtener el documento y la firma.
- Infrastructure limita el JSON a 256 KiB y verifica primero la firma separada ECDSA P-256 con SHA-256 en formato IEEE P1363. El deserializador rechaza propiedades desconocidas y duplicadas. El catálogo contiene datos de presentación. No autoriza perfiles, descargas, comandos ni conexiones al juego.
- Bajo `Cache/` se almacena la firma seguida del JSON en un archivo por combinación de URL y clave pública. El SHA-256 de esa combinación identifica el archivo. Se reemplaza mediante un temporal en el mismo directorio después de validar la respuesta completa. Ante un error de transporte se verifica de nuevo la copia local y se advierte que podría estar desactualizada. Una cancelación explícita no activa la recuperación.
- La selección de servidor dura la sesión y es independiente de las instancias. El catálogo no comprueba disponibilidad ni compatibilidad efectiva. Quedan pendientes para producción la distribución y rotación de la clave de confianza y una política de vigencia para evitar reutilizar catálogos firmados antiguos.

### Prueba pública de la fase 06

- [GusConZ/GCraft.Catalog](https://github.com/GusConZ/GCraft.Catalog) es un repositorio público independiente para datos ficticios. El perfil opcional `CatalogoPrueba` consulta `main`. La clave pública de prueba se incluye en el perfil del launcher y se obtiene por separado del contenido remoto.
- La misma clave efímera firmó las dos versiones antes de publicarlas. La clave privada solo existió en memoria. Para futuros cambios se debe distribuir una nueva clave pública por un canal de confianza. La clave de prueba no se usará en producción.
- La respuesta HTTP de GitHub indicó `max-age=300`. La URL de una rama puede servir una versión firmada anterior después de un commit. Para comprobar una revisión concreta se puede sustituir `main` por su identificador completo. Los dos archivos deben corresponder a la misma revisión para superar la verificación.

## 2026-12-16 · Fase 07

- Core comprueba que el destino coincida con una entrada completa del último catálogo verificado en línea y que sea compatible con la instancia activa y la instalación. La vista conserva los datos tras un fallo de actualización, pero desactiva el inicio hasta recuperar una respuesta remota válida. Los destinos bajo `example.org` son solo de demostración.
- El [descriptor oficial de Vanilla 1.21.1](https://piston-meta.mojang.com/v1/packages/d880a18e33c5cd5b89d659ea9534e2e401e65d42/1.21.1.json) declara la opción multijugador de [Quick Play](https://feedback.minecraft.net/hc/en-us/articles/14594878948237-Minecraft-Java-Edition-Snapshot-23w14a). Se pasa a CmlLib.Core 4.1.0 un único argumento `--quickPlayMultiplayer` con el valor `host:puerto`. En la prueba de `ServerIp` y `ServerPort`, la biblioteca omitió el puerto 25565. Se usa `ExtraGameArguments` para conservar también ese puerto explícito.
- El instalador retiene en memoria el manifiesto de la última verificación satisfactoria. Antes del inicio se valida de nuevo su firma y se leen los tamaños y SHA-256 desde disco, sin reparar ni descargar archivos. El directorio de trabajo pertenece a la instancia activa. El ejecutable de Java, las bibliotecas, los recursos y el descriptor provienen de la instalación compartida verificada.
- El adaptador de Minecraft solicita una sesión ya autorizada para el perfil y el servidor mediante `IAuthorizedSessionProvider`. El proveedor debe comprobar la autorización y la licencia. Las comprobaciones de formato de CmlLib no acreditan propiedad. No se generan sesiones a partir del nombre local. La aplicación conserva la política que deniega el uso por defecto y carece de proveedor de sesión. No deben registrarse los argumentos completos del proceso.
- La cancelación se aplica a la preparación. Se cancela también si cambian las entradas o se cierra la ventana. Iniciar el proceso no confirma la conexión ni enciende un servidor de Aternos.

## 2026-12-16 · Fase 07.2

- El launcher solicita el nombre en cada apertura. La selección offline permite usar el panel sin conexión. Se conserva el JSON de la fase 03 y se separa el jugador visible del perfil autorizado para iniciar Minecraft. El catálogo y las instancias se cargan tras la primera confirmación.
- `PlayerAccounts` reemplaza la política provisional. Para perfiles locales delega en una autoridad de confianza inyectada que debe verificar la licencia y entregar una sesión válida para el jugador y el destino. Sin esa autoridad se deniega el inicio. La configuración de Aternos y el nombre escrito no acreditan propiedad del juego.
- La opción oficial requiere activación explícita y un identificador propio. Se usa [Microsoft.Identity.Client 4.93.0](https://www.nuget.org/packages/Microsoft.Identity.Client/4.93.0) con [navegador del sistema y retorno local](https://learn.microsoft.com/en-us/entra/msal/dotnet/acquiring-tokens/using-web-browsers) y [CmlLib.Core.Auth.Microsoft 3.5.2](https://www.nuget.org/packages/CmlLib.Core.Auth.Microsoft/3.5.2) para Xbox y Minecraft Java. Ambas dependencias se limitan al adaptador de Minecraft. Core y WPF no reciben credenciales.
- La autenticación interactiva se puede cancelar. El límite total es de tres minutos y las solicitudes posteriores al navegador disponen de 30 segundos cada una. Se verifica la licencia antes del perfil. La sesión queda vinculada al nombre devuelto por el proveedor en ese inicio, se comprueba su vigencia y se descarta al cambiar de cuenta o cerrar. Un alias local idéntico no recupera esa sesión.
- Se excluye la prueba interactiva con Microsoft del cierre de la fase 07.2. La lista blanca del servidor solo filtra nombres.

### Revisión del modo local para Arkeology

- A petición expresa del administrador se sustituye el requisito anterior de autenticación para este destino privado por la modalidad offline nativa de CmlLib.Core. El nombre solo representa una selección local. No acredita licencia ni identidad y no se convierte en cuenta oficial. El adaptador de Microsoft se conserva sin activar en la aplicación.
- `ArkeologyProfile` identifica la selección confirmada en esta apertura. Al cambiar de perfil se invalida la selección anterior, incluso si se repite el mismo texto. `ArkeologySessions` limita esta modalidad al destino de Arkeology, con su puerto y versión exactos. No se leen sesiones de otros launchers.
- La ruta local de `DirectConnection` comprueba el destino fijo sin inventar una respuesta remota. El catálogo público se conserva independiente. Las rutas remotas siguen exigiendo un catálogo verificado en línea. Se mantienen las verificaciones del inventario firmado, Java, Minecraft y la instancia activa.
- La primera pulsación de **Jugar** prepara una instancia solo cuando la lista está vacía y no se omitieron carpetas dañadas. Si hay instancias sin selección se solicita activar una. El cambio de jugador cancela la preparación. Arkeology debe estar encendido y aceptar clientes Vanilla 1.21.1.

## 2026-12-16 · Fase 07.3 ampliada

- El administrador aprobó la fase 07.2 y autorizó publicar Arkeology, adelantar Fabric, Forge y la sincronización e incluir Fabric API. Su prueba anterior confirmó el acceso desde GCraft con Vanilla. La prueba de entrada con mods sigue siendo independiente.
- El origen predeterminado es [GCraft.Catalog](https://github.com/GusConZ/GCraft.Catalog). Se elimina la dirección fija del cliente. El identificador local permitido sigue siendo `arkeology`. El destino debe coincidir con la selección del catálogo firmado en línea. Cambiar de servidor, refrescar el catálogo o cambiar de jugador durante la preparación cancela el inicio. La caché queda disponible para consulta.
- El esquema 2 incluye el inventario del paquete en el mismo JSON firmado. Así se autentican juntos destino, plataforma, versión y mods. Se conserva el esquema 1 para consulta. La clave efímera de la fase 06 se reemplazó por una nueva clave P-256. La clave pública queda fijada en el cliente y la clave de firma se guarda mediante DPAPI para el usuario actual en `artifacts/catalog-signing/`, excluida de Git. Las versiones antiguas necesitan actualizarse para verificar la nueva firma.
- Se fijaron [Fabric Loader 0.20.1](https://meta.fabricmc.net/v2/versions/loader/1.21.1/0.20.1/profile/json) y [Forge 52.1.20](https://files.minecraftforge.net/net/minecraftforge/forge/index_1.21.1.html) para Minecraft 1.21.1 y Java 21. Cada inventario integrado especifica las rutas, tamaños y hashes de las bibliotecas. El catálogo no define ejecutables, clases principales ni argumentos JVM. Se conservan CmlLib.Core 4.1.0 y el instalador de la base Vanilla.
- Para Forge se comprueba el SHA-256 del instalador oficial y se preparan sus dependencias antes de invocarlo con `--offline --installClient` en un directorio temporal aislado, con el Java verificado. Se comprueba también el JAR de cliente resultante. La aplicación reutiliza instalaciones verificadas de ambos cargadores.
- Cada instancia tiene un directorio de juego por cargador. La sincronización administra exclusivamente su subcarpeta `mods` y admite hasta 256 archivos JAR, 256 MiB por archivo y 2 GiB en total. Solo acepta enlaces directos HTTPS al CDN de Modrinth sin redirecciones. Comprueba el tamaño y SHA-256 antes de activar los cambios. Conserva el contenido anterior fuera de `mods` y recupera una sustitución interrumpida al abrir de nuevo. El editor debe resolver y revisar las dependencias de los mods antes de firmar.

## 2026-12-16 · Fase 10 · Descarga incremental y recuperación

- El paquete firmado de esquema 2 admite tres listas opcionales junto a `mods`. Todas usan `file`, `url`, `size` y `sha256`. Los límites anteriores se aplican al conjunto. El catálogo actual sigue siendo válido. Antes de publicar listas nuevas hay que distribuir un cliente que las reconozca, pues los lectores anteriores rechazan campos desconocidos.
- `resourcePacks` y `shaderPacks` aceptan ZIP directos de Modrinth que se guardan en `resourcepacks` y `shaderpacks` sin extraer ni activar. `configs` admite nombres simples JSON, TOML, CFG y properties desde `https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/<main o SHA del commit>/configs/`. Se recomienda fijar el commit. Se mantienen las restricciones de nombres de Windows y los enlaces están prohibidos.
- GCraft registra el SHA-256 instalado en `.gcraft-managed`. Conserva los extras preexistentes sin registro y los que dejan de figurar en el catálogo. Solo actualiza configuraciones cuyo contenido sigue coincidiendo con el último valor instalado. Repara ZIP gestionados y guarda las versiones sustituidas en `.gcraft-extras-*`. Si falla la aplicación, revierte las sustituciones realizadas. El intercambio de `mods` sigue siendo el último paso.
- Los archivos del paquete y del cargador se agrupan por SHA-256 y se transfieren con un máximo de cuatro solicitudes simultáneas y cuatro minutos por archivo. Se conservan parciales entre intentos y se limpia la caché utilizada al finalizar con éxito. Una respuesta 206 requiere el intervalo exacto. Una 200 sustituye el parcial y una 416 permite repetir sin rango. Si el hash tras reanudar falla se repite desde cero una vez. La velocidad media usa los bytes recibidos por red en el lote actual.
- Las bibliotecas descargables dañadas se sustituyen individualmente tras verificarlas. Las copias de bibliotecas base se restauran desde la instalación verificada. Si falla un archivo generado de Forge, se prepara el cargador en otra carpeta y se reutilizan las bibliotecas válidas. El instalador de Java y Vanilla conserva su flujo anterior.
