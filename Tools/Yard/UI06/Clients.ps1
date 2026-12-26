#requires -Version 7.0
param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run,
      [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Build,
      [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Seed,[ValidateSet('map','mapraid','comms','commsraid','commswall','commsfar','commslink','commsdead','commsnorelay','base','watch','trade','storage','labels','labelswide','claim','wide','drop','raid','interact','return')][string]$Mode='base')
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$cycle=(Get-Content .forge/handoff.json -Raw|ConvertFrom-Json).cycle_id
if($cycle -ne '16c40a9c728243cc88b198079aa88224'){throw 'Wrong cycle'}
$scratch="$root/artifacts/ForgeScratch/$cycle"
$game="$scratch/$Build/Game"
$runner="$scratch/$Seed/net/bin/Sdvig.Tests/release/Sdvig.Tests.dll"
$out=(New-Item -ItemType Directory "$root/artifacts/UI06/$Run").FullName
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
Get-FileHash $runner,"$game/Server/Sdvig.dll","$game/SdvigYard_Data/Managed/Assembly-CSharp.dll" | Format-List | Out-File "$out/inputs.txt"
$port=Get-Random -Minimum 22000 -Maximum 47000
$fixture=switch($Mode){comms{'base'} interact{'raid'} trade{'base'} drop{'base'} wide{'storage'} labelswide{'labels'} claim{'storage'} default{$Mode}}
if($Mode -eq 'return'){dotnet $runner --ui05-return $dir $port *> "$out/fixture.log"}else{dotnet $runner --ui05-coop-world $dir $port $fixture *> "$out/fixture.log"}
if($LASTEXITCODE){throw 'Fixture failed'}
$f=Get-Content "$dir/fixture.json" -Raw | ConvertFrom-Json
$count=switch($Mode){base{4} watch{3} storage{1} labels{1} labelswide{1} wide{1} default{2}}
if($Mode -eq 'wide'){
    Confirm-PairSpace 'fill'
    dotnet $runner --ui05-fill $dir *> "$out/fill.log"
    if($LASTEXITCODE){throw 'Fill failed'}
}
$phases=switch($Mode){map{'map';'mapresume'} comms{'comms';'commsresume'} wide{'wide';'resume'} drop{'drop';'verify'} 'return'{'return';'collect'} default{$Mode}}
foreach($phase in $phases){
$clients=@()
$server=$null
try{
        Confirm-PairSpace "server $phase"
        $save="$dir/world.json"
        $options="--campaign --room-loopback --stop-when-empty --port $port --world `"$save`" --resume-slot $($f.world)"
        $options | Add-Content "$out/inputs.txt"
        $server=[Hidden203]::Start("$game/Server/Sdvig.exe",$options,$dir)
        Start-Sleep -Seconds 2
        if($server.HasExited){throw "Server exit $($server.ExitCode)"}
        foreach($i in 1..$count){
            Confirm-PairSpace "client $phase $i"
            $tag="ui05-"+("abcd"[$i-1])
            if($Mode -in 'storage','labels','labelswide'){$tag='ui05-storage'}
            if($Mode -eq 'claim'){$tag=if($i -eq 1){'ui05-claim'}else{'ui05-claim-b'}}
            if($Mode -eq 'wide'){$tag="ui05-$phase"}
            $width=if($Mode -in 'wide','labelswide'){2100}elseif($i -eq 1){1600}else{2100}
            $local="$dir/$i"
            $options="-force-d3d11 -screen-fullscreen 0 -screen-width $width -screen-height 900 -yardServer 127.0.0.1:$port -foundationWorld $($f.world) -campaignTest $tag -mode05 $phase -item05 $($f.items[$i-1]) -pack05 $($f.items[0]) -free05 $($f.items[1]) -yardProfileProof ui02 --settings-root `"$local`" -logFile `"$local/$phase.log`""
            $options | Add-Content "$out/inputs.txt"
            $clients+=[Hidden203]::Start("$game/SdvigYard.exe",$options,$local,$true)
        }
        if($phase -eq 'claim'){
            $deadline=[DateTime]::UtcNow.AddSeconds(105)
            while(!(Test-Path "$dir/ready1") -or !(Test-Path "$dir/ready2")){
                if($clients.HasExited -contains $true -or [DateTime]::UtcNow -gt $deadline){throw 'Pair did not reach race'}
                Start-Sleep -Milliseconds 100
            }
            Set-Content "$dir/go" 'go'
        }
        foreach($i in 1..$count){
            $p=$clients[$i-1]
            if(!$p.WaitForExit(220000) -or $p.ExitCode -or !(Select-String -Quiet -SimpleMatch '[Campaign] complete' "$dir/$i/$phase.log")){throw "Client $i failed"}
        }
        if(!$server.WaitForExit(75000) -or $server.ExitCode){throw 'Server flush failed'}
    }finally{
        foreach($p in $clients){if(!$p.HasExited){$p.Kill($true)}}
        if($server -and !$server.HasExited -and !$server.WaitForExit(12000)){$server.Kill()}
    }


}

if($Mode -eq 'return'){
    Confirm-PairSpace 'return audit'
    dotnet $runner --ui05-audit $dir *> "$out/audit.log"
    if($LASTEXITCODE){throw 'Return audit failed'}
}






