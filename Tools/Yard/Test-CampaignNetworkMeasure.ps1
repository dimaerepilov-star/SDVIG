[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $OutputDirectory) { throw 'Use a new directory for synthetic measurements.' }
$run = (New-Item -ItemType Directory -Path $OutputDirectory).FullName
$server = (New-Item -ItemType Directory -Path (Join-Path $run 'server')).FullName
$analyze = Join-Path $PSScriptRoot 'Measure-CampaignNetwork.ps1'
$frequency = 10000000L
$epoch = 3000000000L
$end = $epoch+600*$frequency
$runId = [guid]::NewGuid().ToString('D')
$world = [guid]::NewGuid().ToString('D')
$session = [guid]::NewGuid().ToString('D')
$build = [guid]::NewGuid().ToString('D')
$meta = @{schema=1;worldId=$world;sessionId=$session;serverBuild=[guid]::NewGuid();frequency=$frequency;protocol='sdvig-campaign-v7';version='fixture'}
$meta | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $server 'server-measure.json')

function Check($Condition,[string]$Message) { if (!$Condition) { throw $Message } }
function Reject([string]$Message) {
    try { & $analyze -RunDirectory $run -ServerDirectory $server -Synthetic | Out-Null }
    catch { Check ($_.Exception.Message -like "*$Message*") $_.Exception.Message; return }
    throw "Expected rejection: $Message"
}
function Export-Rows($Rows,[string]$File) { $Rows | Export-Csv -LiteralPath $File }

$probeRows = [Collections.Generic.List[object]]::new()
foreach ($client in 1..2) {
    $dir = (New-Item -ItemType Directory -Path (Join-Path $run "client-$client")).FullName
    $actor = 10+$client
    Export-Rows ([pscustomobject]@{schema=1;runId=$runId;pass='fixed';worldId=$world;serverSession=$session;
        protocol=$meta.protocol;client=$client;actor=$actor;epochQpc=$epoch;frequency=$frequency;clientBuild=$build;version='fixture'}) (Join-Path $dir 'client-measure.csv')
    $end+$frequency | Set-Content -LiteralPath (Join-Path $dir 'measure.complete')
    $rows = foreach ($id in 1..600) {
        $due = $epoch+($id-1)*$frequency
        $sent = if ($id -eq 600) { $due+9000000L } else { $due }
        $atServer = $sent+200000L
        $online = if ($id -eq 572) {1} else {2}
        [pscustomobject]@{kind='sent';id=$id;dueQpc=$due;qpc=$sent;actor=$actor;online=0;serverQpc=0}
        if ($id -le 573 -or $id -eq 600) {
            $probeRows.Add([pscustomobject]@{runId=$runId;actor=$actor;id=$id;qpc=$atServer;online=$online})
        }
        if ($id -le 572 -or $id -eq 600) {
            $rtt = switch ($id) { 570 {1000000L}; 571 {1000001L}; 600 {1000000L}; default {300000L} }
            $reply = [pscustomobject]@{kind='received';id=$id;dueQpc=$due;qpc=$sent+$rtt;actor=$actor;online=$online;serverQpc=$atServer}
            $reply
            if ($id -eq 1) { $reply }
        }
    }
    Export-Rows $rows (Join-Path $dir 'network.csv')
}
$probeFile = Join-Path $server 'server-probes.csv'
Export-Rows $probeRows $probeFile
$ticks = for ($i=-1; $i -le 15000; $i++) {
    $qpc = $epoch+$i*400000L
    [pscustomobject]@{tick=$i+2;qpc=$qpc;simulationEndQpc=$qpc+20000;simulationStep='0.03333333333333333';frequency=$frequency;online=2}
}
$tickFile = Join-Path $server 'server-ticks.csv'
Export-Rows $ticks $tickFile

$pass = & $analyze -RunDirectory $run -ServerDirectory $server -Synthetic
Check ($pass.networkStatus -eq 'PASS' -and $pass.ac2713 -eq 'NOT_RUN' -and $pass.clients[0].onTime -eq 570 -and
    $pass.clients[1].onTime -eq 570 -and $pass.clients[0].lostAfterServer -eq 1 -and $pass.clients[0].lostBeforeServer -eq 26 -and
    $pass.clients[0].duplicateReplies -eq 1 -and $pass.clients[0].late -eq 2 -and $pass.clients[0].wrongClientCount -eq 1 -and
    [math]::Abs($pass.server.actualHz-25) -lt .00001 -and $pass.server.targetHz -eq 30) '570 on time, duplicate, loss, or actual server cadence check failed.'
$withoutEvidence = & $analyze -RunDirectory $run -ServerDirectory $server
Check ($withoutEvidence.ac2713 -eq 'INCOMPLETE') 'Measurement alone was accepted as live evidence.'

$networkFile = Join-Path $run 'client-2/network.csv'
$original = Get-Content -LiteralPath $networkFile -Raw
$rows = @(Import-Csv -LiteralPath $networkFile)
$threshold = $rows | Where-Object { $_.id -eq '570' -and $_.kind -eq 'received' }
$threshold.qpc = [long]$threshold.qpc+1
Export-Rows $rows $networkFile
$fail = & $analyze -RunDirectory $run -ServerDirectory $server -Synthetic
Check ($fail.networkStatus -eq 'FAIL' -and $fail.clients[0].pass -and $fail.clients[1].onTime -eq 569) '569/600 on one client must fail the pair.'

$rows = @(ConvertFrom-Csv -InputObject $original | Where-Object { $_.id -ne '600' -or $_.kind -ne 'received' })
($rows | Where-Object id -eq '600').kind = 'missed'
Export-Rows $rows $networkFile
Export-Rows @($probeRows | Where-Object { $_.actor -ne 12 -or $_.id -ne 600 }) $probeFile
$missed = & $analyze -RunDirectory $run -ServerDirectory $server -Synthetic
Check ($missed.clients[1].notSent -eq 1 -and $missed.clients[1].onTime -eq 570 -and $missed.networkStatus -eq 'FAIL') 'A missed slot must not count as a sent request.'

Set-Content -LiteralPath $networkFile -Value $original.TrimEnd()
Export-Rows @($probeRows | Where-Object { $_.actor -ne 12 -or $_.id -ne 1 }) $probeFile
Reject 'does not match the server log'
Export-Rows $probeRows $probeFile
$clientMeta = Join-Path $run 'client-2/client-measure.csv'
$originalMeta = Get-Content -LiteralPath $clientMeta -Raw
Set-Content -LiteralPath $clientMeta -Value $originalMeta.Replace($session,[guid]::NewGuid().ToString('D')).TrimEnd()
Reject 'identity differs'
Set-Content -LiteralPath $clientMeta -Value $originalMeta.TrimEnd()

# Keep both enclosing timestamps while removing the ticks at one boundary.
Export-Rows @($ticks[0],$ticks[1],$ticks[2],$ticks[-1]) $tickFile
Reject 'at window end'
Export-Rows @($ticks | Where-Object tick -ne 2) $tickFile
Reject 'at window start'
Export-Rows @($ticks | Where-Object tick -ne ($ticks[-1].tick-1)) $tickFile
Reject 'at window end'
$swapped = $ticks.Clone()
$swapped[0],$swapped[1] = $swapped[1],$swapped[0]
Export-Rows $swapped $tickFile
Reject 'Unordered server tick timestamps'
$swapped = $ticks.Clone()
$swapped[-2],$swapped[-1] = $swapped[-1],$swapped[-2]
Export-Rows $swapped $tickFile
Reject 'Unordered server tick timestamps'

Export-Rows $ticks $tickFile
$restored = & $analyze -RunDirectory $run -ServerDirectory $server -Synthetic
Check ($restored.networkStatus -eq 'PASS' -and $restored.server.ticks -eq 15000 -and
    $restored.server.targetHz -eq 30 -and [math]::Abs($restored.server.actualHz-25) -lt .00001) 'Complete log failed after restoring both enclosing ticks.'
Write-Output 'PASS synthetic campaign measurement: 570/569, 100 ms boundary, window end, loss, missed slots, duplicates, evidence and session mismatch, actual server cadence.'
Write-Output 'PASS synthetic server tick coverage: short log, missing window start/end, unordered clocks at both boundaries, and complete 25 Hz log.'
