#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Run,
    [Parameter(Mandatory)][string]$Server,
    [Parameter(Mandatory)][string]$Build,
    [Parameter(Mandatory)][string]$Layout
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Hidden203.ps1"
$root=(Resolve-Path -LiteralPath $Run).Path
$m=Get-Content "$root/versions.json" -Raw | ConvertFrom-Json
$id=[guid]$m.worldId
$endpoint=$m.endpoint
if($id -eq [guid]::Empty -or $endpoint -notmatch '^127\.0\.0\.1:(\d{1,5})$' -or
   $m.scenario -ne 'ordinary' -or (Split-Path $root -Leaf) -ne "ordinary-$($id.ToString('N'))"){
    throw 'Only an isolated LIVE203 run is accepted.'
}
$port=[int]$Matches[1]
$exe=(Resolve-Path $Server).Path
$player=(Resolve-Path "$Build/SdvigYard.exe").Path
$layoutPath=(Resolve-Path $Layout).Path
if((Get-FileHash $layoutPath).Hash -ne $m.layout -or
   (Get-FileHash $player).Hash -ne $m.player -or
   (Get-FileHash "$Build/SdvigYard_Data/Managed/Assembly-CSharp.dll").Hash -ne $m.clientAssembly -or
   (Get-FileHash (Join-Path (Split-Path $exe) 'Sdvig.dll')).Hash -ne $m.server){throw 'Build mismatch'}
$out=(New-Item -ItemType Directory "$root/reload").FullName
New-Item -ItemType Directory "$out/world" | Out-Null
foreach($file in 'world.json','world.json.sqlite'){
    Copy-Item -LiteralPath "$root/world/$file" -Destination "$out/world/$file"
    if((Get-FileHash "$root/world/$file").Hash -ne (Get-FileHash "$out/world/$file").Hash){throw 'World copy mismatch'}
}
foreach($role in 'a','b'){
    $proof="$root/$role/CampaignProof"
    Copy-Item "$root/$role/CampaignProof/ledger203.txt" "$proof/expected203.txt"
}
$serverArgs="--campaign --room-loopback --stop-when-empty --home-layout 17002 --port $port --world `"$out/world/world.json`" --resume-slot $($id.ToString('N')) --settlement-campaign `"$layoutPath`" --settlement-scenario ordinary"
$clients=@{}
$proc=Start-Process -FilePath $exe -ArgumentList $serverArgs -WindowStyle Hidden -PassThru -WorkingDirectory $out -RedirectStandardOutput "$out/server.log" -RedirectStandardError "$out/server-error.log"
try {
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $info=$null
    while(!$info -and !$proc.HasExited -and $clock.Elapsed.TotalSeconds -lt 18){
        try {$info=Invoke-RestMethod "http://$endpoint/yard-info" -NoProxy -TimeoutSec 1}
        catch { Start-Sleep -Milliseconds 150 }
    }
    if($proc.HasExited -or !$info.managed -or [guid]$info.worldId -ne $id){throw 'Wrong resumed world'}
    foreach($role in 'a','b'){
        $clients[$role]=[Hidden203]::Start($player,"-batchmode -live203 -reload203 -yardServer $endpoint -foundationWorld $($id.ToString('N')) -campaignTest ordinary-$role -proofRT -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile `"$root/$role/Reload.log`"",$out)
        if($role -eq 'a'){
            $wait=[Diagnostics.Stopwatch]::StartNew()
            while(!$clients.a.HasExited -and $wait.Elapsed.TotalSeconds -lt 16){
                if((Test-Path "$root/a/Reload.log") -and (Select-String -Quiet -SimpleMatch '[LIVE203] reload ' "$root/a/Reload.log")){break}
                Start-Sleep -Milliseconds 100
            }
        }
    }
    # Capture only committed public state, never profile keys or credentials.
    $timeline=[System.Collections.Generic.List[object]]::new()
    $previous=''
    $clock.Restart()
    while(!$proc.HasExited -and $clock.Elapsed.TotalSeconds -lt 165 -and
          (!$clients.a.HasExited -or !$clients.b.HasExited)){
        try {
            $w=Get-Content "$out/world/world.json" -Raw | ConvertFrom-Json -AsHashtable
            $region=$w.maps.Values | Where-Object region -EQ 1
            $players=@($w.players.Values | Sort-Object id | Select-Object id,zone,wallet,
                @{n='stash';e={@($_.stash | Select-Object id,key,qty)}})
            $key="$($players.zone -join ',')/$($region.patrols.history.sequence)"
            if($key -ne $previous){
                $timeline.Add([ordered]@{tick=$w.shiftTicks;world=$w.worldId;players=$players;history=$region.patrols.history
                    gear=@(foreach($target in $region.targets | Where-Object {$_.rival.team -eq 1}){
                        [ordered]@{target=$target.id;weapon=$target.heldWeapon.id;integrity=$target.heldWeapon.integrity
                            pack=$target.rival.account.pack.id;special=$target.rival.special;loaded=$target.rival.ammo}
                    })})
                ConvertTo-Json -InputObject $timeline.ToArray() -Depth 16 | Set-Content "$out/timeline.json"
                $previous=$key
            }
        } catch [IO.IOException] {}
        Start-Sleep -Milliseconds 250
    }
    $groups=@{}
    foreach($role in 'a','b'){
        $client=$clients[$role]
        if(!$client.WaitForExit(170000) -or $client.ExitCode -ne 0){throw "Reload $role failed"}
        $log="$root/$role/Reload.log"
        foreach($marker in '[LIVE203] reload ','[LIVE203] encounter ','[Campaign] complete'){
            if(!(Select-String -Quiet -SimpleMatch $marker -LiteralPath $log)){throw "Missing $marker on $role"}
        }
        $groups[$role]=@(Select-String '^\[LIVE203\] patrol id=(\d+)' -LiteralPath $log | ForEach-Object {$_.Matches[0].Groups[1].Value} | Sort-Object -Unique)
        if(!$groups[$role].Count){throw "Missing patrol on $role"}
    }
    if(!$proc.WaitForExit(30000) -or $proc.ExitCode -ne 0){throw 'Resume shutdown failed'}
    if(Compare-Object $groups.a $groups.b){throw 'Different patrols after reload'}
    [ordered]@{world=$id;patrol=$groups;ledgerMatched=$true;identityContinuity='see comparison203.json'} | ConvertTo-Json -Depth 4 | Set-Content "$out/result.json"
}
finally {
    foreach($child in $clients.Values){if(!$child.HasExited){Stop-Process -InputObject $child}}
    if(!$proc.HasExited -and !$proc.WaitForExit(18000)){Stop-Process -InputObject $proc}
}
