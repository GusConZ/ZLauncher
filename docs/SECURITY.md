# Seguridad
Usar HTTPS y orígenes permitidos. Validar esquema, tamaños, rutas relativas y SHA-256. Rechazar rutas absolutas, traversal, enlaces/reparse points y destinos fuera de la instancia. Los hashes no autentican al editor: verificar manifiestos firmados con clave pública de confianza; diseñar rotación de claves antes de publicar.
Descargar a staging, verificar antes de reemplazar, conservar estado previo y permitir recuperación. Eliminar únicamente archivos previamente administrados. No tocar mundos, capturas ni preferencias personales.
No ejecutar scripts remotos. Verificar autenticidad de paquetes del launcher. No distribuir Minecraft ni mods sin permiso. En servidores offline existe riesgo de suplantación; exigir controles de acceso apropiados.
