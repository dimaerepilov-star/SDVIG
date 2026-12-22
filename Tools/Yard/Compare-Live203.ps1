#requires -Version 7.0
param([Parameter(Mandatory)][string]$Run)
$ErrorActionPreference='Stop'
$r=(Resolve-Path $Run).Path
$m=Get-Content "$r/versions.json" -Raw | ConvertFrom-Json
$net=Get-Content "$r/pass/summary.json" -Raw | ConvertFrom-Json
if($net.worldId -ne $m.worldId -or $net.kind -ne 'local-unity'){throw 'Mixed sessions'}
$before=Get-Content "$r/world/world.json" -Raw | ConvertFrom-Json -AsHashtable
$after=Get-Content "$r/reload/world/world.json" -Raw | ConvertFrom-Json -AsHashtable
if($before.worldId -ne $m.worldId -or $after.worldId -ne $m.worldId){throw 'Mixed worlds'}
$map=@($after.maps.Values | Where-Object region -EQ 1)
if($map.Count -ne 1){throw 'Missing unique region 1'}
$map=$map[0]
$members=@($map.targets | Where-Object {$_.rival.team -eq 1} | ForEach-Object {[int]$_.id} | Sort-Object)
if(!$members.Count){throw 'No server patrol'}
$history=$map.patrols[0].history
$group=($map.targets | Where-Object {$_.rival.team -eq 1} | ForEach-Object {$_.rival.persistentId} | Sort-Object) -join ','
if(!$history.groupId -or !$group -or @($history.events | Where-Object kind -EQ observed).Count -lt 2 -or
   !($history.events | Where-Object kind -EQ background)){throw 'Missing persistent group transitions'}
$history | ConvertTo-Json -Depth 15 | Set-Content "$r/history203.json"
$actors=@(foreach($role in 'a','b'){
    $actor=if($role -eq 'a'){1}else{2}
    $profile=@($before.players.Values | Where-Object id -EQ $actor)
    if($profile.Count -ne 1){throw 'Missing actor'}
    $profile=$profile[0]
    $log="$r/$role/Reload.log"
    $split=if($actor -eq 1){$map}else{$after.maps.Values | Where-Object region -EQ 3}
    foreach($line in "first zone=$($map.id) group=$group","again group=$group","split actor=$actor zone=$($split.id) region=$($split.region) visible=$actor"){
        if(!(Select-String -Quiet -SimpleMatch "[LIVE203] $line" $log)){throw "Mismatch $role $line"}
    }
    $ledger=Get-Content "$r/$role/CampaignProof/ledger203.txt" -Raw
    $prefix="actor=$actor world=$($m.worldId) zone=0 wallet=$($profile.wallet) wins=$([int]$profile.progress.wins) stash="
    if(!$ledger.StartsWith($prefix) -or !(Select-String -Quiet -SimpleMatch "[LIVE203] reload $ledger" $log)){throw "Ledger mismatch $role"}
    $stash=@($profile.stash | ForEach-Object {"$($_.id):$($_.qty)"} | Sort-Object)
    if(($ledger.Substring($prefix.Length).Split(',',[StringSplitOptions]::RemoveEmptyEntries) | Sort-Object) -join ',' -ne ($stash -join ',')){throw "Stash mismatch $role"}
    if(!(Select-String -Quiet -SimpleMatch "[LIVE203] encounter world=$($m.worldId) actor=$actor zone=$($map.id) players=1,2" $log)){throw "Encounter mismatch $role"}
    $seen=@(Select-String '^\[LIVE203\] patrol id=(\d+)' $log | ForEach-Object {[int]$_.Matches[0].Groups[1].Value} | Sort-Object)
    if(($seen -join ',') -ne ($members -join ',')){throw "Server patrol mismatch $role"}
    $offsets=@(foreach($line in Get-Content "$r/$role/motion203.log"){
        if($line -notmatch ' dx=(\S+) dz=(\S+)$'){throw "Malformed correction $role"}
        [math]::Sqrt([math]::Pow([double]$Matches[1],2)+[math]::Pow([double]$Matches[2],2))
    })
    if(!$offsets.Count){throw "Missing corrections $role"}
    [ordered]@{actor=$actor;zone=$map.id;patrol=$seen;stash=$stash;wallet=$profile.wallet;frames=$offsets.Count
        nonzeroPendingChanges=@($offsets | Where-Object {$_ -gt 0}).Count;maxPendingChangeMetres=($offsets | Measure-Object -Maximum).Maximum}
})
$intervals=@(Import-Csv "$r/pass/intervals203.csv")
if($intervals.Count -ne $net.server.ticks){throw 'Missing intervals'}
[ordered]@{world=$m.worldId;actors=$actors;network=$net.networkStatus;actualHz=$net.server.actualHz
    longestIntervals=@($intervals | Sort-Object {[double]($_.intervalMs.Replace(',','.'))} -Descending | Select-Object -First 10)
    generation=$map.generation;group=$history.groupId;members=$group;events=$history.sequence} |
    ConvertTo-Json -Depth 7 | Set-Content "$r/comparison203.json"
$timeline=Get-Content "$r/reload/timeline.json" -Raw | ConvertFrom-Json
if(!($timeline | Where-Object {($_.players.zone -join ',') -eq "$($map.id),$($split.id)"})){throw 'Missing committed split'}
$delivery=@($history.events | Where-Object kind -EQ delivered | Select-Object -First 1)
if(!$delivery.Count -or !$delivery[0].runId){throw 'No recorded delivery before repeat visit'}
$job=$delivery[0]
$steps=@($history.events | Where-Object runId -EQ $job.runId)
if(($steps.kind -join ',') -ne 'planned,search,pickup,delivered' -or
   @($steps.item | Sort-Object -Unique).Count -ne 1 -or !($history.events | Where-Object {$_.sequence -gt $job.sequence -and $_.kind -eq 'observed'})){
    throw 'Missing or repeated transfer'
}
$carrier=$job.carrier
foreach($role in 'a','b'){
    $actor=if($role -eq 'a'){1}else{2}
    $pre=$before.players.Values | Where-Object id -EQ $actor
    $post=$after.players.Values | Where-Object id -EQ $actor
    $fare=if($actor -eq 1){0}else{12000}
    if($post.wallet -ne ($pre.wallet-$fare) -or $post.zone -ne $map.id -or
       ($post.stash | ConvertTo-Json -Depth 10 -Compress) -ne ($pre.stash | ConvertTo-Json -Depth 10 -Compress)){
       throw "Unexpected inventory or payment for $role"
    }
    foreach($member in $history.events[-1].members){
        $line=Select-String "^\[LIVE203\] patrol id=$($member.target) hp=$($member.hp) x=(\S+) z=(\S+)$" "$r/$role/Reload.log"
        if(!$line -or [math]::Abs([double]$line.Matches[0].Groups[1].Value-$member.x) -gt .15 -or
           [math]::Abs([double]$line.Matches[0].Groups[2].Value-$member.z) -gt .15){throw "NPC position mismatch $role"}
    }
}
[ordered]@{runId=$job.runId;carrier=$carrier;item=$job.item;quantity=$job.quantity;steps=$steps.kind
    balances=@(foreach($e in $history.events){($e.members | Where-Object target -EQ $carrier).rubles})
    inventoriesEqual=$true;splitConfirmed=$true;positionsConfirmed=$true} | ConvertTo-Json -Depth 4 | Set-Content "$r/delivery203.json"

# Compare current Unity poses with committed server gear and inspect recorded purchases.
$gearEvidence=@()
foreach($role in 'a','b'){
    $lines=Select-String '^\[Gear203\]' "$r/$role/Reload.log"
    foreach($phase in 'first','again'){
        foreach($member in $history.events[-1].members){
            $entry=@($lines | Where-Object {$_.Line.StartsWith("[Gear203] phase=$phase guid=$($member.id) target=$($member.target) ")})
            if($entry.Count -ne 1){throw "Missing gear on $role $phase $($member.target)"}
            $gearEvidence+=$entry[0].Line
            # The first observed event precedes allocation of kits. Use the committed split as well.
            $observations=if($phase -eq 'first'){
                $timeline | Where-Object {$_.players[0].zone -eq $map.id -and $_.history.sequence -le 3} | ForEach-Object gear
                ($history.events | Where-Object kind -EQ refresh | Select-Object -First 1).members
            }else{
                $history.events | Where-Object sequence -GT $job.sequence | ForEach-Object members
            }
            $match=@($observations | Where-Object target -EQ $member.target | Where-Object {
                $entry[0].Line.EndsWith("weapon=$([int]$_.weapon) integrity=$([int]$_.integrity) pack=$([int]$_.pack) special=$([int]$_.special) ammo=$([int]$_.loaded)")
            })
            if(!$match.Count){throw "No matching committed gear $role $($entry[0].Line)"}
        }
    }
}
$purchases=@(foreach($e in $history.events | Where-Object kind -EQ purchase){
    $transfer=$e.transfer
    if(!$transfer -or $transfer.item -le 0 -or $transfer.price -le 0 -or $transfer.remaining -lt 0){throw 'Invalid recorded purchase'}
    $actor=$e.members | Where-Object target -EQ $e.actor
    $previous=($history.events | Where-Object sequence -LT $e.sequence | Select-Object -Last 1).members | Where-Object target -EQ $e.actor
    if(!$actor -or ($actor.weapon -ne $transfer.item -and $actor.pack -ne $transfer.item -and $transfer.item -notin $actor.supplies.id)){throw 'Missing purchased item'}
    if($null -ne $previous.rubles -and $previous.rubles-$transfer.price -ne $actor.rubles){throw 'Unexpected debit'}
    [ordered]@{sequence=$e.sequence;actor=$e.actor;transfer=$transfer;balance=$actor.rubles}
})
[ordered]@{poses=$gearEvidence;purchases=$purchases} | ConvertTo-Json -Depth 6 | Set-Content "$r/gear203.json"
$observation=@($history.events | Where-Object kind -EQ observed)
$deliveryReport=@($after.log | Where-Object {$_ -like 'Патруль вернулся с вылазки*'})
if($deliveryReport.Count -ne 1 -or $map.patrols[0].outfitter.delivery.id -ne $job.item){throw 'Missing unique report or cargo'}
$visible=@(foreach($role in 'a','b'){
    $reload="$r/$role/Reload.log"
    if(!(Select-String -Quiet -SimpleMatch "[Report203] $deliveryReport" $reload)){throw "Missing report $role"}
    foreach($phase in 'first','again'){
        $event=if($phase -eq 'first'){$observation[0]}else{$observation[-1]}
        foreach($member in $event.members){
            $pattern="^\[Visible203\] phase=$phase time=(\S+) guid=$($member.id) target=$($member.target) hp=$($member.hp) x=(\S+) z=(\S+) rootX=(\S+) rootZ=(\S+) u=(\S+) v=(\S+) metres=(\S+) renderers=(\d+) clear=True$"
            $entry=@(Select-String -Pattern $pattern -LiteralPath $reload)
            if($entry.Count -ne 1){throw "Missing visible member $role $phase $($member.id)"}
            $g=$entry[0].Matches[0].Groups
            $serverError=[Math]::Sqrt([Math]::Pow([double]$g[2].Value-$member.x,2)+[Math]::Pow([double]$g[3].Value-$member.z,2))
            $renderError=[Math]::Sqrt([Math]::Pow([double]$g[2].Value-[double]$g[4].Value,2)+[Math]::Pow([double]$g[3].Value-[double]$g[5].Value,2))
            if([int]$g[9].Value -le 0 -or $renderError -gt .3){throw 'Missing active avatar or divergent position'}
            [ordered]@{role=$role;phase=$phase;guid=$member.id;target=$member.target;time=[double]$g[1].Value
                x=[double]$g[2].Value;z=[double]$g[3].Value;u=[double]$g[6].Value;v=[double]$g[7].Value
                metres=[double]$g[8].Value;renderers=[int]$g[9].Value;metresFromObservedEvent=$serverError;metresFromFrame=$renderError}
        }
    }
})
[ordered]@{report=$deliveryReport;visible=$visible} | ConvertTo-Json -Depth 5 | Set-Content "$r/visible203.json"
& "$PSScriptRoot/Measure-Motion203.ps1" -Run $r
