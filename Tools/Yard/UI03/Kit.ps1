#requires -Version 7.0
param([Parameter(Mandatory)][ValidatePattern('^(kit|wheel|hit)[a-z0-9_-]+$')][string]$Run,
      [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Build,
      [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Seed,[switch]$Wheel,[switch]$Hit)
$ErrorActionPreference='Stop'
if($Wheel -and $Hit){throw 'Choose one scenario'}
$scenario=if($Hit){'hit'}elseif($Wheel){'wheel'}else{'kit'}
if(!$Run.StartsWith($scenario)){throw 'Run name must start with the scenario name'}
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$cycle=(Get-Content .forge/handoff.json -Raw|ConvertFrom-Json).cycle_id
if($cycle -ne '5920cc9849584cecb6994be1da478400'){throw 'Wrong cycle'}
$scratch="$root/artifacts/ForgeScratch/$cycle"
$game="$scratch/$Build/Game"
$runner=Get-ChildItem "$scratch/$Seed/net/bin" -Recurse -Filter Sdvig.Tests.dll | Select-Object -First 1
if(!$runner){throw 'Missing tests'}
. "$root/Tools/Yard/Hidden203.ps1"
function Confirm-KitSpace([string]$Step){
    "$(Get-Date -Format o) $Step TEMP=$env:TEMP peak MiB 49152 (4096 fixture, player and evidence, 45056 concurrent builds and tests)" | Add-Content "$out/storage.log"
    $result=& "$PSHOME/../../python/python.exe" -B .forge/roles/storage.py check --root $root --path $env:TEMP --peak-mib 49152
    $code=$LASTEXITCODE
    $result,"exit=$code" | Add-Content "$out/storage.log"
    if($code){throw 'Storage gate'}
}

$out=(New-Item -ItemType Directory "$root/artifacts/UI03/$Run").FullName
Confirm-KitSpace inputs
Get-FileHash $runner.FullName,"$game/Server/Sdvig.dll","$game/SdvigYard_Data/Managed/Assembly-CSharp.dll","$root/artifacts/UI03/$Build/revision.sha256" | Format-List | Out-File "$out/inputs.txt"
$port=Get-Random -Minimum 22000 -Maximum 47000
Confirm-KitSpace fixture
dotnet $runner.FullName "--ui03-$scenario-world" "$out/TestData" $port *> "$out/world.log"
if($LASTEXITCODE){throw 'Kit fixture failed'}
$log="$out/client.log"
$options="-force-d3d11 -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -campaignTest ui03-$scenario -testPort $port -yardProfileProof ui02 --settings-root `"$out`" -logFile `"$log`""
$options | Add-Content "$out/inputs.txt"
Confirm-KitSpace player
$client=[Hidden203]::Start("$game/SdvigYard.exe",$options,$out,$true)
try{
    if(!$client.WaitForExit(150000) -or $client.ExitCode -or !(Select-String -Quiet -SimpleMatch '[Campaign] complete' $log)){
        throw 'Kit failed'
    }
    Write-Output "PASS $Run"
}finally{if(!$client.HasExited){$client.Kill($true)}}
