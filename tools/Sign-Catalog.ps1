# PowerShell 7 en Windows. Mantener el almacén DPAPI fuera del catálogo público.
param([Parameter(Mandatory)][string]$Catalog, [switch]$Initialize, [switch]$RuntimeProfile)
$ErrorActionPreference = 'Stop'
$store = Join-Path $PSScriptRoot '../artifacts/catalog-signing'
$null = New-Item -ItemType Directory -Path $store -Force
$keyFile = Join-Path $store 'publisher.dpapi'
$catalogPath = (Resolve-Path -LiteralPath $Catalog).Path
$bytes = [IO.File]::ReadAllBytes($catalogPath)
$limit = if ($RuntimeProfile) { 16MB } else { 256KB }
if ($bytes.Length -gt $limit -or $bytes.Length -eq 0) { throw 'Tamaño inválido.' }
$null = [Text.Json.JsonDocument]::Parse([Text.Encoding]::UTF8.GetString($bytes))
$key = [Security.Cryptography.ECDsa]::Create([Security.Cryptography.ECCurve+NamedCurves]::nistP256)
$scope = [Security.Cryptography.DataProtectionScope]::CurrentUser
try {
    if ($Initialize) {
        $plain = $key.ExportPkcs8PrivateKey()
        $encrypted = [Security.Cryptography.ProtectedData]::Protect($plain, $null, $scope)
        $outFile = [IO.File]::Open($keyFile, [IO.FileMode]::CreateNew)
        try { $outFile.Write($encrypted, 0, $encrypted.Length) } finally { $outFile.Dispose() }
    } else {
        $plain = [Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($keyFile), $null, $scope)
        $used = 0
        $key.ImportPkcs8PrivateKey($plain, [ref]$used)
    }
    $hash = [Security.Cryptography.HashAlgorithmName]::SHA256
    $signature = $key.SignData($bytes, $hash)
    if ($signature.Length -ne 64 -or !$key.VerifyData($bytes, $signature, $hash)) { throw 'Firma inválida.' }
    [IO.File]::WriteAllBytes("$catalogPath.sig", $signature)
    [Convert]::ToBase64String($key.ExportSubjectPublicKeyInfo())
} finally {
    if ($null -ne $plain) { [Array]::Clear($plain, 0, $plain.Length) }
    $key.Dispose()
}
