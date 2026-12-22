#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Build,
    [string]$Runs,
    [switch]$Hub,
    [switch]$SettlementWalk,
    [string]$ServerBuild,
    [string]$SettlementLayout
)

$ErrorActionPreference = 'Stop'
if (!$Runs) {
    $Runs = if ($SettlementWalk) { 'artifacts/Forge202/U202/attempt-1' } elseif ($Hub) { 'artifacts/Forge202/H202/attempt-1' } else { 'artifacts/Forge202/F202/attempt-1' }
}
$scenario = if ($SettlementWalk) { 'settlement' } elseif ($Hub) { 'hub' } else { 'foundation' }
if ($SettlementWalk -and ($Hub -or !$SettlementLayout)) { throw 'Settlement walk requires a layout and its own scenario.' }
$game = (Resolve-Path -LiteralPath $Build).Path
$player = (Get-Item -LiteralPath "$game/SdvigYard.exe").FullName
if (!$ServerBuild) { $ServerBuild = "$game/Server" }
$serverExe = (Get-Item -LiteralPath "$ServerBuild/Sdvig.exe").FullName
$trialArgs = ''
$hubTrialArg = ''
if ($SettlementLayout) {
    if (!$Hub -and !$SettlementWalk) { throw 'Settlement layout requires an explicit proof mode.' }
    $SettlementLayout = (Get-Item -LiteralPath $SettlementLayout).FullName
    $trialArgs = " --settlement-campaign `"$SettlementLayout`""
    if ($Hub) { $hubTrialArg = ' -hubSettlement' }
}
if ($SettlementWalk) {
    $layoutSHA = (Get-FileHash -LiteralPath $SettlementLayout).Hash
    if ((Get-FileHash -LiteralPath "$game/settlement-layout.json").Hash -ne $layoutSHA) {
        throw 'Client build and server export have different Settlement layouts.'
    }
}
$slot = [guid]::NewGuid()
$run = (New-Item -ItemType Directory -Path (Join-Path $Runs "live-$($slot.ToString('N'))")).FullName
Write-Output "Logs: $run"
New-Item -ItemType Directory -Path "$run/world", "$run/a", "$run/b" | Out-Null
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$listener.Start()
try { $port = $listener.LocalEndpoint.Port }
finally { $listener.Stop() }
$endpoint = "127.0.0.1:$port"
$serverArgs = "--campaign --room-loopback --home-layout 17002 --port $port --world `"$run/world/world.json`" --create-slot $($slot.ToString('N')) --difficulty 1$trialArgs"
$server = Start-Process -FilePath $serverExe -WindowStyle Hidden -ArgumentList $serverArgs -WorkingDirectory $run `
    -PassThru -RedirectStandardOutput "$run/server.log" -RedirectStandardError "$run/server-error.log"
$players = @{}
try {
    $info = $null
    $ready = [Diagnostics.Stopwatch]::StartNew()
    while (!$info -and $ready.Elapsed.TotalSeconds -lt 20) {
        if ($server.HasExited) { throw 'Campaign server exited before readiness.' }
        try { $info = Invoke-RestMethod "http://$endpoint/yard-info" -NoProxy -TimeoutSec 1 }
        catch { Start-Sleep -Milliseconds 200 }
    }
    if (!$info -or $info.worldId -ne $slot.ToString('D') -or $info.seed -ne 17002 -or !$info.managed) {
        throw 'Expected a new loopback campaign world with layout 17002.'
    }
    $info | Select-Object yard, worldId, seed, managed | ConvertTo-Json | Set-Content -LiteralPath "$run/world-info.json"
    foreach ($role in 'a', 'b') {
        $playerArgs = "-yardServer $endpoint -foundationWorld $($slot.ToString('N')) -campaignTest $scenario-$role -proofRT -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile `"$run/$role/unity.log`"$hubTrialArg"
        $players[$role] = Start-Process -FilePath $player -WindowStyle Hidden -ArgumentList $playerArgs -WorkingDirectory $run -PassThru
    }
    [pscustomobject]@{
        endpoint = $endpoint
        server = $server.Id
        clientA = $players.a.Id
        clientB = $players.b.Id
        build = $game
        playerSHA256 = (Get-FileHash -LiteralPath $player).Hash
        scriptAssemblySHA256 = (Get-FileHash -LiteralPath "$game/SdvigYard_Data/Managed/Assembly-CSharp.dll").Hash
        serverExecutable = $serverExe
        serverSHA256 = (Get-FileHash -LiteralPath (Join-Path (Split-Path $serverExe) 'Sdvig.dll')).Hash
        layoutSHA256 = if ($SettlementLayout) { (Get-FileHash -LiteralPath $SettlementLayout).Hash }
    } | ConvertTo-Json | Set-Content -LiteralPath "$run/processes.json"

    $deadline = [Diagnostics.Stopwatch]::StartNew()
    do {
        if ($server.HasExited) { throw 'Campaign server exited during the proof.' }
        foreach ($role in 'a', 'b') {
            $client = $players[$role]
            if ($client.HasExited -and $client.ExitCode -ne 0) { throw "Unity $role exited $($client.ExitCode)." }
        }
        if ($players.a.HasExited -and $players.b.HasExited) { break }
        Start-Sleep -Milliseconds 200
    } while ($deadline.Elapsed.TotalSeconds -lt $(if ($SettlementWalk) { 230 } else { 150 }))
    if (!$players.a.HasExited -or !$players.b.HasExited) { throw 'Unity proof timed out.' }

    if ($SettlementWalk) {
        $shared = @()
        $searched = @()
        foreach ($role in 'a', 'b') {
            $log = "$run/$role/unity.log"
            foreach ($stage in 'shared','fare','stream','searched','returned') {
                $row = Select-String -LiteralPath $log -Pattern "^\[U202\] $stage "
                if (!$row) { throw "U202 $role missing $stage." }
                if ($stage -eq 'shared') { $shared += $row.Line }
                if ($stage -eq 'searched') { $searched += $row.Line }
                $row.Line
            }
            if (!(Select-String -Quiet -SimpleMatch '[Campaign] complete' -LiteralPath $log)) { throw "Incomplete U202 client $role." }
            foreach ($shot in '01-settlement-arrival-rain','02-settlement-interior','03-settlement-return-night') {
                if ((Get-Item -LiteralPath "$run/$role/CampaignProof/$shot.png").Length -le 0) { throw "Empty screenshot $role/$shot." }
            }
        }
        if ($shared[0] -ne $shared[1] -or $shared[0] -notlike "*world=$($info.worldId) *hash=$layoutSHA *" -or $searched[0] -ne $searched[1]) {
            throw 'Settlement clients disagree on world, actors, cache, layout or items.'
        }
        Write-Output 'PASS U202 paid trip, shared Settlement, two-way doorway, shared cabinet, interior streaming, rain and light.'
        return
    }
    $fields = @{}
    $hubGaps = @()
    foreach ($role in 'a', 'b') {
        $log = "$run/$role/unity.log"
        if (!(Select-String -Quiet -SimpleMatch '[Campaign] complete' -LiteralPath $log)) { throw "Incomplete Unity proof $role." }
        $hubRow = Select-String -LiteralPath $log -Pattern '^\[Foundation\] hub world=\S+ actor=\d+ peer=\d+ board=\d+$'
        $field = Select-String -LiteralPath $log -Pattern '^\[Foundation\] field world=(\S+) actor=(\d+) peer=(\d+) map=(\d+) seed=(\d+) size=(\S+) metres=([\d.]+)$'
        if (!$hubRow -or !$field) { throw "Missing hub or field observation from Unity $role." }
        $fields[$role] = $field.Matches[0].Groups
        foreach ($shot in '01-hub', '02-field') {
            if ((Get-Item -LiteralPath "$run/$role/CampaignProof/$shot.png").Length -le 0) { throw "Empty screenshot $role/$shot." }
        }
        $hubRow.Line
        $field.Line
        if ($Hub) {
            $observations = Select-String -LiteralPath $log -Pattern '^\[Hub\] (\S+)'
            $stages = @($observations | ForEach-Object { $_.Matches[0].Groups[1].Value })
            foreach ($stage in 'start','rejoin','contract','roads','free-route') {
                if ($stages -notcontains $stage) { throw "Missing $stage from Unity $role." }
            }
            if ($role -eq 'b' -and $stages -notcontains 'peer') { throw 'Missing peer stock check.' }
            $hubGaps += @($observations | Where-Object { $_.Line -like '[[]Hub] GAP *' } | ForEach-Object Line)
            $observations.Line
        }
    }
    $a, $b = $fields.a, $fields.b
    if ($a[1].Value -ne $info.worldId -or $b[1].Value -ne $info.worldId -or $a[2].Value -eq $b[2].Value -or
        $a[2].Value -ne $b[3].Value -or $b[2].Value -ne $a[3].Value -or $a[4].Value -ne $b[4].Value -or
        $a[5].Value -ne $b[5].Value -or $a[6].Value -ne $b[6].Value -or $a[6].Value -ne '512x512') {
        throw 'Client observations disagree on the world, actors or district.'
    }
    if ($Hub) {
        if ($hubGaps.Count) {
            throw "H202 completed with gaps: $($hubGaps -join ' | ')"
        }
        Write-Output 'PASS H202 hub: grant, purchase, isolation, reconnect, faction errand, contract and free road.'
    }
    Write-Output 'PASS two Unity clients: hub board, free departure, shared Outskirts and movement.'
}
finally {
    foreach ($process in @($players.Values) + @($server)) {
        if (!$process.HasExited) {
            Stop-Process -InputObject $process -ErrorAction SilentlyContinue
            $null = $process.WaitForExit(5000)
        }
    }
}
