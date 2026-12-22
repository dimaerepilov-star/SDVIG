#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Server,
    [Parameter(Mandatory)][string]$Layout,
    [Parameter(Mandatory)][string]$IlReport,
    [string]$Runs='artifacts/Forge202/D202/attempt-1',
    [ValidateSet('control','ordinary')][string]$Mode='control',
    [switch]$Measure,
    [switch]$Competition,
    [switch]$PatrolContact,
    [ValidateSet('aid-complete','aid-cancel','cover','surrender')][string]$PatrolTrial,
    [switch]$VisibleCaptionProof,
    [switch]$IsolatedDesktop
)

$ErrorActionPreference='Stop'
if($IsolatedDesktop){
    if($VisibleCaptionProof){throw 'Isolated runs cannot display a caption window.'}
    . "$PSScriptRoot/Hidden203.ps1"
}
if($VisibleCaptionProof -and $PatrolTrial -ne 'surrender'){throw 'Visible caption capture is limited to the surrender trial.'}
if($PatrolTrial -and ($Mode -ne 'ordinary' -or !$Measure -or $Competition -or $PatrolContact)){throw 'Patrol trial requires measured ordinary mode and a separate run.'}
if($PatrolContact -and ($Mode -ne 'ordinary' -or !$Measure -or $Competition)){throw 'Patrol contact requires measured ordinary mode and a separate run.'}
if($Competition -and $Mode -ne 'ordinary'){throw 'Competition requires the ordinary scenario.'}
$game=(Resolve-Path -LiteralPath $Build).Path
$exe=(Resolve-Path -LiteralPath $Server).Path
$layoutPath=(Resolve-Path -LiteralPath $Layout).Path
$assembly=Get-FileHash -LiteralPath "$game/SdvigYard_Data/Managed/Assembly-CSharp.dll"
$report=Get-Content -LiteralPath $IlReport
if ($report[0] -ne "Assembly SHA256: $($assembly.Hash)" -or
    !$report[-1].StartsWith('PASS automation initialized')) { throw 'Pre-launch IL check required for this client assembly.' }
$layoutHash=(Get-FileHash -LiteralPath $layoutPath).Hash
if ((Get-FileHash -LiteralPath "$game/settlement-layout.json").Hash -ne $layoutHash) {
    throw 'Client and server Settlement layout hashes differ.'
}
$slot=[guid]::NewGuid()
$run=(New-Item -ItemType Directory -Path (Join-Path $Runs "$Mode-$($slot.ToString('N'))")).FullName
Write-Output "Logs: $run"
$serverEvidence=(New-Item -ItemType Directory -Path "$run/server").FullName
New-Item -ItemType Directory -Path "$run/a","$run/b","$run/world" | Out-Null
$save="$run/world/world.json"
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$listener.Start()
try { $port=$listener.LocalEndpoint.Port }
finally { $listener.Stop() }
$endpoint="127.0.0.1:$port"
$serverArgs="--campaign --room-loopback --stop-when-empty --home-layout 17002 --port $port --world `"$save`" --create-slot $($slot.ToString('N')) --difficulty 0 --settlement-campaign `"$layoutPath`" --settlement-scenario $Mode"
if($PatrolTrial){$serverArgs+='{0}--patrol-trace' -f ' '}
$envBefore=$env:SDVIG_CAMPAIGN_MEASURE_DIR
try {
    $env:SDVIG_CAMPAIGN_MEASURE_DIR=if($Measure){$serverEvidence}else{$null}
    $serverProcess=Start-Process -FilePath $exe -ArgumentList $serverArgs -WindowStyle Hidden -PassThru `
        -WorkingDirectory $run -RedirectStandardOutput "$serverEvidence/server.log" -RedirectStandardError "$serverEvidence/server-error.log"
}
finally { $env:SDVIG_CAMPAIGN_MEASURE_DIR=$envBefore }

function Read-Snapshot {
    $snapshot=Get-Content -LiteralPath $save -Raw | ConvertFrom-Json -AsHashtable
    $region=$snapshot.maps.Values | Where-Object region -EQ 3
    [pscustomobject]@{
        world=$snapshot.worldId; scenario=$snapshot.settlementScenario; cash=$snapshot.balance
        generation=[int]$region.generation; refreshPending=[bool]$region.refreshPending
        zone=$region.id
        patrol=@($region.patrols | Select-Object id,task,count,stops)
        npcSupply=@(foreach($group in $region.patrols){
            if($group.errand){
                [pscustomobject]@{
                    group=$group.id; carrier=$group.errand.carrier; cabinet=$group.errand.box; target=$group.errand.item
                    items=@($group.errand.bag.items | Select-Object id,key,qty,origin)
                }
            }
        })
        handoff=@($region.caches | Where-Object kind -EQ left | Select-Object id,title,x,z,
            @{n='items';e={@($_.items | Select-Object id,key,qty,origin)}})
        job=@($snapshot.jobs | Where-Object goal -EQ cloth | Select-Object id,region,required,reward,count)
        time=$region.time
        vendorStock=@($snapshot.locker.trade.inbound | ForEach-Object {
            [pscustomobject]@{shop=$_.shop;id=$_.item.id;key=$_.item.key;qty=$_.item.qty}
        })
        cabinets=@($region.caches | Where-Object kind -EQ cabinet | Select-Object id,x,z,
            @{n='items';e={@($_.items | Select-Object id,key,qty,origin,owner)}})
        players=@($snapshot.players.Values | Sort-Object id | Select-Object id,zone,wallet,
            @{n='wins';e={$_.progress.wins}},@{n='stash';e={@($_.stash | Select-Object id,key,qty,origin,owner,rewardOwner)}})
    }
}

$clients=@{}
$mid=$null
$competitionSnapshots=[System.Collections.Generic.List[object]]::new()
$sample=[Diagnostics.Stopwatch]::StartNew()
$lastCompetitionState=''
try {
    $info=$null
    $ready=[Diagnostics.Stopwatch]::StartNew()
    do {
        if ($serverProcess.HasExited) { throw 'Server exited at startup.' }
        try { $info=Invoke-RestMethod "http://$endpoint/yard-info" -NoProxy -TimeoutSec 1 }
        catch { Start-Sleep -Milliseconds 150 }
    } until (($info -and (Test-Path -LiteralPath $save) -and (!$Measure -or (Test-Path -LiteralPath "$serverEvidence/server-measure.json"))) -or $ready.Elapsed.TotalSeconds -ge 18)
    if ($info.worldId -ne $slot.ToString('D') -or !$info.managed -or $info.seed -ne 17002) { throw 'Unexpected world identity.' }
    $initial=Read-Snapshot
    if ($initial.players.Count -or $initial.scenario -ne $Mode) { throw 'Expected an empty, dedicated scenario world.' }
    $initial | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath "$run/state-before.json"
    if ($Mode -eq 'control' -and ($initial.generation -ne 0 -or $initial.patrol[0].task -ne 'post')) {
        throw 'Control world has no initial patrol post.'
    }
    $pass="$run/pass"
    $settings=if($Measure) {
        $label=if($Mode -eq 'control'){'controlled'}else{'natural'}
        $raidWindow=$Mode -eq 'control' -or $Competition
        $lead=if($raidWindow){45}else{28}
        @( & "$PSScriptRoot/New-CampaignNetworkPass.ps1" -RunDirectory $pass -ServerDirectory $serverEvidence -Pass $label -FirstActor 1 -SecondActor 2 -StartInSeconds $lead )
    }
    $prefix=if($PatrolTrial){"patrol-$PatrolTrial"}elseif($PatrolContact){'patrol'}elseif($Mode -eq 'control'){'delivery'}elseif($Competition){'ordinary'}else{'settlement'}
    $clientWindow=if($VisibleCaptionProof){'Normal'}else{'Hidden'}
    $captionWindows=if($VisibleCaptionProof){
        Add-Type -Namespace Sdvig.Yard -Name CaptionWindow -PassThru -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool ShowWindowAsync(System.IntPtr window, int command);
'@
    }
    $visibleSince=[Diagnostics.Stopwatch]::StartNew()
    foreach($slotIndex in 0..1) {
        $role=@('a','b')[$slotIndex]
        $measureArg=if($Measure){" --campaign-measure-settings `"$($settings[$slotIndex])`""}
        $arguments="-yardServer $endpoint -foundationWorld $($slot.ToString('N')) -campaignTest $prefix-$role -proofRT -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile `"$run/$role/Player.log`"$measureArg"
        if($IsolatedDesktop){
            if($Measure -and $Mode -eq 'control'){$arguments="-live203 $arguments"}
            $clients[$role]=[Hidden203]::Start("$game/SdvigYard.exe","-batchmode --settings-root `"$run/$role/settings`" $arguments",$run)
        }else{
            $clients[$role]=Start-Process -FilePath "$game/SdvigYard.exe" -WindowStyle $clientWindow -PassThru -WorkingDirectory $run -ArgumentList $arguments
        }
        # Connect A first so the measurement's actor assignments match the fresh profiles.
        if($slotIndex -eq 0){
            $ready.Restart()
            do {
                if($clients.a.HasExited){throw "Client A exited $($clients.a.ExitCode) before the paired run."}
                if((Test-Path -LiteralPath "$run/a/Player.log") -and (Select-String -Quiet -SimpleMatch '[Campaign] PASS campaign courtyard' -LiteralPath "$run/a/Player.log")){break}
                Start-Sleep -Milliseconds 100
            } until($ready.Elapsed.TotalSeconds -ge 15)
        }
    }
    [ordered]@{
        worldId=$info.worldId; endpoint=$endpoint; scenario=$Mode; layout=$layoutHash
        player=(Get-FileHash -LiteralPath "$game/SdvigYard.exe").Hash; clientAssembly=$assembly.Hash
        server=(Get-FileHash -LiteralPath (Join-Path (Split-Path $exe) 'Sdvig.dll')).Hash
        pid=@($clients.a.Id,$clients.b.Id,$serverProcess.Id)
    } | ConvertTo-Json | Set-Content -LiteralPath "$run/versions.json"
    $deadline=[Diagnostics.Stopwatch]::StartNew()
    $limit=if($Measure){840}else{230}
    do {
        if($serverProcess.HasExited){throw 'Server stopped while clients were running.'}
        if($captionWindows -and ($visibleSince.Elapsed.TotalSeconds -ge 540 -or
            ((Test-Path -LiteralPath "$run/a/CampaignProof/01-surrender-in-event.png") -and
             (Test-Path -LiteralPath "$run/b/CampaignProof/01-surrender-in-event.png")))){
            foreach($client in $clients.Values){
                $client.Refresh()
                if(!$client.HasExited -and $client.MainWindowHandle -ne [IntPtr]::Zero){
                    if(!$captionWindows::ShowWindowAsync($client.MainWindowHandle,0)){
                        throw 'Could not hide the visible caption proof window.'
                    }
                }
            }
            "Visible window phase ended after $($visibleSince.Elapsed.TotalSeconds) seconds." |
                Set-Content -LiteralPath "$run/visible-window-phase.txt"
            $captionWindows=$null
        }
        foreach($role in 'a','b'){
            if($clients[$role].HasExited -and $clients[$role].ExitCode -ne 0){throw "Client $role exited $($clients[$role].ExitCode)."}
        }
        if(($Mode -eq 'control' -or $Competition) -and !$mid -and
            (Test-Path -LiteralPath "$run/a/CampaignProof/first-delivered") -and
            (Test-Path -LiteralPath "$run/b/CampaignProof/first-delivered")){
            $observation=Read-Snapshot
            if($observation.refreshPending -and ($observation.players | Where-Object zone -EQ $initial.zone).Count -eq 1){
                $mid=$observation
                $mid | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath "$run/state-before-last-exit.json"
            }
        }
        if($Competition -and $sample.ElapsedMilliseconds -ge 900){
            $sample.Restart()
            $observation=$null
            try { $observation=Read-Snapshot } catch [IO.IOException] {}
            if($observation -and $observation.generation -eq $initial.generation -and
                ($observation.players | Where-Object zone -EQ $initial.zone)){
                $tracked=$observation | Select-Object npcSupply,handoff,cabinets,job
                $stateKey=$tracked | ConvertTo-Json -Depth 10 -Compress
                if($stateKey -ne $lastCompetitionState){
                    $lastCompetitionState=$stateKey
                    $competitionSnapshots.Add($observation)
                    ConvertTo-Json -InputObject $competitionSnapshots.ToArray() -Depth 14 |
                        Set-Content -LiteralPath "$run/competition-states.json"
                }
            }
        }
        if($clients.a.HasExited -and $clients.b.HasExited){break}
        Start-Sleep -Milliseconds 200
    } until($deadline.Elapsed.TotalSeconds -ge $limit)
    if(!$clients.a.HasExited -or !$clients.b.HasExited){throw 'Timed out before both clients finished.'}
    if(!$serverProcess.WaitForExit(18000)){throw 'Server failed to stop cleanly and flush evidence.'}
    if($serverProcess.ExitCode -ne 0){throw "Server exit $($serverProcess.ExitCode)."}
    $final=Read-Snapshot
    $final | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath "$run/state-after.json"
    if ($Mode -eq 'control' -and (!$mid -or $mid.generation -ne $initial.generation -or
        $final.refreshPending -or $final.generation -ne ($initial.generation+1) -or $final.cash -ne 20000 -or
        ($final.players | Where-Object { $_.wins -ne 1 -or $_.zone -ne 0 }))){
        throw 'Server evidence does not establish one generation change after the last return and one credit per player.'
    }
    if($Competition -and (!$mid -or $mid.generation -ne $initial.generation -or
        $final.refreshPending -or $final.generation -ne ($initial.generation+1) -or
        ($final.players | Where-Object zone -NE 0))){
        throw 'Ordinary world did not establish its sequential exit and generation change.'
    }
    $events=@(foreach($role in 'a','b'){
        $clientLog="$run/$role/Player.log"
        if(!(Select-String -Quiet -SimpleMatch '[Campaign] complete' -LiteralPath $clientLog)){throw "Client $role did not finish."}
        Select-String -LiteralPath $clientLog -Pattern '^\[(D202|O202|U202|G202|L202|Hub)\] ' | ForEach-Object Line
    })
    if($Mode -eq 'control'){
        $requests=@($events | Where-Object {$_ -like '[[]D202] request *'})
        if($requests.Count -ne 2 -or ($requests[0] -replace '^.* cabinet=| revision=\d+$','') -ne
            ($requests[1] -replace '^.* cabinet=| revision=\d+$','')){
            throw 'Contested pickup did not target the same cabinet and item ID.'
        }
    }
    $events
    if($Measure){
        foreach($slotIndex in 0..1){
            $role=@('a','b')[$slotIndex]
            $clientDir=Split-Path $settings[$slotIndex]
            Copy-Item -LiteralPath "$run/$role/Player.log" -Destination "$clientDir/Player.log"
            New-Item -ItemType Directory -Path "$clientDir/screens" | Out-Null
            Get-ChildItem -LiteralPath "$run/$role/CampaignProof" -Filter '*.png' -File | Copy-Item -Destination "$clientDir/screens"
        }
        $identity=Get-Content -LiteralPath $settings[0] -Raw | ConvertFrom-Json
        $common=@{runId=$identity.runId;worldId=$identity.worldId;serverSession=$identity.serverSession;pass=$identity.pass;actors=@(1,2)}
        ($common + @{scenario=$Mode;layoutHash=$layoutHash;connection='loopback';events=$events;before=$initial;afterFirst=$mid;afterLast=$final;competition=$competitionSnapshots.ToArray()}) |
            ConvertTo-Json -Depth 14 | Set-Content -LiteralPath "$pass/outcome.json"
        ($common + @{wallets=$final.players;cash=$final.cash;events=@($events | Where-Object {$_ -match 'fare |bought |request |ownership |exit |reward |sale |purchase |end '})}) |
            ConvertTo-Json -Depth 12 | Set-Content -LiteralPath "$pass/money-items.json"
        & "$PSScriptRoot/Measure-CampaignNetwork.ps1" -RunDirectory $pass -ServerDirectory $serverEvidence -RequireRaid:$raidWindow
    }
    if($PatrolTrial -eq 'surrender'){
        & "$PSScriptRoot/Resume-PatrolTrialWorld.ps1" -Run $run -Server $exe -Layout $layoutPath
    }
    Write-Output "PASS $Mode live Unity scenario."
}
finally {
    foreach($proc in $clients.Values){
        if(!$proc.HasExited){Stop-Process -InputObject $proc -ErrorAction SilentlyContinue; $null=$proc.WaitForExit(5000)}
    }
    if(!$serverProcess.HasExited -and !$serverProcess.WaitForExit(18000)){
        Stop-Process -InputObject $serverProcess -ErrorAction SilentlyContinue
    }
}
