param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Seed,
[Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run,
[string[]]$Cases=@('ui05-storage','ui05-coop','return203'))
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$cycle='888409802f91405fbc29d3a83f57eb11'
if((Get-Content .forge/handoff.json -Raw|ConvertFrom-Json).cycle_id -ne $cycle){throw 'Wrong cycle'}
$out=(New-Item -ItemType Directory "$root/artifacts/UI07/$Run").FullName
$runner="$root/artifacts/ForgeScratch/$cycle/$Seed/net/bin/Sdvig.Tests/release/Sdvig.Tests.dll"
foreach($case in $Cases){
    if($case -notin 'stock','trade','ui07-garage','ui07','ui06-comms','ui06-atlas','ui05-storage','ui05-coop','return203','raid-loop','refactor','ui04-inventory','ui04-search','ui05-extra','ui05-join'){throw 'Unknown case'}
    "$(Get-Date -Format o) $case TEMP=$env:TEMP peak MiB 49152 (8192 temp and output,40960 concurrent clients/builds)"|Add-Content "$out/storage.log"
    & "$HOME/.codex/tools/headroom-venv/Scripts/python.exe" -B .forge/roles/storage.py check --root $root --peak-mib 49152 --path $env:TEMP |Add-Content "$out/storage.log"
    $code=$LASTEXITCODE
    "exit=$code"|Add-Content "$out/storage.log"
    if($code){throw 'Storage gate'}
    Get-FileHash $runner|Format-List|Out-File "$out/runner.txt"
    dotnet $runner "--$case" *> "$out/$case.log"
    "$case exit=$LASTEXITCODE"|Tee-Object -FilePath "$out/status.txt" -Append
}
