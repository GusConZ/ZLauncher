# PowerShell 7 en Windows. El objeto SigningKey permanece en memoria.
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,
    [Parameter(Mandatory)]
    [Security.Cryptography.ECDsa]$SigningKey,
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9][A-Za-z0-9_.-]{0,99}$')]
    [string]$UpdateRepository,
    [string]$OutputDirectory = 'artifacts/velopack'
)

$ErrorActionPreference = 'Stop'
if ($SigningKey.ExportParameters($false).Curve.Oid.Value -ne '1.2.840.10045.3.1.7') {
    throw 'Se requiere una clave ECDSA P-256.'
}

$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$output = [IO.Path]::GetFullPath($OutputDirectory, $root)
$publish = Join-Path $output "publish/$Version"
$releases = Join-Path $output 'releases'
$publicKey = [Convert]::ToBase64String($SigningKey.ExportSubjectPublicKeyInfo())
$icon = Join-Path $root 'src/GCraft.App/Assets/ZLauncher.ico'
$project = Join-Path $root 'src/GCraft.App/GCraft.App.csproj'

Push-Location -LiteralPath $root
try {
    $properties = @("-p:Version=$Version", "-p:LauncherUpdatePublicKey=$publicKey",
        "-p:LauncherUpdateRepository=$UpdateRepository")
    dotnet publish $project -c Release -r win-x64 --self-contained true --artifacts-path (Join-Path $output 'build') -o $publish @properties
    if ($LASTEXITCODE) { throw 'Falló la publicación local de .NET.' }

    $options = @('--packId', 'ZLauncher', '--packTitle', 'ZL', '--packVersion', $Version, '--packDir', $publish,
        '--mainExe', 'ZLauncher.exe', '--icon', $icon, '--runtime', 'win-x64', '--channel', 'win-x64',
        '--delta', 'None', '--outputDir', $releases)
    dotnet tool run vpk -- pack @options
    if ($LASTEXITCODE) { throw 'Falló el empaquetado local de Velopack.' }

    $index = Join-Path $releases 'releases.win-x64.json'
    $data = [IO.File]::ReadAllBytes($index)
    $signature = $SigningKey.SignData($data, [Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.DSASignatureFormat]::IeeeP1363FixedFieldConcatenation)
    [IO.File]::WriteAllBytes("$index.sig", $signature)
    Get-Item -LiteralPath $releases
}
finally { Pop-Location }
