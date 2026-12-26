param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Seed,
[Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run)
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$cycle='a2e792315bc44dc9a884a59560f0d192'
if((Get-Content .forge/handoff.json -Raw|ConvertFrom-Json).cycle_id -ne $cycle){throw 'Wrong cycle'}
$out=(New-Item -ItemType Directory "$root/artifacts/UI08/$Run").FullName
$runner="$root/artifacts/ForgeScratch/$cycle/$Seed/net/bin/Sdvig.Tests/release/Sdvig.Tests.dll"
function Confirm-Space {
    "$(Get-Date -Format o) $case TEMP=$env:TEMP peak MiB 49152 (8192 temp and output,40960 concurrent clients/builds)"|Add-Content "$out/storage.log"
    & "$HOME/.codex/tools/headroom-venv/Scripts/python.exe" -B .forge/roles/storage.py check --root $root --peak-mib 49152 --path $env:TEMP |Add-Content "$out/storage.log"
    $code=$LASTEXITCODE
    "exit=$code"|Add-Content "$out/storage.log"
    if($code){throw 'Storage gate'}
    Get-FileHash $runner|Format-List|Out-File "$out/runner.txt"
}
foreach($case in 'review16return','review16return2','review16b17return'){
    Confirm-Space
    $dir=(New-Item -ItemType Directory "$out/$case").FullName
    $pair="$root/artifacts/UI05/$case/pair"
    if(Get-ChildItem "$pair/world.json.sqlite-*"){throw 'SQLite sidecars'}
    $files=@("$pair/world.json","$pair/world.json.sqlite","$pair/fixture.json")
    $before=Get-FileHash -LiteralPath $files
    $before|Export-Csv "$dir/before.csv"
    Copy-Item -LiteralPath $files -Destination $dir
    Confirm-Space
    dotnet $runner --ui05-restore $dir *> "$dir/restore.log"
    $code=$LASTEXITCODE
    "$case exit=$code"|Tee-Object -FilePath "$out/status.txt" -Append
    Confirm-Space
    $after=Get-FileHash -LiteralPath $files
    $after|Export-Csv "$dir/after.csv"
    if(Compare-Object $before $after -Property Hash,Path){throw 'Source changed'}
}

