#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Run,
    [Parameter(Mandatory)][string]$Server,
    [Parameter(Mandatory)][string]$Layout
)

$ErrorActionPreference='Stop'
. "$PSScriptRoot/PatrolTrialWorldEvidence.ps1"
$root=(Resolve-Path -LiteralPath $Run).Path
$exe=(Resolve-Path -LiteralPath $Server).Path
$layoutPath=(Resolve-Path -LiteralPath $Layout).Path
$metadata=Get-Content -LiteralPath "$root/versions.json" -Raw | ConvertFrom-Json
$worldId=[guid]$metadata.worldId
if($worldId -eq [guid]::Empty -or $metadata.scenario -ne 'ordinary' -or
    (Get-FileHash -LiteralPath $layoutPath).Hash -ne $metadata.layout -or
    (Get-FileHash -LiteralPath (Join-Path (Split-Path $exe) 'Sdvig.dll')).Hash -ne $metadata.server){
    throw 'Resume requires the same ordinary slot, layout, and server binary.'
}
$source="$root/world/world.json"
$trace="$root/world/patrol-trace.jsonl"
$sourceHash=(Get-FileHash -LiteralPath $source).Hash
$traceHash=(Get-FileHash -LiteralPath $trace).Hash
$world=Get-Content -LiteralPath $source -Raw | ConvertFrom-Json -AsHashtable
$rows=@(Get-Content -LiteralPath $trace | ForEach-Object {$_ | ConvertFrom-Json -AsHashtable})
if($rows[0].kind -ne 'trial' -or [guid]$rows[0].worldId -ne $worldId -or
    [guid]$world.worldId -ne $worldId -or $world.settlementScenario -ne 'ordinary' -or
    $world.settlementLayoutHash -ne $metadata.layout){
    throw 'Source is not the matching dedicated ordinary test world.'
}
$events=@($rows | Where-Object kind -EQ surrender)
$out=(New-Item -ItemType Directory -Path "$root/reload").FullName
$result=[ordered]@{worldId=$worldId;sourceSha256=$sourceHash;traceSha256=$traceHash;serverSha256=$metadata.server;status='NOT_RUN'}
if(!$events.Count){
    $result['reason']='No surrender event in this run.'
    $result | ConvertTo-Json | Set-Content -LiteralPath "$out/result.json"
    return
}
foreach($event in $events){
    if($event.detail.held -le 0 -or $event.detail.held -ne $event.detail.weapon -or !(Verify-SurrenderItem $world $event)){
        throw 'Pre-reload snapshot does not contain exactly the handed-off item.'
    }
}
$folder=(New-Item -ItemType Directory -Path "$out/world").FullName
$copy="$folder/world.json"
Copy-Item -LiteralPath $source -Destination $copy
if((Get-FileHash -LiteralPath $copy).Hash -ne $sourceHash){throw 'Snapshot changed during copy.'}
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$listener.Start()
try {$port=$listener.LocalEndpoint.Port} finally {$listener.Stop()}
$serverArgs="--campaign --room-loopback --stop-when-empty --home-layout 17002 --port $port --world `"$copy`" --resume-slot $($worldId.ToString('N')) --settlement-campaign `"$layoutPath`" --settlement-scenario ordinary"
$serverArgs | Set-Content -LiteralPath "$out/arguments.txt"
$proc=Start-Process -FilePath $exe -ArgumentList $serverArgs -WindowStyle Hidden -PassThru `
    -WorkingDirectory $out -RedirectStandardOutput "$out/server.log" -RedirectStandardError "$out/server-error.log"
try{
    $ready=$null
    $clock=[Diagnostics.Stopwatch]::StartNew()
    while(!$ready -and !$proc.HasExited -and $clock.Elapsed.TotalSeconds -lt 12){
        try {$ready=Invoke-RestMethod "http://127.0.0.1:$port/yard-info" -TimeoutSec 1}
        catch {Start-Sleep -Milliseconds 150}
    }
    if(!$ready -or [guid]$ready.worldId -ne $worldId){throw 'Resumed server did not advertise the expected slot.'}
    if(!$proc.WaitForExit(36000) -or $proc.ExitCode -ne 0){throw 'Restarted server did not exit cleanly.'}
    if(Test-Path -LiteralPath "$folder/patrol-trace.jsonl"){throw 'Trace unexpectedly enabled on resume.'}
    if(Select-String -LiteralPath "$out/server-error.log" -SimpleMatch 'Ошибка сохранения' -Quiet){throw 'Reloaded world did not save.'}
    $reloaded=Get-Content -LiteralPath $copy -Raw | ConvertFrom-Json -AsHashtable
    if([guid]$reloaded.worldId -ne $worldId -or $reloaded.settlementLayoutHash -ne $metadata.layout -or
        ($events | Where-Object {!(Verify-SurrenderItem $reloaded $_)})){
        throw 'Reload did not preserve the slot and the unique handed-off item.'
    }
    if((Get-FileHash -LiteralPath $source).Hash -ne $sourceHash -or (Get-FileHash -LiteralPath $trace).Hash -ne $traceHash){
        throw 'Original trial evidence changed during reload.'
    }
    $result['status']='PASS'
    $result['reloadedSha256']=(Get-FileHash -LiteralPath $copy).Hash
    $result['weapons']=@($events | ForEach-Object {[ordered]@{actor=$_.actor;cache=$_.detail.surrenderCache;id=$_.detail.weapon}})
    $result | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath "$out/result.json"
    Get-Content -LiteralPath "$out/result.json"
} finally {
    if(!$proc.HasExited){$proc.Kill();$proc.WaitForExit()}
    $proc.Dispose()
}
