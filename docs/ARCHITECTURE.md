# Arquitectura
App: WPF, vistas, ViewModels, composición de dependencias.
Core: modelos, interfaces, reglas de negocio; sin dependencias de los otros proyectos.
Minecraft: adaptador CmlLib.Core, instalación, Java, instancias y lanzamiento autorizado. Depende de Core.
Infrastructure: HTTP, configuración, descargas, modpacks, actualizador, almacenamiento y logs. Depende de Core.
App depende de Core, Minecraft e Infrastructure. Tests referencian el módulo probado.
Los datos locales se guardan en `%LOCALAPPDATA%\.zlauncher`. Las instancias usan un GUID para su carpeta y se vinculan al ID del servidor del catálogo. La base de Minecraft y las bibliotecas se comparten. Los mods, las configuraciones y los mundos quedan en el directorio de juego de la instancia. La instalación del launcher gestionada por Velopack se mantendrá separada de los datos del usuario.
Flujo: comprobar actualización del launcher → cargar catálogo → elegir servidor → verificar compatibilidad y manifiesto → sincronizar archivos → lanzar Minecraft → conexión directa si la versión lo admite.
