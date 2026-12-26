#requires -Version 7.0
param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run,
      [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Build,
      [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Seed,[switch]$Base,[switch]$Medical)
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$cycle=(Get-Content .forge/handoff.json -Raw|ConvertFrom-Json).cycle_id
if($cycle -ne '3b5b1c65517e4df99c30f20800b4d532'){throw 'Wrong cycle'}
$scratch="$root/artifacts/ForgeScratch/$cycle"
$game="$scratch/$Build/Game"
$runner="$scratch/$Seed/net/bin/Sdvig.Tests/release/Sdvig.Tests.dll"
$out=(New-Item -ItemType Directory "$root/artifacts/UI04/$Run").FullName
$dir="$out/pair"
. "$root/Tools/Yard/Hidden203.ps1"
function Confirm-PairSpace([string]$Step){
    "$(Get-Date -Format o) $Step TEMP=$env:TEMP peak MiB 49152 (8192 pair, 8192 evidence, 32768 parallel)" | Add-Content "$out/storage.log"
    & "$HOME/.codex/tools/headroom-venv/Scripts/python.exe" -B .forge/roles/storage.py check --root $root --peak-mib 49152 --path $env:TEMP | Add-Content "$out/storage.log"
    $code=$LASTEXITCODE
    "exit=$code" | Add-Content "$out/storage.log"
    if($code){throw 'Storage gate'}
}
Confirm-PairSpace fixture
Get-FileHash $runner,"$game/Server/Sdvig.dll","$game/SdvigYard_Data/Managed/Assembly-CSharp.dll" | Format-List | Out-File "$out/inputs.txt"
$port=Get-Random -Minimum 22000 -Maximum 47000
$mode=if($Base){'--ui04-base'}elseif($Medical){'--ui04-med'}else{'--ui04-world'}
dotnet $runner $mode $dir $port *> "$out/fixture.log"
if($LASTEXITCODE){throw 'Fixture failed'}
$f=Get-Content "$dir/fixture.json" -Raw | ConvertFrom-Json
$phases=if($Base){'base'}elseif($Medical){'med'}else{'race','rejoin'}
foreach($phase in $phases){
    $clients=@()
    $server=$null
    try{
        Confirm-PairSpace "server $phase"
        $save="$dir/world.json"
        if($phase -eq 'rejoin'){
            $clone=(New-Item -ItemType Directory "$dir/restart").FullName
            if(Test-Path "$save.sqlite-wal"){throw 'Unflushed SQLite log'}
            Copy-Item "$dir/fixture.json",$save,"$save.sqlite" -Destination $clone
            $save="$clone/world.json"
        }
        $options="--campaign --room-loopback --stop-when-empty --port $port --world `"$save`" --resume-slot $($f.world)"
        $options | Add-Content "$out/inputs.txt"
        $server=[Hidden203]::Start("$game/Server/Sdvig.exe",$options,$dir)
        Start-Sleep -Seconds 2
        if($server.HasExited){throw "Server exit $($server.ExitCode)"}
        foreach($i in 1,2){
            Confirm-PairSpace "client $phase $i"
            $tag=if($phase -eq 'race'){'ui04-'}else{"ui04-$phase-"}
            $tag+=if($i -eq 1){'a'}else{'b'}
            $width=if($i -eq 1){1600}else{2100}
            $local="$dir/$i"
            $options="-force-d3d11 -screen-fullscreen 0 -screen-width $width -screen-height 900 -yardServer 127.0.0.1:$port -foundationWorld $($f.world) -campaignTest $tag -box04 $($f.box) -target04 $($f.target) -yardProfileProof ui02 --settings-root `"$local`" -logFile `"$local/$phase.log`""
            $options | Add-Content "$out/inputs.txt"
            $clients+=[Hidden203]::Start("$game/SdvigYard.exe",$options,$local,$true)
        }
        if($phase -eq 'race'){
            $deadline=[DateTime]::UtcNow.AddSeconds(105)
            while(!(Test-Path "$dir/ready1") -or !(Test-Path "$dir/ready2")){
                if($clients.HasExited -contains $true -or [DateTime]::UtcNow -gt $deadline){throw 'Pair did not reach race'}
                Start-Sleep -Milliseconds 100
            }
            Set-Content "$dir/go" 'go'
        }
        foreach($i in 1,2){
            $p=$clients[$i-1]
            if(!$p.WaitForExit(85000) -or $p.ExitCode -or !(Select-String -Quiet -SimpleMatch '[Campaign] complete' "$dir/$i/$phase.log")){throw "Client $i failed"}
        }
        if(!$server.WaitForExit(75000) -or $server.ExitCode){throw 'Server flush failed'}
        if($Base -or $Medical){continue}
        Confirm-PairSpace "audit $phase"
        dotnet $runner --ui04-audit (Split-Path $save) *> "$out/$phase.json"
        if($LASTEXITCODE){throw 'Ownership audit failed'}
    }finally{
        foreach($p in $clients){if(!$p.HasExited){$p.Kill($true)}}
        if($server -and !$server.HasExited -and !$server.WaitForExit(12000)){$server.Kill()}
    }
}
