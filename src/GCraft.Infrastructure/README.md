# GCraft.Infrastructure
Biblioteca `net10.0` que referencia únicamente a Core. `JsonLocalProfileStore` carga y guarda la preferencia de nombre en `Config/local-profile.json` dentro del directorio de datos de GCraft.

`MojangFileSource` implementa `IInstallationSource` para las descargas de Java y Minecraft. Restringe HTTPS a los dominios permitidos y desactiva cookies y redirecciones automáticas. El instalador cierra cada flujo. El consumidor que crea el servicio debe liberarlo al finalizar.
