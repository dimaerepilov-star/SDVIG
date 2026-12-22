[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference='Stop'
$local=Join-Path $OutputDirectory 'local'
& "$PSScriptRoot/Test-CampaignNetworkMeasure.ps1" -OutputDirectory $local
$run=Join-Path $OutputDirectory 'remote'
Copy-Item -LiteralPath $local -Destination $run -Recurse
$params=@{RunDirectory=$run;ServerDirectory=(Join-Path $run 'server');Synthetic=$true}
$analyze=Join-Path $PSScriptRoot 'Measure-CampaignNetwork.ps1'
function Assert-Rejection([string]$Expected,[bool]$Remote=$true) {
    try { & $analyze @params -RemoteSecond:$Remote | Out-Null }
    catch { if($_.Exception.Message.Contains($Expected)){return};throw }
    throw "Expected rejection: $Expected"
}
$dir=Join-Path $run 'client-2'
$metaFile=Join-Path $dir 'client-measure.csv'
$file=Join-Path $dir 'network.csv'
$settings=Join-Path $dir 'settings.json'
$completion=Join-Path $dir 'measure.complete'
$meta=Import-Csv -LiteralPath $metaFile
$offset=780000000000L
$epoch=[long]$meta.epochQpc
$meta.epochQpc=$epoch+$offset
$meta | Export-Csv -LiteralPath $metaFile
$rows=@(Import-Csv -LiteralPath $file)
foreach($row in $rows) {
    $row.dueQpc=[long]$row.dueQpc+$offset
    $row.qpc=[long]$row.qpc+$offset
}
$rows | Export-Csv -LiteralPath $file
Assert-Rejection 'Clients disagree on epochQpc' $false
$meta | ConvertTo-Json | Set-Content -LiteralPath $settings
Assert-Rejection 'ended early'
([long](Get-Content -LiteralPath $completion -Raw)+$offset) | Set-Content -LiteralPath $completion
$result=& $analyze @params -RemoteSecond
if ($result.kind -ne 'synthetic' -or $result.ac2713 -ne 'NOT_RUN' -or
    $result.clockSynchronization -ne 'NOT_VERIFIED' -or $result.internetRoute -ne 'NOT_VERIFIED' -or
    $result.networkStatus -ne 'PASS' -or $result.clients[1].onTime -ne 570 -or
    $result.clients[1].epochQpc -ne $meta.epochQpc -or $result.server.ticks -ne 15000) {throw 'Remote baseline failed.'}
$meta.frequency=[long]$meta.frequency+1
$meta | ConvertTo-Json | Set-Content -LiteralPath $settings
Assert-Rejection 'Remote settings disagree on frequency'
$meta.frequency=[long]$meta.frequency-1
$meta.epochQpc=$epoch
$meta | ConvertTo-Json | Set-Content -LiteralPath $settings
Assert-Rejection 'Remote settings disagree on epochQpc'
$meta.epochQpc=$epoch+$offset
$meta | ConvertTo-Json | Set-Content -LiteralPath $settings
$reply=$rows | Where-Object { $_.id -eq 2 -and $_.kind -eq 'received' }
$send=$rows | Where-Object { $_.id -eq 2 -and $_.kind -eq 'sent' }
$original=$reply.qpc
$reply.qpc=[long]$reply.dueQpc+1
$send.qpc=[long]$reply.dueQpc+2
$rows | Export-Csv -LiteralPath $file
Assert-Rejection 'does not match the server log'
$send.qpc=$reply.dueQpc
$reply.qpc=$original
$serverTime=$reply.serverQpc
$reply.serverQpc=$epoch-1
$rows | Export-Csv -LiteralPath $file
Assert-Rejection 'does not match the server log'
$probes=Join-Path $params.ServerDirectory 'server-probes.csv'
$serverRows=@(Import-Csv -LiteralPath $probes)
$probe=$serverRows | Where-Object { $_.actor -eq $meta.actor -and $_.id -eq 2 }
$probe.qpc=$epoch-1
$serverRows | Export-Csv -LiteralPath $probes
$bad=& $analyze @params -RemoteSecond
if($bad.clients[1].outsideServerWindow -ne 1 -or $bad.clients[1].onTime -ne 569 -or $bad.networkStatus -ne 'FAIL'){throw 'Out-of-window server sample accepted.'}
$probe.qpc=$reply.serverQpc=$serverTime
$serverRows | Export-Csv -LiteralPath $probes
$rows | Export-Csv -LiteralPath $file
$restored=& $analyze @params -RemoteSecond
if($restored.networkStatus -ne 'PASS'){throw 'Restored fixture failed.'}
'PASS synthetic remote QPC: independent epoch, local rejection, completion, settings frequency/epoch, reply ordering, server correlation and window. No synchronization or internet verified.'
