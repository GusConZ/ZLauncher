# Seguridad
Usar HTTPS y orígenes permitidos. Validar esquema, tamaños, rutas relativas y SHA-256. Rechazar rutas absolutas, traversal, enlaces/reparse points y destinos fuera de la instancia. Los hashes no autentican al editor: verificar manifiestos firmados con clave pública de confianza; diseñar rotación de claves antes de publicar.
Descargar a staging, verificar antes de reemplazar, conservar estado previo y permitir recuperación. Eliminar únicamente archivos previamente administrados. No tocar mundos, capturas ni preferencias personales.
No ejecutar scripts remotos. Verificar autenticidad de paquetes del launcher. No distribuir Minecraft ni mods sin permiso. En servidores offline existe riesgo de suplantación; exigir controles de acceso apropiados.

## Rotación de claves

El catálogo y Velopack tienen anclas de confianza independientes. La clave pública se fija en el ejecutable. Una clave nueva se genera fuera del repositorio y se incorpora primero a una versión de transición.

- Para el catálogo, distribuir primero el launcher con la clave nueva mediante el canal de actualización de confianza. Durante la transición, mantener el catálogo firmado con la clave anterior en su URL y habilitar otra URL para el catálogo firmado con la clave nueva. Cuando se retire el origen anterior, retirar también su clave de las compilaciones nuevas. La caché se vincula a la URL y a la clave.
- Para Velopack, mantener disponible la versión de transición en el canal firmado con la clave anterior. Esa versión debe apuntar a un canal separado que use la clave nueva. Validar el salto desde la versión mínima compatible y conservar un instalador de recuperación verificable.
- Si se pierde o compromete la clave anterior, distribuir el instalador de recuperación con la clave nueva por un canal independiente cuya identidad se pueda comprobar. Una firma de la clave comprometida no permite establecer confianza en su sustituta.

Este procedimiento está diseñado para una rotación futura. La configuración y la prueba de la transición se harán al programar el cambio de claves.
