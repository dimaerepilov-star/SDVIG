#requires -Version 7.0
param([Parameter(Mandatory)]$Game,[Parameter(Mandatory)]$Run)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Hidden203.ps1"
$Game=(Resolve-Path $Game).Path
$Run=(Resolve-Path $Run).Path
$m=Get-Content "$Run/versions.json" -Raw | ConvertFrom-Json
$id=([guid]$m.worldId).ToString('N')
if($m.scenario -ne 'control' -or (Split-Path $Run -Leaf) -ne "control-$id" -or $m.endpoint -notmatch '^127\.0\.0\.1:(\d{1,5})$'){throw 'Only isolated control run accepted'}
$port=[int]$Matches[1]
if($m.server -ne (Get-FileHash "$Game/Server/Sdvig.dll").Hash -or $m.clientAssembly -ne (Get-FileHash "$Game/SdvigYard_Data/Managed/Assembly-CSharp.dll").Hash -or $m.layout -ne (Get-FileHash "$Game/settlement-layout.json").Hash){throw 'Version mismatch'}
$out=(New-Item -ItemType Directory "$Run/revisit").FullName
New-Item -ItemType Directory "$out/world" | Out-Null
foreach($file in 'world.json','world.json.sqlite'){Copy-Item -LiteralPath "$Run/world/$file" -Destination "$out/world/$file"}
$arguments="--campaign --room-loopback --stop-when-empty --home-layout 17002 --port $port --world `"$out/world/world.json`" --resume-slot $id --settlement-campaign `"$Game/settlement-layout.json`" --settlement-scenario control"
$clients=@()
$server=Start-Process "$Game/Server/Sdvig.exe" -ArgumentList $arguments -WindowStyle Hidden -WorkingDirectory $out -PassThru -RedirectStandardOutput "$out/server.log" -RedirectStandardError "$out/error.log"
try{
    $info=$null
    for($i=0;$i -lt 50 -and !$server.HasExited;$i++){
        try{$info=Invoke-RestMethod "http://127.0.0.1:$port/yard-info" -NoProxy -TimeoutSec 1;break}
        catch{Start-Sleep -Milliseconds 200}
    }
    if(!$info -or ([guid]$info.worldId).ToString('N') -ne $id){throw 'Wrong or missing server'}
    foreach($side in 'a','b'){
        $params="-batchmode -revisit204 -yardServer 127.0.0.1:$port -foundationWorld $id -campaignTest delivery-$side -proofRT -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -logFile `"$Run/$side/revisit.log`""
        $clients+=[Hidden203]::Start("$Game/SdvigYard.exe",$params,$Run)
    }
    foreach($c in $clients){if(!$c.WaitForExit(90000) -or $c.ExitCode){throw 'Revisit failed'}}
    if(!$server.WaitForExit(18000) -or $server.ExitCode){throw 'Server flush failed'}
    $w=Get-Content "$out/world/world.json" -Raw | ConvertFrom-Json -AsHashtable
    $fresh=$w.maps.Values | Where-Object region -EQ 3
    $end=Get-Content "$Run/state-after.json" -Raw | ConvertFrom-Json
    $start=Get-Content "$Run/state-before.json" -Raw | ConvertFrom-Json
    $old=@($start.cabinets.items.id)
    $ids=@($fresh.caches | Where-Object kind -EQ cabinet | ForEach-Object {$_.items.id})
    if($fresh.generation -ne $end.generation -or $fresh.generation -ne $start.generation+1 -or
       ($ids | Where-Object {$_ -in $old}) -or ($w.players.Values | Where-Object zone -NE $fresh.id)){throw 'Invalid generation or old stock'}
    @{generation=$fresh.generation;old=$old;current=$ids;world=$id} | ConvertTo-Json | Set-Content "$out/check.json"
}finally{
    foreach($p in $clients){if(!$p.HasExited){$p.Kill()}}
    if(!$server.HasExited -and !$server.WaitForExit(18000)){$server.Kill()}
}
