param([switch]$Portable)

$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_CLI_USE_MSBUILD_SERVER = '0'
$env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot '.local'
$project = Join-Path $PSScriptRoot 'Sdvig.csproj'
# A portable build has its own runtime, port and world. Never update an existing release in place.
if ($Portable) {
    $version = [Version]([xml](Get-Content -Raw -LiteralPath $project)).Project.PropertyGroup.Version
    $label = if ($version.Build -gt 0) { $version.ToString() } else { $version.ToString(2) }
    $release = Join-Path $PSScriptRoot "artifacts\Sdvig-$label-win-x64"
    $archive = "$release.zip"
    if ((Test-Path -LiteralPath $release) -or (Test-Path -LiteralPath $archive)) {
        throw "Release $label already exists. Existing files and saves were left untouched."
    }
    $work = Join-Path $PSScriptRoot ".local\portable-$label"
    $stage = Join-Path $work 'package'
    $runtime = Join-Path $stage 'Play'
    if (Test-Path -LiteralPath $stage) { throw "Staging folder is occupied: $stage" }
    if (!$env:NUGET_PACKAGES) { $env:NUGET_PACKAGES = Join-Path $HOME '.nuget\packages' }
    dotnet publish $project -c Release -r win-x64 --self-contained true --disable-build-servers -p:UseSharedCompilation=false -p:DebugType=None --artifacts-path $work -o $runtime
    if ($LASTEXITCODE -ne 0) { throw 'Portable publish failed' }
    foreach ($name in 'Start.cmd','LAN.cmd','README.md') {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $stage
    }
    $config = Get-Content -Raw -LiteralPath (Join-Path $runtime 'Sdvig.runtimeconfig.json') | ConvertFrom-Json
    foreach ($fx in $config.runtimeOptions.includedFrameworks) {
        $pack = Join-Path $env:NUGET_PACKAGES "$($fx.name.ToLowerInvariant()).runtime.win-x64\$($fx.version)"
        foreach ($notice in 'LICENSE.txt','THIRD-PARTY-NOTICES.txt') {
            Copy-Item -LiteralPath (Join-Path $pack $notice) -Destination (Join-Path $stage "$($fx.name)-$notice")
        }
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $files = Get-ChildItem -LiteralPath $stage -Recurse -File -Force
    $zip = [IO.Compression.ZipFile]::Open($archive,'Create')
    try {
        foreach ($file in $files) {
            $entry = $file.FullName.Substring($stage.Length+1).Replace('\','/')
            if ($entry -notmatch '^(Start\.cmd|LAN\.cmd|README\.md|Microsoft\.(NETCore|AspNetCore)\.App-(LICENSE|THIRD-PARTY-NOTICES)\.txt|Play/([^/]+\.dll|Sdvig\.(deps|runtimeconfig|staticwebassets\.endpoints)\.json|Sdvig\.exe|createdump\.exe|web\.config))$') {
                throw "Unexpected file in package: $entry"
            }
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$entry,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $zip.Dispose() }
    [IO.Compression.ZipFile]::ExtractToDirectory($archive,$release)
    foreach ($file in $files) {
        $copy = Join-Path $release $file.FullName.Substring($stage.Length+1)
        if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $copy).Hash) {
            throw "File verification failed: $copy"
        }
    }
    Write-Host "Verified $($files.Count) files. Ready: $archive"
    return
}

$output = Join-Path $PSScriptRoot 'artifacts\publish'
$play = Join-Path $PSScriptRoot 'Play'
dotnet publish $project -c Release -o $output --disable-build-servers -p:UseSharedCompilation=false -p:DebugType=None
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
if (Get-Process -Name Sdvig -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $play 'Sdvig.exe') }) {
    throw 'Close the running game server before updating Play.'
}
New-Item -ItemType Directory -Force -Path $play | Out-Null
foreach ($file in 'Sdvig.exe','Sdvig.dll','Sdvig.deps.json','Sdvig.runtimeconfig.json','Sdvig.staticwebassets.endpoints.json','web.config') {
    Copy-Item -LiteralPath (Join-Path $output $file) -Destination $play -Force
}
Write-Host "Ready: $PSScriptRoot\Start.cmd"
