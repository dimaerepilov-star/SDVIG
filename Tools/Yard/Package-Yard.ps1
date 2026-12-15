#requires -Version 7.0

param(
    [ValidateSet('0.1', '0.2', '0.3', '0.4', '0.5', '0.6', '0.7', '0.8', '0.8.1', '0.8.2', '0.9', '0.9.1', '1.0-alpha', '1.1.0-alpha', '1.9.0-beta', '1.9.1-beta', '1.9.2-beta','1.9.3-beta','1.9.3-beta.1','1.9.3-beta.2','1.9.3-beta.3')]
    [string]$Version = '1.9.3-beta.3',
    [string]$OutputDirectory = 'artifacts'
)

$ErrorActionPreference = 'Stop'
$project = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$networked = $Version -ne '0.1'
$modern = $Version -in '1.1.0-alpha','1.9.0-beta','1.9.1-beta','1.9.2-beta','1.9.3-beta','1.9.3-beta.1','1.9.3-beta.2','1.9.3-beta.3'
$campaign = $modern -or $Version -in '0.7','0.8','0.8.1','0.8.2','0.9','0.9.1','1.0-alpha'
$stage = switch ($Version) {
    '0.1' { '.local/yard' }
    '0.4' { '.local/yard-04' }
    '0.5' { '.local/yard-05' }
    '0.6' { '.local/yard-06' }
    '0.7' { '.local/yard-07' }
    '0.8' { '.local/yard-08' }
    '0.8.1' { '.local/yard-081' }
    '0.8.2' { '.local/yard-082' }
    '0.9' { '.local/yard-09' }
    '0.9.1' { '.local/yard-091' }
    '1.0-alpha' { '.local/yard-alpha' }
    '1.1.0-alpha' { '.local/beta-dev/unity110' }
    '1.9.0-beta' { '.local/beta-dev/unity190' }
    '1.9.1-beta' { '.local/beta-dev/unity191' }
    '1.9.2-beta' { '.local/beta-dev/unity192' }
    '1.9.3-beta' { '.local/beta-dev/unity193' }
    '1.9.3-beta.1' { '.local/beta-dev/unity193fix' }
    '1.9.3-beta.2' { '.local/beta-dev/unity193b2' }
    '1.9.3-beta.3' { '.local/beta-dev/unity193b3' }
    default { '.local/yard-net' }
}
$build = Join-Path $project $(if ($modern) { $stage } else { "$stage-play" })
if ($modern) {
    $playerVersion = (Get-Item (Join-Path $build 'SdvigYard.exe')).VersionInfo.ProductVersion
    $serverVersion = (Get-Item (Join-Path $project "$stage-server/Sdvig.dll")).VersionInfo.ProductVersion
    if ($serverVersion.Split('+')[0] -ne $Version) { throw "Версия сервера $serverVersion не совпадает с $Version" }
    Write-Output "Версия Unity Player $playerVersion / сервера $serverVersion"
}
$artifacts = Join-Path $project $OutputDirectory
$name = "Sdvig-Yard17-${Version}-win-x64"
$release = Join-Path $artifacts $name
$archive = Join-Path $artifacts "$name.zip"

foreach ($outputPath in @($release, $archive)) {
    if (Test-Path -LiteralPath $outputPath) {
        throw "Выход уже существует. Выберите свободное место перед повторной упаковкой. $outputPath"
    }
}

$runtimeFiles = @('SdvigYard.exe', 'UnityPlayer.dll', 'UnityCrashHandler64.exe')
$runtimeDirectories = @('SdvigYard_Data', 'MonoBleedingEdge', 'D3D12')
foreach ($required in $runtimeFiles) {
    if (!(Test-Path -LiteralPath (Join-Path $build $required) -PathType Leaf)) {
        throw "В сборке отсутствует файл $required"
    }
}
foreach ($required in $runtimeDirectories) {
    if (!(Test-Path -LiteralPath (Join-Path $build $required) -PathType Container)) {
        throw "В сборке отсутствует каталог $required"
    }
}

$rootFiles = @(
    $(if ($modern) { 'Tools/Yard/Launch/Travel/README.txt' } elseif ($campaign) { 'Tools/Yard/Launch/Campaign/README.txt' } else { 'UnityYard/README.txt' })
    'UnityYard/ASSETS.md'
    'UnityYard/Assets/Sdvig/Art/RussoOne-LICENSE.txt'
)
if ($modern) {
    $rootFiles += 'Tools/Yard/Launch/Travel/Coop.cmd','Tools/Yard/Launch/Travel/COOP.txt'
    foreach ($entry in @('Start','Join','Start-Server','Start-Server-17005','Yard-Only','Import-0.7')) {
        $rootFiles += "Tools/Yard/Launch/Campaign/$entry.cmd"
    }
}
elseif ($campaign) {
    if ($Version -in '0.8','0.8.1','0.8.2','0.9','0.9.1','1.0-alpha') { $rootFiles += 'Tools/Yard/Launch/Campaign/Import-0.7.cmd' }
    if ($Version -eq '1.0-alpha') {
        $rootFiles += 'Tools/Yard/Launch/Campaign/Coop.cmd'
        $rootFiles += 'Tools/Yard/Launch/Campaign/COOP.txt'
    }
    foreach ($entry in @('Start','Start-17005','Join','Start-Server','Start-Server-17005','LAN','LAN-17005','Yard-Only')) {
        $rootFiles += "Tools/Yard/Launch/Campaign/$entry.cmd"
    }
}
elseif ($networked) {
    $rootFiles += @(
        'Tools/Yard/Launch/Start-Coop.cmd'
        'Tools/Yard/Launch/Start-Server.cmd'
        'Tools/Yard/Launch/LAN.cmd'
    )
    if ($Version -in '0.5','0.6') {
        $rootFiles += @(
            'Tools/Yard/Launch/Start-Coop-17005.cmd'
            'Tools/Yard/Launch/Start-Server-17005.cmd'
            'Tools/Yard/Launch/LAN-17005.cmd'
        )
    }
}
$files = [Collections.Generic.Dictionary[string, string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($path in $rootFiles) {
    $item = Get-Item -LiteralPath (Join-Path $project $path)
    if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Ожидался обычный файл. $path"
    }
    $files.Add($item.Name, $item.FullName)
}

foreach ($item in Get-ChildItem -LiteralPath $build -Recurse -Force -File) {
    $relative = [IO.Path]::GetRelativePath($build, $item.FullName).Replace('\', '/')
    $top = $relative.Split('/')[0]
    if ($top -notin $runtimeFiles -and $top -notin $runtimeDirectories) { continue }
    # Keep MonoBleedingEdge/etc/mono/*/settings.map. These are runtime configuration files.
    if ($relative -match '(^|/)(YardProof[^/]*|[^/]*DoNotShip[^/]*|Logs?|Tests?)(/|$)' -or
        $relative -match '\.(pdb|mdb|dbg|debug|dmp|ilk|log(\.[^/]+)?|Tests?\.dll)$' -or
        ($relative -like '*.map' -and $relative -notlike 'MonoBleedingEdge/etc/mono/*/settings.map')) {
        continue
    }
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "В сборке обнаружена ссылка. $relative"
    }
    $files.Add($relative, $item.FullName)
}

if ($networked) {
    $serverBuild = Join-Path $project "$stage-server"
    $serverFiles = @('Sdvig.exe', 'Sdvig.deps.json', 'Sdvig.runtimeconfig.json')
    foreach ($required in ($serverFiles + @('Sdvig.dll', 'coreclr.dll', 'hostfxr.dll'))) {
        if (!(Test-Path -LiteralPath (Join-Path $serverBuild $required) -PathType Leaf)) {
            throw "В публикации сервера отсутствует файл $required"
        }
    }

    foreach ($item in Get-ChildItem -LiteralPath $serverBuild -Force -File) {
        # The browser client is embedded in Sdvig.dll. The publish directory supplies only the app and .NET runtime.
        if ($item.Name -notin $serverFiles -and ($item.Extension -ne '.dll' -or
            $item.Name -match '(^|[.])(Tests?|TestPlatform|TestHost|TestAdapter)([.]|$)|^(xunit|nunit|mstest)')) {
            continue
        }
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "В публикации сервера обнаружена ссылка. $($item.Name)"
        }
        $files.Add("Server/$($item.Name)", $item.FullName)
    }
}

if (!(Test-Path -LiteralPath $artifacts -PathType Container)) {
    New-Item -Path $artifacts -ItemType Directory | Out-Null
}
New-Item -Path $release -ItemType Directory | Out-Null
foreach ($directory in $runtimeDirectories) {
    [IO.Directory]::CreateDirectory((Join-Path $release $directory)) | Out-Null
}
$expected = [Collections.Generic.Dictionary[string, long]]::new([StringComparer]::Ordinal)
foreach ($file in $files.GetEnumerator()) {
    $destination = Join-Path $release $file.Key
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination)) | Out-Null
    [IO.File]::Copy($file.Value, $destination)
    $expected.Add("$name/$($file.Key)", (Get-Item -LiteralPath $destination).Length)
}

[IO.Compression.ZipFile]::CreateFromDirectory($release, $archive, [IO.Compression.CompressionLevel]::Optimal, $true)
$zip = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    foreach ($entry in $zip.Entries) {
        if (!$entry.FullName.StartsWith("$name/", [StringComparison]::Ordinal)) {
            throw "В ZIP обнаружен лишний корень. $($entry.FullName)"
        }
        if (!$entry.Name) {
            continue
        }
        if (!$expected.ContainsKey($entry.FullName) -or $expected[$entry.FullName] -ne $entry.Length) {
            throw "В ZIP обнаружен лишний файл или неверный размер. $($entry.FullName)"
        }
        $expected.Remove($entry.FullName) | Out-Null
    }
    if ($expected.Count) {
        throw "В ZIP отсутствуют файлы. $($expected.Keys -join ', ')"
    }
}
finally {
    $zip.Dispose()
}

$size = (Get-Item -LiteralPath $archive).Length
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
Write-Output "Архив $archive"
Write-Output "Размер в байтах $size"
Write-Output "SHA256 $hash"
