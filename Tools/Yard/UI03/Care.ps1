#requires -Version 7.0
param([Parameter(Mandatory)][ValidatePattern('^f12[a-z0-9_-]+$')][string]$Run,
      [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Build,
      [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Seed,
      [ValidateSet('29','299','30','301','31','wall','0','1','2','3','empty','exit','limb','control','revive','nodefib','repeat')]
      [string[]]$Cases=@('29','299','30','301','31','wall','0','1','2','3','empty','exit'))
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$cycle=(Get-Content .forge/handoff.json -Raw|ConvertFrom-Json).cycle_id
if($cycle -ne '5920cc9849584cecb6994be1da478400'){throw 'Wrong cycle'}
$scratch="$root/artifacts/ForgeScratch/$cycle"
$game="$scratch/$Build/Game"
$runner=Get-ChildItem "$scratch/$Seed/net/bin" -Recurse -Filter Sdvig.Tests.dll | Select-Object -First 1
if(!$runner){throw 'Missing tests'}
. "$root/Tools/Yard/Hidden203.ps1"
function Confirm-CareSpace([string]$Step){
    "$(Get-Date -Format o) $Step TEMP=$env:TEMP peak MiB 49152 (4096 fixture, player and evidence, 45056 concurrent builds and tests)" | Add-Content "$out/storage.log"
    $result=& "$PSHOME/../../python/python.exe" -B .forge/roles/storage.py check --root $root --path $env:TEMP --peak-mib 49152
    $code=$LASTEXITCODE
    $result,"exit=$code" | Add-Content "$out/storage.log"
    if($code){throw 'Storage gate'}
}
$failed=@()
foreach($variant in $Cases){
    $out=(New-Item -ItemType Directory "$root/artifacts/UI03/$Run-$variant").FullName
    Confirm-CareSpace inputs
    Get-FileHash $runner.FullName,"$game/Server/Sdvig.dll","$game/SdvigYard_Data/Managed/Assembly-CSharp.dll","$root/artifacts/UI03/$Build/revision.sha256" | Format-List | Out-File "$out/inputs.txt"
    $port=Get-Random -Minimum 22000 -Maximum 47000
    Confirm-CareSpace fixture
    dotnet $runner.FullName --ui03-world "$out/TestData" $port $variant *> "$out/world.log"
    if($LASTEXITCODE){$failed+=$variant;Write-Warning "Fixture failed $variant";continue}
    $log="$out/client.log"
    $options="-force-d3d11 -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -campaignTest ui03-medic -careCase $variant -testPort $port -yardProfileProof ui02 --settings-root `"$out`" -logFile `"$log`""
    $options | Add-Content "$out/inputs.txt"
    Confirm-CareSpace player
    $client=[Hidden203]::Start("$game/SdvigYard.exe",$options,$out,$true)
    try{
        if(!$client.WaitForExit(120000) -or $client.ExitCode -or !(Select-String -Quiet -SimpleMatch '[Campaign] complete' $log)){
            $failed+=$variant
            Write-Warning "Failed $variant"
        }else{Write-Output "PASS $variant"}
    }finally{if(!$client.HasExited){$client.Kill($true)}}
}
if($failed.Count){throw "Care cases failed $failed"}
