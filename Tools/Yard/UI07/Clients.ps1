#requires -Version 7.0
param(
    [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run,
    [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Build,
    [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Seed,
    [ValidateSet('ui07','ui07screens','ui07clinic','ui07search','ui07make','ui07orders')][string]$Mode='ui07'
)
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$cycle=(Get-Content .forge/handoff.json -Raw | ConvertFrom-Json).cycle_id
if($cycle -ne '888409802f91405fbc29d3a83f57eb11'){throw 'Wrong cycle'}
$scratch="$root/artifacts/ForgeScratch/$cycle"
$game="$scratch/$Build/Game"
$runner="$scratch/$Seed/net/bin/Sdvig.Tests/release/Sdvig.Tests.dll"
$out=(New-Item -ItemType Directory "$root/artifacts/UI07/$Run").FullName
$dir="$out/pair"
. "$root/Tools/Yard/Hidden203.ps1"
function Confirm-PairSpace([string]$Step){
    "$(Get-Date -Format o) $Step TEMP=$env:TEMP peak MiB 49152 (8192 clients, 8192 evidence, 32768 parallel)" | Add-Content "$out/storage.log"
    & "$HOME/.codex/tools/headroom-venv/Scripts/python.exe" -B .forge/roles/storage.py check --root $root --peak-mib 49152 --path $env:TEMP | Add-Content "$out/storage.log"
    $code=$LASTEXITCODE
    "exit=$code" | Add-Content "$out/storage.log"
    if($code){throw 'Storage gate'}
}
Confirm-PairSpace fixture
Get-FileHash $runner,"$game/Server/Sdvig.dll","$game/SdvigYard_Data/Managed/Assembly-CSharp.dll",$PSCommandPath | Format-List | Out-File "$out/inputs.txt"
$fixture=if($Mode -eq 'ui07screens'){'ui07'}else{$Mode}
$port=Get-Random -Minimum 22000 -Maximum 47000
"dotnet `"$runner`" --ui05-coop-world `"$dir`" $port $fixture" | Add-Content "$out/inputs.txt"
dotnet $runner --ui05-coop-world $dir $port $fixture *> "$out/fixture.log"
if($LASTEXITCODE){throw 'Fixture failed'}
$f=Get-Content "$dir/fixture.json" -Raw | ConvertFrom-Json
$phases=if($Mode -eq 'ui07'){'ui07';'ui07resume'}else{$Mode}
foreach($phase in $phases){
    $clients=@()
    $server=$null
    try{
        $save="$dir/world.json"
        if($phase -eq 'ui07resume'){
            Confirm-PairSpace 'prepare garage position on saved pair'
            "dotnet `"$runner`" --ui07-relocate `"$save`" garage" | Add-Content "$out/inputs.txt"
            dotnet $runner --ui07-relocate $save garage *> "$out/relocate.log"
            if($LASTEXITCODE){throw 'Garage preparation failed'}
        }
        Confirm-PairSpace "server $phase"
        Get-FileHash $save | Format-List | Out-File "$out/$phase-before.txt"
        $options="--campaign --room-loopback --stop-when-empty --port $port --world `"$save`" --resume-slot $($f.world)"
        $options | Add-Content "$out/inputs.txt"
        $server=[Hidden203]::Start("$game/Server/Sdvig.exe",$options,$dir)
        Start-Sleep -Seconds 2
        if($server.HasExited){throw "Server exit $($server.ExitCode)"}
        foreach($i in 1..2){
            Confirm-PairSpace "client $phase $i"
            $tag="ui05-"+("ab"[$i-1])
            $width=if($i -eq 1){1600}else{2100}
            $local="$dir/$i"
            $options="-force-d3d11 -screen-fullscreen 0 -screen-width $width -screen-height 900 -yardServer 127.0.0.1:$port -foundationWorld $($f.world) -campaignTest $tag -mode05 $phase -yardProfileProof ui02 --settings-root `"$local`" -logFile `"$local/$phase.log`""
            $options | Add-Content "$out/inputs.txt"
            $clients+=[Hidden203]::Start("$game/SdvigYard.exe",$options,$local,$true)
        }
        foreach($i in 1..2){
            $p=$clients[$i-1]
            $log="$dir/$i/$phase.log"
            if(!$p.WaitForExit(260000) -or $p.ExitCode -or !(Select-String -Quiet -SimpleMatch '[Campaign] complete' $log) -or (Select-String -Quiet -Pattern 'Exception:|\[Campaign\] FAIL' $log)){throw "Client $i failed in $phase"}
        }
        if(!$server.WaitForExit(75000) -or $server.ExitCode){throw 'Server flush failed'}
        Get-FileHash $save | Format-List | Out-File "$out/$phase-after.txt"
    }finally{
        foreach($p in $clients){if(!$p.HasExited){$p.Kill($true)}}
        if($server -and !$server.HasExited -and !$server.WaitForExit(12000)){$server.Kill()}
    }
}
