#requires -Version 7.0
param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Build,
      [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Seed,
      [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run,
      [string[]]$Modes=@('map','mapraid','comms','commsraid','commswall','commsfar','commslink','commsdead','commsnorelay'))
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$out=(New-Item -ItemType Directory "artifacts/UI06/$Run").FullName
"$(Get-Date -Format o) 1024 MiB manifest and source scan plus concurrent builds and players, total 49152 MiB TEMP=$env:TEMP"|Set-Content "$out/storage.log"
& "$HOME/.codex/tools/headroom-venv/Scripts/python.exe" -B .forge/roles/storage.py check --root $root --peak-mib 49152 --path $env:TEMP |Add-Content "$out/storage.log"
$code=$LASTEXITCODE
"exit=$code"|Add-Content "$out/storage.log"
if($code){throw 'Storage gate'}
$hashes=foreach($id in $Build,$Seed){
    foreach($name in 'revision','after'){(Get-FileHash "artifacts/UI06/$id/$name.sha256").Hash}
}
if(@($hashes|Sort-Object -Unique).Count -ne 1){throw 'Mixed revisions'}
$hashes[0]|Set-Content "$out/revision.txt"
$files=Get-ChildItem UnityYard/Assets -Recurse -Filter *.cs
$bad=$files|Select-String 'BeginScrollView|EndScrollView|[sS]croll[Bb]ar|[sS]croll[Tt]humb'
$bad|Out-File "$out/legacy.txt"
$sites=$files|Select-String 'CampaignScroll05\.(Begin|End)\('
$sites|ForEach-Object {"$($_.Filename):$($_.LineNumber) $($_.Line.Trim())"}|Set-Content "$out/sites.txt"
"Files=$($files.Count) legacy=$(@($bad).Count)"|Set-Content "$out/scan.txt"
foreach($mode in $Modes){
    $id="$Run-$mode"
    try{
        & "$PSScriptRoot/Clients.ps1" -Run $id -Build $Build -Seed $Seed -Mode $mode
        "$id complete"|Tee-Object -FilePath "$out/status.txt" -Append
    }catch{
        "$id failed $_"|Tee-Object -FilePath "$out/status.txt" -Append
        if($_ -match 'Storage gate'){throw}
    }
    $dir="$root/artifacts/UI06/$id"
    if(Get-ChildItem "$dir/pair" -Filter *.png -Recurse -ErrorAction SilentlyContinue){
        & "$PSScriptRoot/../UI05/Palette.ps1" -Frames "$dir/pair" -OutDir $dir -PeakMiB 49152 | Out-File "$dir/palette.txt"
    }
}

