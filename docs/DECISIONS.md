# Decisiones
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
