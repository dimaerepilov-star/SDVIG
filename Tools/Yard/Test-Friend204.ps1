#requires -Version 7.0
# Run in a clean PowerShell process on each Windows PC. The exchange must be
# private, encrypted in transit, writable only by the two approved test users.
param(
    [Parameter(Mandatory)][ValidateSet('a','b')]$Role,
    [Parameter(Mandatory)][ValidateSet('control','ordinary')]$Mode,
    [Parameter(Mandatory)][string]$Game,
    [Parameter(Mandatory)][string]$Exchange,
    [Parameter(Mandatory)][string]$Run,
    [Parameter(Mandatory)][ipaddress]$Route,
    [Parameter(Mandatory)][ValidateRange(1025,65535)][int]$Port,
    [switch]$ApprovedPrivateRoute
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Hidden203.ps1"
$local=[IPAddress]::IsLoopback($Route)
if(!$local -and !$ApprovedPrivateRoute){throw 'Requires explicit authorization of both nodes, interface, port and exchange.'}
if($Route.AddressFamily -ne 'InterNetwork' -or $Route.Equals([ipaddress]::Any)){throw 'One IPv4 interface required'}
$Game=(Resolve-Path -LiteralPath $Game).Path
$Exchange=(Resolve-Path -LiteralPath $Exchange).Path
$Run=(New-Item -ItemType Directory -Path $Run).FullName
$first=$Role -eq 'a'
$pass="$Exchange/pass"
$ticket="$Exchange/a/CampaignProof/join.once"
$server=$client=$null
$tag=if($Mode -eq 'control'){'delivery'}else{'ordinary'}
function Wait-Artifact($File,$Seconds){
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while(!(Test-Path -LiteralPath $File -PathType Leaf)){
        if($timer.Elapsed.TotalSeconds -gt $Seconds -or ($server -and $server.HasExited)){throw "Timeout waiting for $(Split-Path $File -Leaf)"}
        Start-Sleep -Milliseconds 150
    }
}
$identity=@{}
foreach($name in 'release.json','SdvigYard_Data/Managed/Assembly-CSharp.dll','Server/Sdvig.dll','settlement-layout.json'){
    $identity[$name]=(Get-FileHash -LiteralPath "$Game/$name").Hash
}
$identity | ConvertTo-Json | Set-Content "$Run/hashes.json"
$env:SDVIG_GUEST_204=$null
$env:SDVIG_EXCHANGE_204=$Exchange
$env:SDVIG_ROUTE_204=$Route.ToString()
try {
    if($first){
        if(Get-ChildItem -LiteralPath $Exchange -Force){throw 'A fresh empty exchange is required'}
        New-Item -ItemType Directory "$Run/world" | Out-Null
        $id=[guid]::NewGuid().ToString('N')
        $evidence=(New-Item -ItemType Directory "$Run/server").FullName
        $env:SDVIG_CAMPAIGN_MEASURE_DIR=$evidence
        $flags=if($local){'--room-loopback'}else{"--room-address $Route"}
        $arguments="--campaign $flags --stop-when-empty --home-layout 17002 --port $Port --world `"$Run/world/world.json`" --create-slot $id --difficulty 0 --settlement-campaign `"$Game/settlement-layout.json`" --settlement-scenario $Mode"
        $server=Start-Process "$Game/Server/Sdvig.exe" -WindowStyle Hidden -PassThru -WorkingDirectory $Run -ArgumentList $arguments -RedirectStandardOutput "$evidence/server.log" -RedirectStandardError "$evidence/error.log"
        $env:SDVIG_CAMPAIGN_MEASURE_DIR=$null
        Wait-Artifact "$evidence/server-measure.json" 25
        $label=if($Mode -eq 'control'){'controlled'}else{'natural'}
        $settings=@(& "$PSScriptRoot/New-CampaignNetworkPass.ps1" -RunDirectory $pass -ServerDirectory $evidence -Pass $label -FirstActor 1 -SecondActor 2 -StartInSeconds 45)[0]
        $meta=Get-Content $settings -Raw | ConvertFrom-Json
        $remaining=($meta.epochQpc-[Diagnostics.Stopwatch]::GetTimestamp())/$meta.frequency
        @{id=$id;mode=$Mode;start=[DateTime]::UtcNow.AddSeconds($remaining).Ticks;hashes=$identity} | ConvertTo-Json | Set-Content "$Exchange/session.json"
    }else{
        Wait-Artifact $ticket 120
        $session=Get-Content "$Exchange/session.json" -Raw | ConvertFrom-Json
        if($session.mode -ne $Mode){throw 'Scenario mismatch'}
        foreach($key in $identity.Keys){if($identity[$key] -ne $session.hashes.$key){throw 'Build mismatch'}}
        $id=[guid]::ParseExact($session.id,'N').ToString('N')
        $invite=[IO.File]::ReadAllText($ticket)
        if($invite -notmatch '^sdvig://([0-9.]+):([0-9]+)/?#[a-fA-F0-9]{32}$' -or $Matches[1] -ne $Route.ToString() -or (!$local -and [int]$Matches[2] -ne $Port)){throw 'Unexpected invitation route'}
        $env:SDVIG_GUEST_204=$invite
        [IO.File]::Delete($ticket)
        $settings="$pass/client-2/settings.json"
        $meta=Get-Content $settings -Raw | ConvertFrom-Json
        $remaining=($session.start-[DateTime]::UtcNow.Ticks)/1e7
        if($remaining -lt 16 -or $remaining -gt 46 -or $meta.frequency -ne [Diagnostics.Stopwatch]::Frequency){throw 'Check clocks and transport latency'}
        $meta.epochQpc=[Diagnostics.Stopwatch]::GetTimestamp()+[long]($remaining*$meta.frequency)
        $meta | ConvertTo-Json | Set-Content $settings
    }
    $dir=Split-Path $settings
    $args204="-batchmode -friend204 -yardServer 127.0.0.1:$Port -foundationWorld $id -campaignTest $tag-$Role -proofRT -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -logFile `"$Run/Player.log`" --campaign-measure-settings `"$settings`""
    $client=[Hidden203]::Start("$Game/SdvigYard.exe","-live203 $args204",$Run)
    $env:SDVIG_GUEST_204=$null
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while(!$client.WaitForExit(1000)){
        if($timer.Elapsed.TotalSeconds -gt 855 -or (Test-Path -LiteralPath "$Exchange/failed")){throw 'Peer failed or timed out'}
    }
    if($client.ExitCode -or !(Select-String -Quiet -SimpleMatch -Pattern '[Campaign] complete' -LiteralPath "$Run/Player.log")){throw 'Client failed'}
    # Exchange only allowlisted observations. Local raw logs and profile tokens stay on their PC.
    Select-String -Path "$Run/Player.log" -Pattern '^(CampaignMeasure client |\[(Campaign|Performance204|D202|O202|U202|Hub)\] )' |
        ForEach-Object Line | Where-Object {$_ -notmatch 'sdvig://|[A-Za-z]:[\\/]|#\w{16}'} | Set-Content "$dir/Player.log"
    New-Item -ItemType Directory "$dir/screens" | Out-Null
    Get-ChildItem -LiteralPath "$Exchange/$Role/CampaignProof" -Filter '*.png' -File | Copy-Item -Destination "$dir/screens"
    Set-Content "$dir/done" 'complete'
    if($first){
        # A shared room deliberately remains available for a minute after the host leaves.
        if(!$server.WaitForExit(80000) -or $server.ExitCode){throw 'Server flush failed'}
        if(!(Test-Path "$pass/client-2/done")){Start-Sleep -Seconds 5}
        if(!(Test-Path "$pass/client-2/done")){throw 'Missing second result'}
        $final=Get-Content "$Run/world/world.json" -Raw | ConvertFrom-Json
        $events=@(Select-String -Path "$pass/client-*/Player.log" -Pattern '^\[(D202|O202|U202|Hub)\]' | ForEach-Object Line)
        $common=@{runId=$meta.runId;worldId=$meta.worldId;serverSession=$meta.serverSession;pass=$meta.pass;actors=@(1,2)}
        ($common+@{scenario=$Mode;events=$events;loopback=$local;internet='NOT_VERIFIED'}) | ConvertTo-Json -Depth 6 | Set-Content "$pass/outcome.json"
        ($common+@{cash=$final.balance;players=@($final.players.PSObject.Properties.Value | Select-Object id,wallet,zone,stash)}) | ConvertTo-Json -Depth 12 | Set-Content "$pass/money-items.json"
        & "$PSScriptRoot/Measure-CampaignNetwork.ps1" -RunDirectory $pass -ServerDirectory $evidence -RemoteSecond -RequireRaid
    }
} catch {
    if($id){Set-Content -LiteralPath "$Exchange/failed" -Value $Role}
    throw
} finally {
    $env:SDVIG_GUEST_204=$env:SDVIG_EXCHANGE_204=$env:SDVIG_ROUTE_204=$env:SDVIG_CAMPAIGN_MEASURE_DIR=$null
    if($client -and !$client.HasExited){$client.Kill()}
    if($server -and !$server.HasExited -and !$server.WaitForExit(18000)){$server.Kill()}
    if($first -and (Test-Path -LiteralPath $ticket)){[IO.File]::Delete($ticket)}
}


