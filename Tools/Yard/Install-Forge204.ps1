#requires -Version 5.1
param([Parameter(Mandatory)][string]$Destination, [switch]$VerifyOnly)
$ErrorActionPreference = 'Stop'
$Destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
$payload = Join-Path $PSScriptRoot 'Files'
$manifest = Join-Path $PSScriptRoot 'release.json'
$release = Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
function Assert-Tree($Root, $Entries, [switch]$Exact) {
    $expected = @{}
    foreach ($entry in $Entries) {
        $name = $entry.path
        if ($name -match '(^|/)\.\.?(/|$)|[:\\]|^/' -or $expected.ContainsKey($name)) { throw "Invalid path $name" }
        $expected[$name] = $true
        $file = Join-Path $Root $name
        if ((Get-FileHash -LiteralPath $file).Hash -ne $entry.sha256) { throw "Wrong hash $name" }
    }
    if ($Exact -and @(Get-ChildItem -LiteralPath $Root -Force -File -Recurse).Count -ne $expected.Count) {
        throw 'Unexpected payload file'
    }
}
Assert-Tree $payload $release.files -Exact
if ($VerifyOnly) { return }
$installed = Join-Path $Destination 'release.json'
$source = Join-Path $PSScriptRoot 'source.json'
if ($release.version -eq '2.0.4') {
    if ((Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath $source).Hash) { throw 'Wrong patch base' }
    $base = Get-Content -LiteralPath $source -Raw -Encoding UTF8 | ConvertFrom-Json
    Assert-Tree $Destination $base.files
    $old = @{}
    foreach ($item in $base.files) { $old[$item.path] = $item.sha256 }
    foreach ($item in $release.files) {
        if (!$old.ContainsKey($item.path) -and (Test-Path -LiteralPath (Join-Path $Destination $item.path))) { throw "File collision $($item.path)" }
    }
} else {
    if ((Test-Path -LiteralPath $Destination) -and (Get-ChildItem -LiteralPath $Destination -Force)) { throw 'Choose an empty directory' }
    $old = @{}
}
$backup = "$Destination.rollback-$([guid]::NewGuid().ToString('N'))"
$written = @()
$moved = @()
try {
    foreach ($item in @($release.files) + @([pscustomobject]@{path='release.json';sha256='manifest'})) {
        $name = $item.path
        if ($old[$name] -eq $item.sha256) { continue }
        $target = Join-Path $Destination $name
        [IO.Directory]::CreateDirectory((Split-Path $target)) | Out-Null
        if (Test-Path -LiteralPath $target) {
            $saved = Join-Path $backup $name
            [IO.Directory]::CreateDirectory((Split-Path $saved)) | Out-Null
            [IO.File]::Move($target,$saved)
            $moved += $name
        }
        $from = if ($name -eq 'release.json') { $manifest } else { Join-Path $payload $name }
        $written += $target
        [IO.File]::Copy($from,$target)
    }
    Assert-Tree $Destination $release.files
} catch {
    foreach ($file in $written) { [IO.File]::Delete($file) }
    foreach ($name in $moved) { [IO.File]::Move((Join-Path $backup $name),(Join-Path $Destination $name)) }
    throw
}
Write-Output "Installed $($release.version) in $Destination"

