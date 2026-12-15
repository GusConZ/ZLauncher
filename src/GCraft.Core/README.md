# GCraft.Core
Biblioteca `net10.0` para modelos, interfaces y reglas de negocio. Debe permanecer independiente de WPF, proveedores externos y otros proyectos.

`IMinecraftVersionReader` lee un descriptor de versión y devuelve `MinecraftVersionInfo`. El contrato solo usa tipos propios y de .NET.

`LocalProfileName` valida el nombre. `ILocalProfileStore` conserva esa preferencia. Para crear un `LocalProfile` se consulta la política de autorización del entorno mediante `ILocalProfilePolicy`.
