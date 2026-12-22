#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Run,
    [Parameter(Mandatory)][ValidateSet('aid-complete','aid-cancel','cover','surrender')][string]$Trial,
    [string]$ReloadedWorld
)

$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $Run).Path
$worldPath="$root/world/world.json"
$trace=@(Get-Content -LiteralPath "$root/world/patrol-trace.jsonl" | ForEach-Object {$_ | ConvertFrom-Json -AsHashtable})
$versions=Get-Content -LiteralPath "$root/versions.json" -Raw | ConvertFrom-Json
if($trace[0].kind -ne 'trial' -or $trace[0].worldId -ne $versions.worldId){throw 'Trace world does not match the live clients.'}
$status=[ordered]@{trial=$Trial;world=$versions.worldId;state='FAIL';reload='NOT_RUN'}
$logs=@{}
foreach($actor in 1,2){
    $role=if($actor -eq 1){'a'}else{'b'}
    $other=3-$actor
    $path="$root/$role/Player.log"
    if(Test-Path -LiteralPath $path){
        $logs[$actor]=@(Get-Content -LiteralPath $path | Where-Object {$_ -match '^\[(G202|L202)\] (pose|line|surrender-view|caption-frame|result) actor='})
    }
    if(!$logs[$actor] -or ($logs[$actor] -match " actor=$other\b") -or $logs[$actor] -notmatch " actor=$actor\b"){
        $status['reason']="Missing or mismatched observer $actor."
        $status | ConvertTo-Json
        return
    }
}
function Read-LocalWorld($path) {
    $w=Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -AsHashtable
    if($w.worldId -ne $versions.worldId){throw 'Snapshot belongs to another world.'}
    $w
}
. "$PSScriptRoot/PatrolTrialWorldEvidence.ps1"
function Events-InWindow($actor,[string]$pattern,[double]$begin,[double]$end) {
    foreach($line in $logs[$actor] -match $pattern){
        if($line -notmatch 'time=(\d+(?:\.\d+)?)\b'){continue}
        $time=[double]::Parse($Matches[1],[Globalization.CultureInfo]::InvariantCulture)
        # Two-decimal client timestamps can round to either side of the event boundary.
        if($time -ge $begin-.0051 -and $time -le $end+.0051){$line}
    }
}
function Has-Healed($actor,$event) {
    $health=@(foreach($line in $logs[$actor] -match "^\[G202\] pose actor=$actor .*\bid=$($event.detail.patient) "){
        if($line -match 'time=(\d+\.\d+) .*hp=(\d+)'){
            [pscustomobject]@{
                time=[double]::Parse($Matches[1],[Globalization.CultureInfo]::InvariantCulture)
                hp=[int]$Matches[2]
            }
        }
    })
    $boundary=$event.time-.0051
    $before=$health | Where-Object time -LT $boundary | Select-Object -Last 1
    $after=$health | Where-Object {$_.time -ge $boundary -and $_.time -le $event.time+1} | Select-Object -First 1
    [bool]($before -and $after -and $after.hp -gt $before.hp)
}
function Is-BlockedRay($value) {
    ($value -is [double] -or $value -is [long] -or $value -is [int]) -and
        [double]::IsFinite([double]$value) -and $value -ge 0 -and $value -lt .999
}

if($Trial -in 'aid-complete','aid-cancel'){
    $reason=if($Trial -eq 'aid-complete'){'completed'}else{'listen'}
    foreach($end in $trace | Where-Object {$_.kind -eq 'aidEnd' -and $_.detail.reason -eq $reason}){
        $start=$trace | Where-Object {$_.kind -eq 'aidStart' -and $_.actor -eq $end.actor -and
            $_.generation -eq $end.generation -and $_.scene -eq $end.scene -and $_.tick -lt $end.tick -and
            $_.detail.patient -eq $end.detail.patient -and $_.detail.item -eq $end.detail.item} | Select-Object -Last 1
        if(!$start){continue}
        $observed=@(foreach($actor in 1,2){
            [bool](Events-InWindow $actor "^\[G202\] pose actor=$actor .*\bid=$($end.actor) .*\bmode=assist\b" $start.time $end.time)
        })
        $finalA=$logs[1] -match "^\[L202\] result actor=1 trial=$Trial "
        $expected=if($Trial -eq 'aid-complete'){'shots=1 hits=1'}else{'shots=2 hits=1'}
        $status['event']=$end
        $status['clientsObserved']=$observed
        if($Trial -eq 'aid-complete'){
            $status['consequence']=@(1,2 | ForEach-Object {Has-Healed $_ $end}) -notcontains $false
        }else{
            $world=Read-LocalWorld $worldPath
            $scene=$world.maps.Values | Where-Object {$_.id -eq $end.scene -and $_.generation -eq $end.generation}
            $medic=$scene.targets | Where-Object id -EQ $end.actor
            $leftAssist=@(foreach($actor in 1,2){
                [bool](Events-InWindow $actor "^\[G202\] pose actor=$actor .*\bid=$($end.actor) .*\bmode=(?!assist\b)\w+" $end.time ($end.time+4/30))
            })
            $status['clientsLeftAssist']=$leftAssist
            $afterCancel=@($trace | Where-Object {
                $_.tick -gt $end.tick -and $_.scene -eq $end.scene -and $_.generation -eq $end.generation -and
                    $_.actor -eq $end.actor -and $_.detail.item -eq $end.detail.item -and $_.kind -in 'aidStart','aidEnd'
            })
            $retained=[bool]($medic.rival.supplies.items | Where-Object {$_.id -eq $end.detail.item -and $_.qty -gt 0})
            $usedLater=$afterCancel.Count -ge 2 -and $afterCancel[0].kind -eq 'aidStart' -and
                $afterCancel[1].kind -eq 'aidEnd' -and $afterCancel[1].detail.reason -eq 'completed'
            $status['kitRetainedAtFinalSave']=$retained
            if($usedLater){$status['laterUseOfSameKit']=$afterCancel[1]}
            $status['consequence']=($leftAssist -notcontains $false) -and ($retained -or $usedLater)
        }
        if($observed -notcontains $false -and $finalA -match $expected -and $status.consequence){$status.state='REVIEW';break}
    }
} elseif($Trial -eq 'cover'){
    $events=@(foreach($event in $trace | Where-Object {$_.kind -eq 'cover' -and $_.detail.active}){
        if($event.detail.rays | Where-Object {
            $_.observer -in 1,2 -and $_.threat -is [bool] -and $_.threat -and
                (Is-BlockedRay $_.eyeRay) -and (Is-BlockedRay $_.bodyRay)
        }){$event}
    })
    $status['blockedEvents']=$events
    foreach($event in $events){
        $matched=@(foreach($actor in 1,2){
            [bool](Events-InWindow $actor "^\[G202\] pose actor=$actor .*\bid=$($event.actor) .*\bmode=cover\b" $event.time ($event.time+4/30))
        })
        if($matched -notcontains $false){
            $status.state='REVIEW';break
        }
    }
} else {
    $event=$trace | Where-Object kind -EQ surrender | Select-Object -First 1
    if($event -and $event.detail.held -gt 0 -and $event.detail.held -eq $event.detail.weapon){
        $status['event']=$event
        $sequence="sequence=$($event.detail.event)"
        $observed=@(foreach($actor in 1,2){
            $end=$event.time+1.18
            $pose=Events-InWindow $actor "^\[L202\] surrender-view actor=$actor .*\bnpc=$($event.actor) $sequence cache=$($event.detail.surrenderCache) .*clear=True viewport=True avatar=unarmed" $event.time $end
            $caption=Events-InWindow $actor "^\[G202\] line actor=$actor .*\bid=$($event.actor) $sequence reaction=surrender " $event.time $end
            $rendered=Events-InWindow $actor "^\[L202\] caption-frame actor=$actor .*\bnpc=$($event.actor) $sequence cache=$($event.detail.surrenderCache) distance=\d+(?:\.\d+)? clear=True viewport=True avatar=unarmed conscious=True frame=\d+ glyphTail=True sha256=[0-9A-F]{64}$" $event.time $end
            $rendered=$rendered | Where-Object {
                $_ -match '\bdistance=(\d+(?:\.\d+)?)\b' -and
                    [double]::Parse($Matches[1],[Globalization.CultureInfo]::InvariantCulture) -lt 16
            }
            $screenshot="$root/pass/client-$actor/screens/01-surrender-in-event.png"
            $paintMatchesCapture=$false
            if($rendered -and (Test-Path -LiteralPath $screenshot -PathType Leaf)){
                $hash=(Get-FileHash -LiteralPath $screenshot).Hash
                $paintMatchesCapture=[bool]($rendered -match " sha256=$hash$")
            }
            $near=$pose | Where-Object {
                $_ -match '\bdistance=(\d+(?:\.\d+)?)\b' -and
                    [double]::Parse($Matches[1],[Globalization.CultureInfo]::InvariantCulture) -lt 16
            }
            [bool]($near -and $caption -and $paintMatchesCapture)
        })
        $status['clientsObserved']=$observed
        $status['uniqueInCacheAfter']=Verify-SurrenderItem (Read-LocalWorld $worldPath) $event
        $protocol="$root/reload/result.json"
        $verified=if(Test-Path -LiteralPath $protocol -PathType Leaf){
            Get-Content -LiteralPath $protocol -Raw | ConvertFrom-Json
        }
        if($ReloadedWorld -and $verified.status -ne 'PASS'){
            throw 'An explicit snapshot requires successful restart evidence from this run.'
        }
        if($verified.status -eq 'PASS'){
            $candidate=Get-Item -LiteralPath "$root/reload/world/world.json"
            if($candidate.Attributes -band [IO.FileAttributes]::ReparsePoint -or
                (Get-Item -LiteralPath "$root/reload").Attributes -band [IO.FileAttributes]::ReparsePoint -or
                (Get-Item -LiteralPath "$root/reload/world").Attributes -band [IO.FileAttributes]::ReparsePoint -or
                (Get-Item -LiteralPath $protocol).Attributes -band [IO.FileAttributes]::ReparsePoint){
                throw 'Restart evidence must be stored inside the run directory.'
            }
            if($ReloadedWorld -and (Resolve-Path -LiteralPath $ReloadedWorld).Path -ne $candidate.FullName){
                throw 'Explicit snapshot is not the snapshot recorded by the restart.'
            }
            if([guid]$verified.worldId -ne [guid]$versions.worldId -or !$versions.server -or
                $verified.serverSha256 -ne $versions.server -or
                $verified.sourceSha256 -ne (Get-FileHash -LiteralPath $worldPath).Hash -or
                $verified.traceSha256 -ne (Get-FileHash -LiteralPath "$root/world/patrol-trace.jsonl").Hash -or
                $verified.reloadedSha256 -ne (Get-FileHash -LiteralPath $candidate.FullName).Hash -or
                !($verified.weapons | Where-Object {
                    $_.actor -eq $event.actor -and $_.id -eq $event.detail.weapon -and
                    $_.cache -eq $event.detail.surrenderCache
                })){
                throw 'Restart evidence does not match the recorded run, snapshots, and item.'
            }
            $status['uniqueInCacheReloaded']=Verify-SurrenderItem (Read-LocalWorld $candidate.FullName) $event
            $status.reload=if($status.uniqueInCacheReloaded){'REVIEW'}else{'FAIL'}
        }
        if($observed -notcontains $false -and $status.uniqueInCacheAfter -and $status.reload -eq 'REVIEW'){
            $status.state='REVIEW'
        }
    }
}
$status | ConvertTo-Json -Depth 10
