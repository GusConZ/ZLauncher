# El secreto contiene el PKCS#8 P-256 en Base64. Nunca se escribe a disco.
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z')]
    [string]$Tag,
    [Parameter(Mandatory)]
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9][A-Za-z0-9_.-]{0,99}\z')]
    [string]$Repository,
    [string]$OutputDirectory = 'artifacts/velopack'
)

$ErrorActionPreference = 'Stop'
$encoded = $env:ZL_RELEASE_SIGNING_KEY
$expected = $env:ZL_RELEASE_PUBLIC_KEY
$env:ZL_RELEASE_SIGNING_KEY = $null
$key = [Security.Cryptography.ECDsa]::Create()
$private = $null
try {
    if ([string]::IsNullOrWhiteSpace($encoded) -or [string]::IsNullOrWhiteSpace($expected)) {
        throw 'Configura la clave de firma y su clave pública esperada en el entorno release.'
    }
    $private = [Convert]::FromBase64String($encoded)
    $encoded = $null
    $read = 0
    $key.ImportPkcs8PrivateKey($private, [ref]$read)
    if ($read -ne $private.Length -or $key.ExportParameters($false).Curve.Oid.Value -ne '1.2.840.10045.3.1.7' -or
        [Convert]::ToBase64String($key.ExportSubjectPublicKeyInfo()) -cne $expected) {
        throw 'La clave de firma no coincide con la clave pública del canal.'
    }
    [Array]::Clear($private, 0, $private.Length)
    & (Join-Path $PSScriptRoot 'Pack-ZLauncher.ps1') -Version $Tag.Substring(1) -SigningKey $key -UpdateRepository $Repository -OutputDirectory $OutputDirectory
}
finally {
    if ($null -ne $private) { [Array]::Clear($private, 0, $private.Length) }
    $encoded = $null
    $key.Dispose()
}
