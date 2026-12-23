#requires -Version 7.0
[CmdletBinding(DefaultParameterSetName = 'Preview')]
param(
    [Parameter(Mandatory)][string]$Instance,
    [ValidatePattern('\A(?=.{1,48}\z)[a-z0-9](?:[a-z0-9-]*[a-z0-9])?\z', Options = [Text.RegularExpressions.RegexOptions]::None)]
    [string]$ServerId = 'arkeology',
    [switch]$AllowLocalProfiles,
    [AllowEmptyCollection()][string[]]$Include,
    [string]$IgnoreFile,
    [string]$MinecraftVersion,
    [ValidateSet('vanilla', 'fabric', 'forge', 'neoforge', IgnoreCase = $false)][string]$Loader,
    [string]$LoaderVersion,
    [switch]$ReadRuntime,
    [string]$InstallationProfileUrl,
    [string]$LoaderProfileUrl,
    [string]$ProfilesDirectory,
    [Parameter(Mandatory, ParameterSetName = 'Preview')][string]$CatalogDirectory,
    [Parameter(Mandatory, ParameterSetName = 'Publish')][switch]$Publish
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repository = 'GusConZ/GCraft.Catalog'
$remote = "https://github.com/$repository.git"
$trustedKey = 'MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEZKNtRL9E0pfy75iJLIjs8eg4k8v3o2KroUBv/OCtC5PYEq0IJztoi/yCIPw2RHqeUPNHvsglT/aWvzeaftWsBw=='
$categories = [ordered]@{
    mods = @{ Field = 'mods'; Asset = 'mods' }
    config = @{ Field = 'configs'; Asset = 'configs' }
    resourcepacks = @{ Field = 'resourcePacks'; Asset = 'resourcepacks' }
    shaderpacks = @{ Field = 'shaderPacks'; Asset = 'shaderpacks' }
    root = @{ Field = 'options'; Asset = 'root' }
    bundles = @{ Field = 'bundles'; Asset = 'bundles' }
}
$protectedRoots = @('mods','root','assets','libraries','versions','runtime','natives','saves','screenshots',
    'logs','crash-reports','downloads','server-resource-packs','cache','servers.dat','servers.dat_old',
    'usercache.json','usernamecache.json','launcher_accounts.json','launcher_profiles.json')
$executables = @('.jar','.exe','.dll','.bat','.cmd','.com','.ps1','.psm1','.vbs','.vbe','.js','.jse',
    '.msi','.scr','.lnk','.hta','.cpl','.reg')

function Invoke-Checked {
    param([string]$Command, [string[]]$Arguments)
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command terminó con código $LASTEXITCODE." }
}

function Assert-LocalPath {
    param([System.IO.FileSystemInfo]$Item)
    for ($entry = $Item; $null -ne $entry;) {
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "No se admiten enlaces en la ruta: $($entry.FullName)"
        }
        $entry = if ($entry -is [IO.DirectoryInfo]) { $entry.Parent } else { $entry.Directory }
    }
}

function Read-VerifiedCatalog {
    param([string]$Path, [int]$Limit = 256KB)
    foreach ($file in @($Path, "$Path.sig")) {
        Assert-LocalPath (Get-Item -LiteralPath $file)
    }
    $length = (Get-Item -LiteralPath $Path).Length
    if ($length -lt 1 -or $length -gt $Limit -or (Get-Item -LiteralPath "$Path.sig").Length -ne 64) {
        throw 'El catálogo o su firma tienen un tamaño inválido.'
    }
    $bytes = [IO.File]::ReadAllBytes($Path)
    $signature = [IO.File]::ReadAllBytes("$Path.sig")
    $key = [Security.Cryptography.ECDsa]::Create()
    try {
        $read = 0
        $key.ImportSubjectPublicKeyInfo([Convert]::FromBase64String($trustedKey), [ref]$read)
        if (!$key.VerifyData($bytes, $signature, [Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.DSASignatureFormat]::IeeeP1363FixedFieldConcatenation)) {
            throw 'La firma del catálogo no coincide con la clave de ZL.'
        }
    } finally { $key.Dispose() }
    [Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json -AsHashtable -Depth 8
}

function Resolve-SignedProfile {
    param([string]$Url, [int]$Limit)
    if ($Url -cnotmatch '\Ahttps://raw\.githubusercontent\.com/GusConZ/GCraft\.Catalog/main/profiles/(?<id>[a-f0-9]{64})\.json\z') {
        throw "URL de perfil no permitida: $Url"
    }
    $id = $Matches.id
    $filename = "$id.json"
    $path = if ($ProfilesDirectory -and (Test-Path -LiteralPath (Join-Path $ProfilesDirectory $filename))) {
        Join-Path $ProfilesDirectory $filename
    } else { Join-Path $CatalogDirectory "profiles/$filename" }
    $path = (Get-Item -LiteralPath $path).FullName
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ine $id) { throw 'La huella del perfil no coincide.' }
    $content = Read-VerifiedCatalog $path $Limit
    $profileFiles[$filename] = $path
    $content
}

function Read-IgnoreRules {
    param([string]$Path)
    foreach ($line in Get-Content -LiteralPath $Path) {
        $pattern = $line.Trim().Replace('\', '/')
        if (!$pattern -or $pattern.StartsWith('#')) { continue }
        if ($pattern.StartsWith('!')) {
            throw "Patrón de exclusión no admitido: $line"
        }
        $directory = $pattern.EndsWith('/')
        $anchored = $pattern.StartsWith('/')
        $pattern = $pattern.Trim('/')
        if (!$pattern) { throw "Patrón de exclusión vacío: $line" }
        $prefix = if ($anchored -or $pattern.Contains('/')) { '\A' } else { '(?:\A|/)' }
        $expression = (($pattern -csplit '(\*\*/|\*\*|\*|\?)') | ForEach-Object {
            switch ($_){
                '**/' { '(?:.*/)?' }
                '**'  { '.*' }
                '*'   { '[^/]*' }
                '?'   { '[^/]' }
                default { [regex]::Escape($_) }
            }
        }) -join ''
        [pscustomobject]@{ DirectoryOnly = $directory; Matcher = [regex]::new(
            "$prefix$expression\z", [Text.RegularExpressions.RegexOptions]'IgnoreCase, CultureInvariant',
            [TimeSpan]::FromSeconds(1)) }
    }
}

function Get-InstanceFiles {
    param([IO.DirectoryInfo]$Directory, [string]$Prefix = '')
    foreach ($entry in Get-ChildItem -LiteralPath $Directory.FullName -Force) {
        $path = $Prefix + $entry.Name
        if ($entry.Name -ieq '.git' -or $path -ieq '.zlauncherignore' -or $entry.FullName -eq $rulesPath) { continue }
        $isDirectory = $entry -is [IO.DirectoryInfo]
        $ignored = $false
        foreach ($rule in $rules) {
            if (($isDirectory -or !$rule.DirectoryOnly) -and $rule.Matcher.IsMatch($path)) {
                $ignored = $true
                break
            }
        }
        if ($ignored) { continue }
        Assert-LocalPath $entry
        if ($isDirectory) { Get-InstanceFiles $entry "$path/" }
        else { [pscustomobject]@{ Path = $path; File = $entry } }
    }
}

function Add-InstanceFile {
    param([string]$Path, [IO.FileInfo]$File)
    $parts = $Path.Split('/')
    $folder = $parts[0]
    if ($parts.Length -eq 2 -and $File.Name -match "\A[\p{L}\p{N}][\p{L}\p{N} ._+()\[\],'-]{0,127}\z" -and
        $File.Name -notmatch '\A(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]) *(?:\.|\z)' -and
        (($folder -ceq 'mods' -and $File.Extension -ceq '.jar') -or
         ($folder -cin @('resourcepacks', 'shaderpacks') -and $File.Extension -ceq '.zip'))) {
        $selected[$Path] = $File
        return
    }
    if ($Path.Length -gt 240 -or $folder -in $protectedRoots -or $File.Extension -in $executables -or
        @($parts | Where-Object {
            $_.Length -gt 128 -or $_ -notmatch "\A[\p{L}\p{N}][\p{L}\p{N} ._+()\[\],'-]*\z" -or
            $_.EndsWith('.') -or $_.EndsWith(' ') -or $_ -like '*.sha256' -or
            $_ -match '\A(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]) *(?:\.|\z)'
        }).Count -ne 0) {
        $unsupported.Add($Path)
        return
    }
    $bundleFiles[$Path] = $File
}

function New-PackZip {
    param([string]$Group, [int]$Part, [string[]]$Paths)
    $groupHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes($Group.ToLowerInvariant()))).ToLowerInvariant()
    $name = "bundle-$groupHash-$Part.zip"
    $path = Join-Path $work $name
    $archive = [IO.Compression.ZipFile]::Open($path, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($relative in $Paths) {
            Assert-LocalPath (Get-Item -LiteralPath $bundleFiles[$relative].FullName)
            $entry = $archive.CreateEntry($relative, [IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime = [DateTimeOffset]::new(2000, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
            $entry.ExternalAttributes = 0
            $input = [IO.File]::OpenRead($bundleFiles[$relative].FullName)
            try {
                if ($input.Length -ne $bundleFiles[$relative].Length) {
                    throw "El archivo cambió durante la preparación: $relative"
                }
                $output = $entry.Open()
                try { $input.CopyTo($output) }
                finally { $output.Dispose() }
            } finally { $input.Dispose() }
        }
    } finally { $archive.Dispose() }
    $item = Get-Item -LiteralPath $path
    $selected["bundles/$name"] = $item
    Write-Host "ZIP $Group ($Part): $($Paths.Count) archivos, $($item.Length) bytes."
}

$root = Get-Item -LiteralPath $Instance
if ($root -isnot [IO.DirectoryInfo] -or $root.FullName.StartsWith('\\')) {
    throw 'Selecciona el directorio de juego local de la instancia.'
}
Assert-LocalPath $root
$tag = "$ServerId-" + [Guid]::NewGuid().ToString('N')
$work = Join-Path $PSScriptRoot "../artifacts/arkeology-publication/$tag"
$assetsPath = (New-Item -ItemType Directory -Path (Join-Path $work 'assets')).FullName
$work = (Get-Item -LiteralPath $work).FullName

if ($Publish) {
    $null = Get-Command git, gh -CommandType Application
    Invoke-Checked gh @('auth', 'status', '--hostname', 'github.com') | Out-Host
    $CatalogDirectory = Join-Path $work 'catalog'
    Invoke-Checked git @('clone', '--depth', '1', '--branch', 'main', '--', $remote, $CatalogDirectory) | Out-Host
    $baseCommit = Invoke-Checked git @('-C', $CatalogDirectory, 'rev-parse', 'HEAD')
}

$CatalogDirectory = (Get-Item -LiteralPath $CatalogDirectory).FullName
$original = Join-Path $CatalogDirectory 'catalog.json'
$catalog = Read-VerifiedCatalog $original
$matches = @($catalog.servers | Where-Object { $_.id -ceq $ServerId })
if ($catalog.schema -ne 2 -or $matches.Count -ne 1 -or !$matches[0].pack) {
    throw "El catálogo debe contener un único servidor '$ServerId' con un modpack."
}
$server = $matches[0]
if ($server.host -ieq 'example.org' -or $server.host.EndsWith('.example.org', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'El servidor seleccionado es una entrada de ejemplo.'
}
$authorizationChanged = $false
if ($PSBoundParameters.ContainsKey('AllowLocalProfiles')) {
    $authorizationChanged = $server['allowLocalProfiles'] -ne $AllowLocalProfiles.IsPresent
    $server['allowLocalProfiles'] = $AllowLocalProfiles.IsPresent
}
$pack = $server.pack
$defaults = @{ vanilla = $null; fabric = '0.20.1'; forge = '52.1.20'; neoforge = '21.1.209' }
$existingRuntime = $pack['runtimeProfiles']
if ($ReadRuntime) {
    if ($MinecraftVersion -or $Loader -or $LoaderVersion) {
        throw 'Usa -ReadRuntime o indica las versiones manualmente en la misma llamada.'
    }
    $metadata = Get-Item -LiteralPath (Join-Path $root.Parent.FullName 'mmc-pack.json')
    Assert-LocalPath $metadata
    if ($metadata.Length -gt 256KB) { throw 'El archivo mmc-pack.json es demasiado grande.' }
    $components = (Get-Content -Raw -LiteralPath $metadata.FullName | ConvertFrom-Json -AsHashtable).components
    $base = @($components | Where-Object { $_.uid -ceq 'net.minecraft' })
    $loaderIds = @{
        'net.fabricmc.fabric-loader' = 'fabric'; 'net.minecraftforge' = 'forge'; 'net.neoforged.neoforge' = 'neoforge'
    }
    $detected = @($components | Where-Object { $loaderIds.ContainsKey($_.uid) })
    if ($base.Count -ne 1 -or $detected.Count -gt 1 -or
        @($components | Where-Object { $_.uid -match 'quilt|liteloader|optifine' }).Count -gt 0) {
        throw 'Los componentes de la instancia no corresponden con un perfil reconocido.'
    }
    $MinecraftVersion = $base[0].version
    $Loader = if ($detected.Count -eq 0) { 'vanilla' } else { $loaderIds[$detected[0].uid] }
    if ($detected.Count -ne 0) { $LoaderVersion = $detected[0].version }
}
if (!$MinecraftVersion) { $MinecraftVersion = $server.minecraftVersion }
if (!$Loader) { $Loader = $pack.loader }
$useSignedRuntime = $MinecraftVersion -cin @('1.21.11', '26.2') -or
    ($MinecraftVersion -ceq '1.21.1' -and ($InstallationProfileUrl -or $LoaderProfileUrl -or
        ($null -ne $existingRuntime -and $server.minecraftVersion -ceq $MinecraftVersion)))
if (!$LoaderVersion -and $Loader -cne 'vanilla') {
    $LoaderVersion = if ($Loader -ceq $pack.loader) { $pack.version }
        elseif (!$useSignedRuntime) { $defaults[$Loader] }
}
$resolvedLoaderVersion = if ($Loader -ceq 'vanilla' -and !$LoaderVersion) { $null } else { $LoaderVersion }
$profileFiles = @{}
$runtime = $null
if ($useSignedRuntime) {
    if (!$InstallationProfileUrl -and $null -ne $existingRuntime -and $server.minecraftVersion -ceq $MinecraftVersion) {
        $InstallationProfileUrl = $existingRuntime['installation']
    }
    if (!$LoaderProfileUrl -and $Loader -cne 'vanilla' -and $null -ne $existingRuntime -and
        $server.minecraftVersion -ceq $MinecraftVersion -and $pack.loader -ceq $Loader -and
        $pack.version -ceq $resolvedLoaderVersion) {
        $LoaderProfileUrl = $existingRuntime['loader']
    }
    if (!$InstallationProfileUrl -or ($Loader -ceq 'vanilla' -and ($LoaderProfileUrl -or $resolvedLoaderVersion)) -or
        ($Loader -cne 'vanilla' -and (!$LoaderProfileUrl -or !$resolvedLoaderVersion))) {
        throw 'Indica el perfil de instalación firmado y, para un cargador, tanto -LoaderVersion como -LoaderProfileUrl.'
    }
    $installation = Resolve-SignedProfile $InstallationProfileUrl 16MB
    $java = if ($MinecraftVersion -ceq '26.2') { 25 } else { 21 }
    if ($installation.schema -ne 1 -or $installation.version -cne $MinecraftVersion -or $installation.javaMajor -ne $java) {
        throw 'El perfil de instalación no corresponde a esta versión y Java.'
    }
    $runtime = [ordered]@{ installation = $InstallationProfileUrl }
    if ($LoaderProfileUrl) {
        $launcher = Resolve-SignedProfile $LoaderProfileUrl 512KB
        if ($launcher.schema -ne 1 -or $launcher.minecraft -cne $MinecraftVersion -or
            $launcher.loader -cne $Loader -or $launcher.version -cne $resolvedLoaderVersion) {
            throw 'El perfil de cargador no corresponde a la combinación elegida.'
        }
        $runtime['loader'] = $LoaderProfileUrl
    }
} elseif ($InstallationProfileUrl -or $LoaderProfileUrl -or !$defaults.ContainsKey($Loader) -or
    $resolvedLoaderVersion -cne $defaults[$Loader] -or
    ($MinecraftVersion -cne '1.21.1' -and !($MinecraftVersion -ceq '1.21' -and $Loader -ceq 'vanilla'))) {
    throw 'Combinación no admitida. Para otros cargadores compatibles de 1.21.1 o para 1.21.11 y 26.2, indica los perfiles firmados.'
}
$runtimeChanged = $server.minecraftVersion -cne $MinecraftVersion -or $pack.loader -cne $Loader -or
    $pack.version -cne $resolvedLoaderVersion -or
    (ConvertTo-Json -InputObject $existingRuntime -Compress) -cne (ConvertTo-Json -InputObject $runtime -Compress)
$server['minecraftVersion'] = $MinecraftVersion
$pack['loader'] = $Loader
$pack['version'] = $resolvedLoaderVersion
if ($null -ne $runtime) { $pack['runtimeProfiles'] = $runtime }
elseif ($pack.Contains('runtimeProfiles')) { $pack.Remove('runtimeProfiles') }
$wasRelease = $pack.Contains('useReleaseAssets') -and $pack.useReleaseAssets -eq $true
$selected = [Collections.Generic.Dictionary[string, IO.FileInfo]]::new([StringComparer]::OrdinalIgnoreCase)
$bundleFiles = [Collections.Generic.Dictionary[string, IO.FileInfo]]::new([StringComparer]::OrdinalIgnoreCase)
$unsupported = [Collections.Generic.List[string]]::new()
$rulesPath = ''
$rules = @()
if (!$PSBoundParameters.ContainsKey('Include')) {
    $rulesPath = if ($IgnoreFile) { (Get-Item -LiteralPath $IgnoreFile).FullName }
        else { Join-Path $root.FullName '.zlauncherignore' }
    $rules = @(
        if (Test-Path -LiteralPath $rulesPath) {
            Assert-LocalPath (Get-Item -LiteralPath $rulesPath)
            Read-IgnoreRules $rulesPath
        }
    )
    foreach ($entry in Get-InstanceFiles $root) {
        Add-InstanceFile $entry.Path $entry.File
    }
} elseif ($IgnoreFile) {
    throw 'Usa -Include o el recorrido con exclusiones, en llamadas separadas.'
}
foreach ($path in $Include) {
    $relative = $path.Replace('\', '/').TrimEnd('/')
    if ($relative -notmatch "\A[\p{L}\p{N}][\p{L}\p{N} ._+()\[\],'-]*(/[\p{L}\p{N}][\p{L}\p{N} ._+()\[\],'-]*)*\z" -or
        @($relative.Split('/') | Where-Object { $_.EndsWith('.') -or $_.EndsWith(' ') }).Count -gt 0) {
        throw "Ruta no admitida: $path."
    }
    $item = Get-Item -LiteralPath (Join-Path $root.FullName $relative)
    Assert-LocalPath $item
    if ($item -is [IO.DirectoryInfo]) {
        foreach ($entry in Get-InstanceFiles $item "$relative/") { Add-InstanceFile $entry.Path $entry.File }
    } else {
        Add-InstanceFile $relative $item
    }
}
if ($unsupported.Count -gt 0) {
    $examples = ($unsupported | Sort-Object -Unique | Select-Object -First 30) -join "`n"
    throw "Quedaron $($unsupported.Count) archivos que ZL no instala. Añade sus rutas o carpetas a .zlauncherignore:`n$examples"
}
if ($Loader -ceq 'vanilla' -and @($selected.Keys | Where-Object { $_.StartsWith('mods/') }).Count -gt 0) {
    throw 'Un perfil Vanilla no puede distribuir JAR en mods/. Excluye los mods o selecciona un cargador compatible.'
}
if ($bundleFiles.Count -gt 8192) { throw 'Los ZIP admiten hasta 8192 archivos extraídos en total.' }
$expanded = 0L
$groups = $bundleFiles.Keys | Sort-Object -CaseSensitive | Group-Object -Property {
    if ($_.Contains('/')) { $_.Split('/')[0] } else { '/' }
}
foreach ($group in $groups) {
    $paths = [Collections.Generic.List[string]]::new()
    $bytes = 0L
    $part = 1
    foreach ($path in $group.Group) {
        $size = $bundleFiles[$path].Length
        $expanded += $size
        if ($size -gt 256MB -or $expanded -gt 2GB) { throw "Tamaño extraído fuera de límite: $path" }
        if ($paths.Count -gt 0 -and $bytes + $size -gt 240MB) {
            New-PackZip $group.Name $part $paths.ToArray()
            $part++
            $paths.Clear()
            $bytes = 0L
        }
        $paths.Add($path)
        $bytes += $size
    }
    New-PackZip $group.Name $part $paths.ToArray()
}
if ($selected.Count -gt 512) { throw 'ZL admite hasta 512 descargas entre archivos individuales y ZIP.' }

$expectedPrefix = "https://github.com/$repository/releases/download"
$changed = !$wasRelease -or $runtimeChanged -or $authorizationChanged
$total = 0L
foreach ($folder in $categories.Keys) {
    $category = $categories[$folder]
    $previous = @{}
    if ($pack.Contains($category.Field) -and $null -ne $pack[$category.Field]) {
        foreach ($record in $pack[$category.Field]) { $previous[$record.file] = $record }
    }
    $records = @(
        foreach ($path in ($selected.Keys | Sort-Object -CaseSensitive)) {
            if (!$path.StartsWith("$folder/", [StringComparison]::Ordinal)) { continue }
            $name = $path.Substring($folder.Length + 1)
            $file = $selected[$path]
            Assert-LocalPath (Get-Item -LiteralPath $file.FullName)
            $size = $file.Length
            $total += $size
            if ($size -lt 1 -or $size -gt 256MB -or $total -gt 2GB) {
                throw "Tamaño fuera de los límites de ZL: $path"
            }
            $hash = (Get-FileHash -LiteralPath $file.FullName).Hash.ToLowerInvariant()
            $asset = "$($category.Asset)-$hash$($file.Extension)"
            $pattern = '^' + [regex]::Escape("$expectedPrefix/$ServerId-") + '[a-f0-9]{32}/' + [regex]::Escape($asset) + '$'
            $prior = $previous[$name]
            if ($wasRelease -and $null -ne $prior -and $prior.file -ceq $name -and
                $prior.size -eq $size -and $prior.sha256 -ieq $hash -and $prior.url -cmatch $pattern) {
                if ($folder -ceq 'bundles') { [IO.File]::Delete($file.FullName) }
                $prior
                continue
            }
            $changed = $true
            $staged = Join-Path $assetsPath $asset
            if (!(Test-Path -LiteralPath $staged)) {
                [IO.File]::Copy($file.FullName, $staged)
                if ((Get-Item -LiteralPath $staged).Length -ne $size -or
                    (Get-FileHash -LiteralPath $staged).Hash -ine $hash) {
                    throw "El archivo cambió mientras se preparaba: $path"
                }
            }
            if ($folder -ceq 'bundles') { [IO.File]::Delete($file.FullName) }
            [ordered]@{ file = $name; url = "$expectedPrefix/$tag/$asset"; size = $size; sha256 = $hash }
        }
    )
    if ($records.Count -ne $previous.Count) { $changed = $true }
    if ($folder -ceq 'root') {
        if ($records.Count -gt 0) { $pack[$category.Field] = $records[0] }
        elseif ($pack.Contains($category.Field)) { $pack.Remove($category.Field) }
    } else { $pack[$category.Field] = $records }
}
$pack['useReleaseAssets'] = $true
if (!$changed) {
    Write-Host 'Sin cambios respecto al catálogo firmado.'
    return
}

$prepared = Join-Path $work 'catalog.json'
$catalog | ConvertTo-Json -Depth 8 | Set-Content -Encoding utf8NoBOM -LiteralPath $prepared
$publicKey = & (Join-Path $PSScriptRoot 'Sign-Catalog.ps1') -Catalog $prepared
if ($publicKey -cne $trustedKey) { throw 'La clave local no es la que usa ZL.' }
$null = Read-VerifiedCatalog $prepared
$uploads = @(Get-ChildItem -LiteralPath $assetsPath -File | ForEach-Object FullName)
$optionsStatus = if ($bundleFiles.ContainsKey('options.txt')) { 'incluido' } else { 'omitido' }
Write-Host "Runtime del catálogo: Minecraft $MinecraftVersion, $Loader $LoaderVersion."
Write-Host "Selección: $($pack.mods.Count) mods, $($pack.resourcePacks.Count) paquetes de recursos, $($pack.shaderPacks.Count) ZIP de shaders y $($bundleFiles.Count) archivos en $($pack.bundles.Count) ZIP de distribución. options.txt: $optionsStatus."
Write-Host "Catálogo firmado preparado en $work. Archivos nuevos o modificados: $($uploads.Count). Tamaño de todas las descargas: $total bytes."
if (!$Publish) { return }

Copy-Item -LiteralPath $prepared -Destination (Join-Path $CatalogDirectory 'catalog.json')
Copy-Item -LiteralPath "$prepared.sig" -Destination (Join-Path $CatalogDirectory 'catalog.json.sig')
$paths = @('catalog.json', 'catalog.json.sig')
if ($profileFiles.Count -ne 0) {
    $profileTarget = (New-Item -ItemType Directory -Path (Join-Path $CatalogDirectory 'profiles') -Force).FullName
    foreach ($file in $profileFiles.Keys) {
        $path = $profileFiles[$file]
        $target = Join-Path $profileTarget $file
        if ($path -ine $target) {
            Copy-Item -LiteralPath $path -Destination $target
            Copy-Item -LiteralPath "$path.sig" -Destination "$target.sig"
        }
        $paths += @("profiles/$file", "profiles/$file.sig")
    }
}
Invoke-Checked git (@('-C', $CatalogDirectory, 'add', '--') + $paths) | Out-Host
Invoke-Checked git @('-C', $CatalogDirectory, 'commit', '-m', "Actualizar modpack $ServerId ($tag)") | Out-Host
if ($uploads.Count -gt 0) {
    $arguments = @('release', 'create', $tag, '--repo', $repository, '--draft', '--latest=false',
        '--target', $baseCommit, '--title', "$($server.name) $tag", '--notes', 'Archivos nuevos o modificados del modpack.')
    Invoke-Checked gh ($arguments + $uploads) | Out-Host
    Invoke-Checked gh @('release', 'edit', $tag, '--repo', $repository, '--draft=false', '--latest=false') | Out-Host
}
Invoke-Checked git @('-C', $CatalogDirectory, 'push', '--', $remote, 'HEAD:refs/heads/main') | Out-Host
