# Arquitectura
App: WPF, vistas, ViewModels, composición de dependencias.
Core: modelos, interfaces, reglas de negocio; sin dependencias de los otros proyectos.
Minecraft: adaptador CmlLib.Core, instalación, Java, instancias y lanzamiento autorizado. Depende de Core.
Infrastructure: HTTP, configuración, descargas, modpacks, actualizador, almacenamiento y logs. Depende de Core.
App depende de Core, Minecraft e Infrastructure. Tests referencian el módulo probado.
Datos locales: %LOCALAPPDATA%/GCraft; Config, Cache, Runtime, Libraries, Assets, Instances/<id>, Logs. Separar instalación del launcher gestionada por Velopack de datos del usuario.
Flujo: comprobar actualización del launcher → cargar catálogo → elegir servidor → verificar compatibilidad y manifiesto → sincronizar archivos → lanzar Minecraft → conexión directa si la versión lo admite.
