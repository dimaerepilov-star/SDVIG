param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Seed,
[Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run,
[string[]]$Cases=@('ui05-storage','ui05-coop','return203'))
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$cycle='a2e792315bc44dc9a884a59560f0d192'
if((Get-Content .forge/handoff.json -Raw|ConvertFrom-Json).cycle_id -ne $cycle){throw 'Wrong cycle'}
$out=(New-Item -ItemType Directory "$root/artifacts/UI08/$Run").FullName
$runner="$root/artifacts/ForgeScratch/$cycle/$Seed/net/bin/Sdvig.Tests/release/Sdvig.Tests.dll"
$failed=@()
foreach($case in $Cases){
    if($case -notin 'ui08','ui08-patrol','stock','trade','ui07-garage','ui07','ui06-comms','ui06-atlas','ui05-storage','ui05-coop','return203','raid-loop','refactor','ui04-inventory','ui04-search','ui05-extra','ui05-join'){throw 'Unknown case'}
    "$(Get-Date -Format o) $case TEMP=$env:TEMP peak MiB 49152 (8192 temp and output,40960 concurrent clients/builds)"|Add-Content "$out/storage.log"
    & "$HOME/.codex/tools/headroom-venv/Scripts/python.exe" -B .forge/roles/storage.py check --root $root --peak-mib 49152 --path $env:TEMP |Add-Content "$out/storage.log"
    $code=$LASTEXITCODE
    "exit=$code"|Add-Content "$out/storage.log"
    if($code){throw 'Storage gate'}
    Get-FileHash $runner|Format-List|Out-File "$out/runner.txt"
    dotnet $runner "--$case" *> "$out/$case.log"
    if($LASTEXITCODE){$failed+=$case}
    "$case exit=$LASTEXITCODE"|Tee-Object -FilePath "$out/status.txt" -Append
}
if($failed.Count){throw "Failed cases: $failed"}
