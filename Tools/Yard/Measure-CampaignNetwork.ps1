[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RunDirectory,
    [Parameter(Mandatory)][string]$ServerDirectory,
    [switch]$Synthetic,
    [switch]$RemoteSecond,
    [switch]$RequireRaid
)

$ErrorActionPreference = 'Stop'
$run = (Resolve-Path -LiteralPath $RunDirectory).Path
$server = (Resolve-Path -LiteralPath $ServerDirectory).Path
$metadata = Get-Content -LiteralPath (Join-Path $server 'server-measure.json') -Raw | ConvertFrom-Json
$frequency = [long]$metadata.frequency
function Check($Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}
function ValidId($Value) {
    $parsed = [guid]::Empty
    [guid]::TryParseExact([string]$Value, 'D', [ref]$parsed) -and $parsed -ne [guid]::Empty
}
Check ($metadata.schema -eq 1 -and $frequency -gt 0 -and (ValidId $metadata.sessionId) -and
    (ValidId $metadata.worldId) -and (ValidId $metadata.serverBuild) -and $metadata.version -and $metadata.protocol) 'Invalid server identity.'

$clients = @(foreach ($number in 1..2) {
    $dir = Join-Path $run "client-$number"
    $record = @(Import-Csv -LiteralPath (Join-Path $dir 'client-measure.csv'))
    Check ($record.Count -eq 1) "Expected one settings row for client $number."
    $record = $record[0]
    Check ($record.schema -eq '1' -and [int]$record.client -eq $number -and [int]$record.actor -gt 0 -and
        $record.worldId -eq $metadata.worldId -and $record.serverSession -eq $metadata.sessionId -and
        $record.protocol -ceq $metadata.protocol -and [long]$record.frequency -eq $frequency -and
        (ValidId $record.runId) -and (ValidId $record.clientBuild) -and $record.pass -and $record.version) "Client $number identity differs from server."
    [pscustomobject]@{ dir=$dir; meta=$record }
})
$first = $clients[0].meta
$second = $clients[1].meta
foreach ($field in 'runId','pass','clientBuild','version') {
    Check ($first.$field -ceq $second.$field) "Clients disagree on $field."
}
if ($RemoteSecond) {
    $remoteFile = Join-Path $clients[1].dir 'settings.json'
    $remote = Get-Content -LiteralPath $remoteFile -Raw | ConvertFrom-Json
    foreach ($field in 'runId','pass','worldId','serverSession','protocol','client','actor','frequency','epochQpc') {
        Check ($second.$field -ceq [string]$remote.$field) "Remote settings disagree on $field."
    }
    Check ([long]$second.epochQpc -gt 0) 'Invalid remote measurement epoch.'
} else {
    Check ($first.epochQpc -ceq $second.epochQpc) 'Clients disagree on epochQpc.'
}
Check ([int]$first.actor -ne [int]$second.actor) 'Clients recorded the same actor.'
$epoch = [long]$first.epochQpc
Check ($epoch -gt 0) 'Invalid measurement epoch.'
$end = $epoch + 600 * $frequency
function Milliseconds([long]$Value) { 1000.0 * $Value / $frequency }
function Stats([double[]]$Values) {
    if (!$Values.Count) { return $null }
    [Array]::Sort($Values)
    $m = $Values | Measure-Object -Average -Maximum -Minimum
    [pscustomobject]@{ count=$Values.Count; min=$m.Minimum; mean=$m.Average; p99=$Values[[int][Math]::Ceiling($Values.Count*.99)-1]; max=$m.Maximum }
}

$probes = @{}
$serverSeen = @{}
foreach ($row in (Import-Csv -LiteralPath (Join-Path $server 'server-probes.csv'))) {
    if ($row.runId -ne $first.runId) { continue }
    $actor = [int]$row.actor
    $id = [int]$row.id
    Check ($actor -in @([int]$first.actor,[int]$second.actor) -and $id -ge 1 -and $id -le 600) 'Unexpected server probe identity.'
    $key = "$actor/$id/$($row.qpc)"
    Check (!$probes.ContainsKey($key)) "Duplicate server probe $key."
    $probes[$key] = $row
    $serverSeen["$actor/$id"] = $true
}

$clientResults = @(foreach ($client in $clients) {
    $number = [int]$client.meta.client
    $actor = [int]$client.meta.actor
    $independent = $RemoteSecond -and $number -eq 2
    $clientEpoch = [long]$client.meta.epochQpc
    $clientEnd = $clientEpoch + 600*$frequency
    $complete = [long](Get-Content -LiteralPath (Join-Path $client.dir 'measure.complete') -Raw)
    Check ($complete -ge $clientEnd+$frequency) "Client $number ended early."
    $attempts = @{}
    $replies = @{}
    $duplicates = 0
    foreach ($row in (Import-Csv -LiteralPath (Join-Path $client.dir 'network.csv'))) {
        $id = [int]$row.id
        $time = [long]$row.qpc
        $due = $clientEpoch + ($id-1)*$frequency
        Check ($id -ge 1 -and $id -le 600 -and [long]$row.dueQpc -eq $due -and $time -ge $due -and
            $time -le $complete -and [int]$row.actor -eq $actor) "Invalid row for client $number probe $id."
        if ($row.kind -in 'sent','missed') {
            Check (!$attempts.ContainsKey($id)) "Repeated attempt for client $number probe $id."
            if ($row.kind -eq 'sent') { Check ($time -lt $due+$frequency) "Client $number sent probe $id outside its slot." }
            $attempts[$id] = $row
            continue
        }
        Check ($row.kind -eq 'received' -and $attempts.ContainsKey($id) -and $attempts[$id].kind -eq 'sent') "Reply without a send for client $number probe $id."
        $serverQpc = [long]$row.serverQpc
        $key = "$actor/$id/$serverQpc"
        # QPC origins differ across machines. Only same-clock timestamps can be ordered.
        $sentAt = [long]$attempts[$id].qpc
        Check ($probes.ContainsKey($key) -and $sentAt -le $time -and
            ($independent -or ($sentAt -le $serverQpc -and $serverQpc -le $time)) -and
            [int]$row.online -eq [int]$probes[$key].online) "Client $number probe $id does not match the server log."
        if ($replies.ContainsKey($id)) { $duplicates++; continue }
        $replies[$id] = $row
    }
    Check ($attempts.Count -eq 600) "Incomplete client $number schedule."
    $rows = @(foreach ($id in 1..600) {
        $sent = $attempts[$id]
        $reply = $replies[$id]
        $atServer = $serverSeen.ContainsKey("$actor/$id")
        Check (!$atServer -or $sent.kind -eq 'sent') "Server logged an unsent probe for client $number probe $id."
        $rtt = if ($reply) { [long]$reply.qpc-[long]$sent.qpc }
        $status = if ($sent.kind -eq 'missed') { 'notSent' }
            elseif (!$reply) { 'lost' }
            elseif ([long]$reply.qpc -ge $clientEnd -or $rtt*10 -gt $frequency) { 'late' }
            elseif ($independent -and ([long]$reply.serverQpc -lt $epoch -or [long]$reply.serverQpc -ge $end)) { 'outsideServerWindow' }
            elseif ([int]$reply.online -ne 2) { 'wrongClientCount' }
            else { 'onTime' }
        [pscustomobject]@{ id=$id; dueQpc=$sent.dueQpc; observedQpc=$sent.qpc; replyQpc=$reply.qpc;
            serverQpc=$reply.serverQpc; seenByServer=$atServer; rttMs=if ($reply) { Milliseconds $rtt }; online=$reply.online; status=$status }
    })
    $rows | Export-Csv -LiteralPath (Join-Path $client.dir 'ping-results.csv')
    $onTime = @($rows | Where-Object status -eq 'onTime').Count
    $notSent = @($rows | Where-Object status -eq 'notSent').Count
    [pscustomobject]@{client=$number;actor=$actor;epochQpc=$clientEpoch;scheduled=600;sent=600-$notSent;onTime=$onTime;
        outsideServerWindow=@($rows | Where-Object status -eq 'outsideServerWindow').Count;
        notSent=$notSent;lost=@($rows | Where-Object status -eq 'lost').Count;late=@($rows | Where-Object status -eq 'late').Count;
        lostBeforeServer=@($rows | Where-Object {$_.status -eq 'lost' -and !$_.seenByServer}).Count;
        lostAfterServer=@($rows | Where-Object {$_.status -eq 'lost' -and $_.seenByServer}).Count;
        wrongClientCount=@($rows | Where-Object status -eq 'wrongClientCount').Count;duplicateReplies=$duplicates;
        rttMs=(Stats @($rows | Where-Object {$null -ne $_.rttMs} | ForEach-Object rttMs));pass=($notSent -eq 0 -and $onTime -ge 570)}
})

$allTicks = @(Import-Csv -LiteralPath (Join-Path $server 'server-ticks.csv'))
$before = -1
$after = -1
for ($i=0; $i -lt $allTicks.Count; $i++) {
    $qpc = [long]$allTicks[$i].qpc
    Check ($i -eq 0 -or $qpc -gt [long]$allTicks[$i-1].qpc) 'Unordered server tick timestamps before filtering.'
    if ($qpc -lt $epoch) { $before = $i }
    if ($after -lt 0 -and $qpc -ge $end) { $after = $i }
}
Check ($before -ge 0 -and $after -gt $before) 'Server tick log does not bracket the full window.'
$firstTick = $before+1
Check ($after-$firstTick -ge 2) 'Insufficient server ticks in the window.'
$simulationStep = $allTicks[$firstTick].simulationStep
$step = [double]::Parse($simulationStep,[Globalization.CultureInfo]::InvariantCulture)
Check ([double]::IsFinite($step) -and $step -gt 0) 'Invalid target simulation step.'
for ($i=$before; $i -le $after; $i++) {
    $tick = $allTicks[$i]
    Check ([long]$tick.frequency -eq $frequency -and $tick.simulationStep -ceq $simulationStep -and
        [long]$tick.simulationEndQpc -ge [long]$tick.qpc) 'Invalid server tick clock or simulation step.'
    if ($i -eq $before -or [long]$tick.tick -eq [long]$allTicks[$i-1].tick+1) { continue }
    if ($i -eq $firstTick) { throw 'Missing or unordered server ticks at window start.' }
    if ($i -eq $after) { throw 'Missing or unordered server ticks at window end.' }
    throw 'Missing or unordered server ticks inside the window.'
}
$ticks = @($allTicks[$firstTick..($after-1)])
$raid=$null
if($RequireRaid){
    $actors=@([int]$first.actor,[int]$second.actor) | Sort-Object
    $zone=[int]$ticks[0].zone
    $generation=[int]$ticks[0].generation
    Check ($zone -gt 0 -and $generation -ge 0) 'No raid at the beginning of the measurement.'
    # Include the two ticks bracketing the window. Lost probes still have a
    # scheduled slot covered by the server clock and the continuous pair log.
    foreach($row in @($allTicks[$before..$after]) + @($probes.Values)){
        Check ($row.online -eq '2' -and $row.actorA -ceq [string]$actors[0] -and
            $row.actorB -ceq [string]$actors[1] -and $row.zone -ceq [string]$zone -and
            $row.region -eq '3' -and $row.generation -ceq [string]$generation) "Invalid shared raid at server QPC $($row.qpc)."
    }
    $raid=[pscustomobject]@{actors=$actors;zone=$zone;region=3;generation=$generation;
        startQpc=$epoch;endQpc=$end;beforeQpc=$allTicks[$before].qpc;afterQpc=$allTicks[$after].qpc;
        ticks=$ticks.Count;serverProbes=$probes.Count;uniqueProbes=$serverSeen.Count}
}
$intervals = @(for ($i=1; $i -lt $ticks.Count; $i++) {
    Milliseconds ([long]$ticks[$i].qpc-[long]$ticks[$i-1].qpc)
})
$elapsed = ([long]$ticks[-1].qpc-[long]$ticks[0].qpc)/$frequency
$networkPass = @($clientResults | Where-Object { !$_.pass }).Count -eq 0

$evidencePaths = @((Join-Path $server 'server-measure.json'),(Join-Path $server 'server-probes.csv'),(Join-Path $server 'server-ticks.csv'))
if ($RemoteSecond) { $evidencePaths += $remoteFile }
foreach ($client in $clients) {
    foreach ($name in 'client-measure.csv','network.csv','measure.complete') { $evidencePaths += Join-Path $client.dir $name }
}
$missing = @()
if (!$Synthetic) {
    $expected = @((Join-Path $server 'server.log'),(Join-Path $run 'client-1/Player.log'),(Join-Path $run 'client-2/Player.log'),
        (Join-Path $run 'outcome.json'),(Join-Path $run 'money-items.json'))
    foreach ($path in $expected) {
        if ((Test-Path -LiteralPath $path -PathType Leaf) -and (Get-Item -LiteralPath $path).Length -gt 0) { $evidencePaths += $path }
        else { $missing += $path }
    }
    $serverLog = Join-Path $server 'server.log'
    if ((Test-Path -LiteralPath $serverLog -PathType Leaf) -and
        !(Select-String -LiteralPath $serverLog -SimpleMatch "CampaignMeasure server session=$($metadata.sessionId) world=$($metadata.worldId) build=$($metadata.serverBuild)" -Quiet)) {
        $missing += 'Server log identity marker'
    }
    foreach ($name in 'outcome.json','money-items.json') {
        $path = Join-Path $run $name
        if (!(Test-Path -LiteralPath $path -PathType Leaf) -or !(Get-Item -LiteralPath $path).Length) { continue }
        $record = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
        $actors = (@([int]$first.actor,[int]$second.actor) | Sort-Object) -join ','
        if ($record.runId -ne $first.runId -or $record.worldId -ne $first.worldId -or $record.serverSession -ne $first.serverSession -or
            $record.pass -cne $first.pass -or (($record.actors | Sort-Object) -join ',') -ne $actors) {
            $missing += "$name identity marker"
        }
    }
    foreach ($client in $clients) {
        $log = Join-Path $client.dir 'Player.log'
        $meta = $client.meta
        if ((Test-Path -LiteralPath $log -PathType Leaf) -and
            !(Select-String -LiteralPath $log -SimpleMatch "CampaignMeasure client run=$($meta.runId) session=$($meta.serverSession) world=$($meta.worldId) actor=$($meta.actor) build=$($meta.clientBuild)" -Quiet)) {
            $missing += "Client $($meta.client) log identity marker"
        }
        $screens = Join-Path $client.dir 'screens'
        $shots = @(Get-ChildItem -LiteralPath $screens -Filter '*.png' -File -ErrorAction SilentlyContinue | Where-Object Length -gt 0)
        if ($shots.Count) { $evidencePaths += $shots.FullName } else { $missing += $screens }
    }
}
$evidence = @(foreach ($path in $evidencePaths) {
    $hash = Get-FileHash -LiteralPath $path -Algorithm SHA256
    [pscustomobject]@{path=$hash.Path;sha256=$hash.Hash.ToLowerInvariant()}
})
$summary = [pscustomobject]@{
    schema=1;kind=if ($Synthetic) {'synthetic'} elseif ($RemoteSecond) {'remote-second-unity'} else {'local-unity'};runId=$first.runId;pass=$first.pass;
    remoteSecond=[bool]$RemoteSecond;clockSynchronization='NOT_VERIFIED';internetRoute='NOT_VERIFIED';
    worldId=$first.worldId;serverSession=$metadata.sessionId;protocol=$metadata.protocol;
    clientBuild=$first.clientBuild;clientVersion=$first.version;serverBuild=$metadata.serverBuild;serverVersion=$metadata.version;
    epochQpc=$epoch;frequency=$frequency;networkStatus=if ($networkPass) {'PASS'} else {'FAIL'};
    ac2713=if ($Synthetic) {'NOT_RUN'} elseif (!$networkPass) {'FAIL'} elseif ($missing.Count) {'INCOMPLETE'} else {'REVIEW'};
    raid=$raid;clients=$clientResults;server=[pscustomobject]@{targetStepSeconds=$step;targetHz=1/$step;actualHz=($ticks.Count-1)/$elapsed;
        ticks=$ticks.Count;twoOnline=@($ticks | Where-Object online -eq '2').Count;stepMs=(Stats $intervals);
        simulationMs=(Stats @($ticks | ForEach-Object { Milliseconds ([long]$_.simulationEndQpc-[long]$_.qpc) }))};
    missingEvidence=$missing;evidence=$evidence
}
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $run 'summary.json') -Encoding utf8
$summary
