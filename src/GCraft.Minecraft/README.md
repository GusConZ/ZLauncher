# GCraft.Minecraft
Biblioteca `net10.0` que implementa `IMinecraftVersionReader` mediante `CmlLibVersionReader`. Su única referencia a otro proyecto es Core.

El lector recibe un flujo local con el JSON UTF-8 de una versión individual y lo deja abierto. Devuelve el identificador, el tipo y la versión principal de Java cuando esté declarada. Rechaza descriptores inválidos o mayores de 2 MiB con `InvalidDataException` y admite cancelación.

Los datos son descriptivos. La lectura no acredita la autenticidad del archivo ni la instalación del juego. No se resuelven rutas, herencia ni enlaces de descarga.
