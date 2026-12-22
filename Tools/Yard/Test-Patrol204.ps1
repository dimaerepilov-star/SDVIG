#requires -Version 7.0
param([Parameter(Mandatory)]$Game,[Parameter(Mandatory)]$Run)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Hidden203.ps1"
$Game=(Resolve-Path $Game).Path
$Run=(New-Item -ItemType Directory $Run).FullName
New-Item -ItemType Directory "$Run/world","$Run/a","$Run/b" | Out-Null
$id=[guid]::NewGuid().ToString('N')
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$listener.Start()
try {$port=$listener.LocalEndpoint.Port}finally{$listener.Stop()}
$save="$Run/world/world.json"
$before=$null
function Read-Patrol204 {
    for($attempt=0;;$attempt++){
        try {$raw=[IO.File]::ReadAllText($save);break}
        catch [IO.IOException] {
            if($attempt -ge 30){throw}
            Start-Sleep -Milliseconds 100
        }
    }
    $w=$raw | ConvertFrom-Json -AsHashtable
    $m=$w.maps.Values | Where-Object region -EQ 3
    $team=if($before){$m.patrols | Where-Object id -EQ $before.group}
          else{$m.patrols | Where-Object {$_.errand.bag.items.key -contains 'cloth'}}
    if(@($team).Count -ne 1){throw 'Expected one identified cargo patrol'}
    $cloth=if($before){$before.cargo[0].id}else{($team.errand.bag.items | Where-Object key -EQ cloth).id}
    $moving=@($team.errand.bag.items | Where-Object id -EQ $cloth)
    $left=@($m.caches | Where-Object kind -EQ left | ForEach-Object {$_.items} | Where-Object id -EQ $cloth)
    $actors=@($m.targets | Where-Object {$_.rival.team -eq $team.id} | Sort-Object id)
    [ordered]@{world=$w.worldId;generation=$m.generation;time=$m.time;ticks=$w.shiftTicks;group=$team.id
        ids=@($actors.rival.persistentId);positions=@($actors | Select-Object id,x,z)
        cargo=@(($moving+$left) | Select-Object id,key,qty);carrier=$team.errand.carrier
        location=if($moving.Count){'patrol'}else{'left'}
        players=@($w.players.Values | Sort-Object id | Select-Object id,zone,wallet,@{n='wins';e={$_.progress.wins}},
            @{n='items';e={@($_.grid.items | Select-Object id,key,qty)}})
        cabinet=@($m.caches | Where-Object kind -EQ cabinet | ForEach-Object {$_.items.id})
        cash=$w.balance}
}
foreach($phase in 'first','resume'){
    $new=$phase -eq 'first'
    $action=if($new){"--create-slot $id --difficulty 0"}else{"--resume-slot $id"}
    $flag=if(!$new){'-resume204'}
    $args204="--campaign --room-loopback --stop-when-empty --home-layout 17002 --port $port --world `"$save`" $action --settlement-campaign `"$Game/settlement-layout.json`" --settlement-scenario ordinary"
    $clients=@()
    $server=Start-Process "$Game/Server/Sdvig.exe" -ArgumentList $args204 -WindowStyle Hidden -WorkingDirectory $Run -PassThru -RedirectStandardOutput "$Run/$phase-server.log" -RedirectStandardError "$Run/$phase-error.log"
    try {
        $info=$null
        for($n=0;$n -lt 50 -and !$server.HasExited;$n++){
            try{$info=Invoke-RestMethod "http://127.0.0.1:$port/yard-info" -NoProxy -TimeoutSec 1;break}
            catch{Start-Sleep -Milliseconds 200}
        }
        if(!$info -or ([guid]$info.worldId).ToString('N') -ne $id){throw 'Wrong or missing server'}
        foreach($role in 'a','b'){
            $args204="-batchmode -continuity204 $flag -yardServer 127.0.0.1:$port -foundationWorld $id -campaignTest ordinary-$role -proofRT -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -logFile `"$Run/$role/$phase.log`""
            $clients+=[Hidden203]::Start("$Game/SdvigYard.exe",$args204,$Run)
            if($role -eq 'a'){Start-Sleep -Seconds 3}
        }
        $timer=[Diagnostics.Stopwatch]::StartNew()
        while(@($clients | Where-Object {!$_.HasExited}).Count){
            if($timer.Elapsed.TotalSeconds -gt 250 -or ($clients | Where-Object {$_.HasExited -and $_.ExitCode})){throw "Client failed in $phase"}
            if($new -and !$before -and (Test-Path "$Run/b/CampaignProof/before204")){
                $snapshot=Read-Patrol204
                if($snapshot.cargo.Count){$before=$snapshot;$before | ConvertTo-Json -Depth 8 | Set-Content "$Run/before.json"}
            }
            Start-Sleep -Milliseconds 200
        }
        foreach($role in 'a','b'){if(!(Select-String -Quiet -SimpleMatch -Pattern '[Campaign] complete' -LiteralPath "$Run/$role/$phase.log")){throw 'Missing completion'}}
        if(!$server.WaitForExit(18000) -or $server.ExitCode){throw 'Server flush failed'}
        $result=Read-Patrol204
        $result | ConvertTo-Json -Depth 8 | Set-Content "$Run/$phase.json"
        if(!$before -or $before.ids.Count -ne 2 -or $result.generation -ne $before.generation -or
            ($result.ids -join ',') -ne ($before.ids -join ',') -or $result.cash -or ($result.players | Where-Object wins -NE 0)){throw 'Continuity or credit mismatch'}
        $seen=(Get-Content "$Run/b/CampaignProof/before204" -Raw).Trim().Split(' ')
        $held=@($result.players.items | Where-Object id -EQ ([int]$seen[1]))
        if((($result.ids | Sort-Object) -join ',') -ne $seen[0] -or $held.Count -ne 1 -or $held[0].key -ne 'plant_charger' -or
            $held[0].id -notin $result.players[1].items.id -or $held[0].id -in $result.cabinet -or
            $result.cargo.Count -ne 1 -or $result.cargo[0].id -ne $before.cargo[0].id -or
            $result.cargo[0].key -ne 'cloth' -or $result.cargo[0].qty -ne 3 -or
            $result.cargo[0].id -in @($result.players.items.id) -or $result.cargo[0].id -in $result.cabinet){
            throw 'Observed members, accepted operation or exclusive cargo ownership changed'
        }
        if($new -and ($result.time -le $before.time+5 -or
            ($result.positions | ConvertTo-Json -Compress) -eq ($before.positions | ConvertTo-Json -Compress))){
            throw 'No background movement'
        }
    } finally {
        foreach($p in $clients){if(!$p.HasExited){$p.Kill()}}
        if(!$server.HasExited -and !$server.WaitForExit(18000)){$server.Kill()}
    }
}
