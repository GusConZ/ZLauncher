# Compilación y releases de ZL

`ci.yml` compila y prueba Release en Windows. Se ejecuta en pushes, solicitudes de cambios y a petición. No requiere secretos.

## Configuración del repositorio

Usa el repositorio de **ZLauncher** para sus releases. Mantén `GCraft.Catalog` para los servidores y modpacks. Para que los clientes descarguen actualizaciones sin credenciales, la sección Releases de ZLauncher debe ser pública.

Configura un entorno de GitHub llamado `release`. Limítalo a las etiquetas protegidas de versión y configura un revisor si el plan de GitHub lo permite. Añade estos valores al entorno.

| Tipo | Nombre | Contenido |
| --- | --- | --- |
| Secreto | `ZL_RELEASE_SIGNING_KEY` | Clave privada ECDSA P-256 en PKCS#8 codificada en Base64. |
| Variable | `ZL_RELEASE_PUBLIC_KEY` | Clave pública de esa misma clave en SPKI codificada en Base64. |

Usa una clave de producción propia del launcher y conserva una copia privada de forma segura. Las compilaciones instalan la clave pública con la que verifican futuras versiones. Para sustituir esa clave en este diseño se necesita un nuevo instalador distribuido por un canal de confianza.

## Preparar una versión

1. Una vez autorizado el envío a GitHub, crea una etiqueta estable como `v0.13.0` sobre un commit de la rama predeterminada y publícala.
2. Lanza `release.yml` con esa etiqueta. Se puede hacer con `gh workflow run release.yml --ref v0.13.0` una vez publicado el workflow. La etiqueta fija la versión que se empaqueta.
3. El flujo prueba el commit, genera el instalador y la versión portátil, comprueba la clave de firma y crea un borrador para la etiqueta existente. Revisa sus notas y los cinco archivos adjuntos.
4. Cuando autorices la distribución, publica ese borrador como la última versión estable. La primera instalación utiliza `ZLauncher-win-x64-Setup.exe`. Las instalaciones gestionadas por Velopack pueden obtener el paquete completo y el índice firmado al abrir ZL.

El flujo crea únicamente el borrador. El instalador de esta fase carece de firma Authenticode. Las firmas del índice y los hashes de los paquetes se verifican durante las actualizaciones.
