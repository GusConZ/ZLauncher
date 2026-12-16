# GCraft.Minecraft
Biblioteca `net10.0` que implementa `IMinecraftVersionReader` mediante `CmlLibVersionReader`. Su única referencia a otro proyecto es Core.

El lector recibe un flujo local con el JSON UTF-8 de una versión individual y lo deja abierto. Devuelve el identificador, el tipo y la versión principal de Java cuando esté declarada. Rechaza descriptores inválidos o mayores de 2 MiB con `InvalidDataException` y admite cancelación.

Los datos son descriptivos. La lectura no acredita la autenticidad del archivo ni la instalación del juego. No se resuelven rutas, herencia ni enlaces de descarga.

## Instalación para Windows x64

`MinecraftInstaller` recibe la carpeta de datos de GCraft, una clave pública de confianza, un `IInstallationSource` y un `IMinecraftVersionReader`. El método `InstallAsync` recibe el manifiesto de instalación de GCraft y su firma por separado. Devuelve el directorio final, los metadatos de la versión y la ruta de `javaw.exe`. No crea procesos.

| Campo del manifiesto | Contenido |
| --- | --- |
| `schema` | Entero 1 |
| `version` | Identificador de versión de Minecraft |
| `javaMajor` y `javaComponent` | Versión principal y componente de Java declarados en el descriptor |
| `files` | Lista de objetos con `path` relativo, `url` HTTPS, `size` en bytes y `sha256` hexadecimal |

El manifiesto debe enumerar todos los archivos necesarios. Las rutas admitidas se limitan a `versions/<versión>/<versión>.json`, el JAR correspondiente, `runtime/windows-x64/<componente>/`, `libraries/` y `assets/`. Se verifica la presencia de componentes básicos y la coherencia de las versiones. La enumeración completa de dependencias corresponde al generador del manifiesto. Consultar [las decisiones de firma y almacenamiento](../../docs/DECISIONS.md).

### Minecraft 1.21.1 Vanilla

`Vanilla1211Installer` consulta las revisiones fijadas del [descriptor de versión](https://piston-meta.mojang.com/v1/packages/d880a18e33c5cd5b89d659ea9534e2e401e65d42/1.21.1.json), del [índice de recursos 17](https://piston-meta.mojang.com/v1/packages/4c64c9bc0454218ac411331f23fd93288cff396d/17.json) y del [runtime para Windows x64](https://piston-meta.mojang.com/v1/packages/24da0f69072f1c2a97918923d89e78ff75e0d6d6/manifest.json). Comprueba los tres SHA-256 antes de interpretar los documentos. El generador aplica las reglas de Windows de esta versión y agrupa los recursos por identificador de contenido. Su alcance se limita a estas revisiones.

`Vanilla1211.sha256` contiene una línea por objeto único con el identificador SHA-1 publicado por Mojang y el SHA-256 comprobado durante la preparación. La firma local de prueba cubre el JSON final ordenado por ruta, incluidos los SHA-256. Se verifica antes de escribir en disco. Una modificación del inventario que cambie el manifiesto requiere una nueva firma de confianza.
