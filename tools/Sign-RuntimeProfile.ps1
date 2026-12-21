#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Profile,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '../artifacts/remote-runtime-profiles/profiles')
)

$ErrorActionPreference = 'Stop'
$source = (Get-Item -LiteralPath $Profile).FullName
$length = (Get-Item -LiteralPath $source).Length
if ($length -lt 1 -or $length -gt 16MB) { throw 'Tamaño de perfil inválido.' }
$id = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant()
$destination = (New-Item -ItemType Directory -Path $OutputDirectory -Force).FullName
$target = Join-Path $destination "$id.json"
if (!(Test-Path -LiteralPath $target)) { [IO.File]::Copy($source, $target) }
if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ine $id) {
    throw 'Los bytes no coinciden con el nombre del perfil.'
}
$key = & (Join-Path $PSScriptRoot 'Sign-Catalog.ps1') -Catalog $target -RuntimeProfile
$expected = 'MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEZKNtRL9E0pfy75iJLIjs8eg4k8v3o2KroUBv/OCtC5PYEq0IJztoi/yCIPw2RHqeUPNHvsglT/aWvzeaftWsBw=='
if ($key -cne $expected) { throw 'La clave local no es la que usa el catálogo de ZL.' }

[pscustomobject]@{
    Json = $target
    Signature = "$target.sig"
    Url = "https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/profiles/$id.json"
}
