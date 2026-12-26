param([string]$Run="storage08")
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
if($Run -notmatch '^[a-z0-9_-]+$'){throw 'run'}
$out=(New-Item -ItemType Directory "artifacts/UI05/scroll-$Run").FullName
"$(Get-Date -Format o) source scan, PNG hashes 256 MiB + concurrent jobs peak 49152 MiB TEMP=$env:TEMP"|Set-Content "$out/storage.log"
& "$HOME/.codex/tools/headroom-venv/Scripts/python.exe" -B .forge/roles/storage.py check --root $root --peak-mib 49152 --path $env:TEMP |Add-Content "$out/storage.log"
$code=$LASTEXITCODE
"exit=$code"|Add-Content "$out/storage.log"
if($code){throw 'storage'}
$files=Get-ChildItem UnityYard/Assets -Recurse -Filter *.cs
$bad=$files|Select-String 'BeginScrollView|EndScrollView|[sS]croll[Bb]ar|[sS]croll[Tt]humb'
$bad|Out-File "$out/legacy.txt"
if($bad){throw 'Visible scroll control'}
$sites=$files|Select-String 'CampaignScroll05\.(Begin|End)\('
$sites|ForEach-Object {"$($_.Filename):$($_.LineNumber) $($_.Line.Trim())"}|Set-Content "$out/sites.txt"
"Files=$($files.Count) Begin=$(@($sites|Where-Object Line -Match '\.Begin').Count) End=$(@($sites|Where-Object Line -Match '\.End').Count)"|Set-Content "$out/scan.txt"
$dir="artifacts/UI05/$Run/pair/1"
$frames=@('artifacts/UI04/p12/pair/1/CampaignProof/own.png')
foreach($frame in 'scroll-start','scroll-end','help-start','help-end','amount-slider'){$frames+="$dir/CampaignProof/$frame.png"}
Get-FileHash $frames |Export-Csv "$out/frames.csv" -NoTypeInformation
Select-String -Path "$dir/storage.log" -Pattern 'PASS .*row|PASS .*scroll|PASS .*focus|PASS .*cancel|PASS .*wheel|PASS .*regulator|PASS .*section|\[Scroll05\]'|ForEach-Object {$_.Line}|Set-Content "$out/results.txt"
& ./Tools/Yard/UI05/Palette.ps1 -Frames "$dir/CampaignProof" -OutDir $out -PeakMiB 49152
