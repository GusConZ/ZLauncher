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

### Prueba de actualización 0.15.1 → 0.15.2

El instalador local 0.15.1 apunta al repositorio público **GusConZ/ZLauncher**. El entorno `release` ya está configurado en **Settings → Environments** y admite etiquetas `v*`. La clave del canal es distinta de la del catálogo de modpacks.

Si necesitas restablecer la configuración del entorno, abre PowerShell 7 en la raíz del proyecto con la misma cuenta de Windows que preparó la 0.15.1 y una sesión activa de GitHub CLI. La clave privada se envía por la entrada estándar de GitHub CLI y su copia local permanece protegida por DPAPI.

```powershell
$repo = 'GusConZ/ZLauncher'
$public = (Get-Content -LiteralPath 'artifacts/launcher-update-signing/launcher-public.txt' -Raw).Trim()
gh variable set ZL_RELEASE_PUBLIC_KEY --env release --repo $repo --body $public
if ($LASTEXITCODE) { throw 'No se pudo configurar la clave pública.' }

$protectedKey = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath 'artifacts/launcher-update-signing/launcher.dpapi').Path)
$privateKey = [Security.Cryptography.ProtectedData]::Unprotect(
    $protectedKey, $null, [Security.Cryptography.DataProtectionScope]::CurrentUser)
try {
    [Convert]::ToBase64String($privateKey) |
        gh secret set ZL_RELEASE_SIGNING_KEY --env release --repo $repo
    if ($LASTEXITCODE) { throw 'No se pudo configurar el secreto de firma.' }
} finally {
    [Array]::Clear($privateKey, 0, $privateKey.Length)
}
```

1. Instala 0.15.1 una vez con el instalador local. Si abres ZL antes de que el canal tenga una release con su índice y firma, puede mostrar un aviso y abrir la versión instalada.
2. Cuando apruebes tus cambios de 0.15.2, etiqueta su commit en la rama predeterminada como `v0.15.2`. Ejecuta **Preparar Release de ZL** sobre la etiqueta.
3. Publica el borrador como **Latest**. Déjalo fuera de la categoría **Pre-release** de GitHub porque el cliente consulta `/releases/latest/download/`.
4. Abre la 0.15.1. Debe mostrar el progreso, aplicar 0.15.2 y reiniciar ZL. Comprueba que conserva el perfil y la instancia de Arkeology.

## Preparar una versión

1. Una vez autorizado el envío a GitHub, crea una etiqueta estable como `v0.13.0` sobre un commit de la rama predeterminada y publícala.
2. Lanza `release.yml` con esa etiqueta. Se puede hacer con `gh workflow run release.yml --ref v0.13.0` una vez publicado el workflow. La etiqueta fija la versión que se empaqueta.
3. El flujo prueba el commit, genera el instalador y la versión portátil, comprueba la clave de firma y crea un borrador para la etiqueta existente. Revisa sus notas y los cinco archivos adjuntos.
4. Cuando autorices la distribución, publica ese borrador como la última versión estable. La primera instalación utiliza `ZLauncher-win-x64-Setup.exe`. Las instalaciones gestionadas por Velopack pueden obtener el paquete completo y el índice firmado al abrir ZL.

El flujo crea únicamente el borrador. El instalador de esta fase carece de firma Authenticode. Las firmas del índice y los hashes de los paquetes se verifican durante las actualizaciones.
