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
