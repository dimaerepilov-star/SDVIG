#requires -Version 7.0
param([Parameter(Mandatory)]$Game,[Parameter(Mandatory)]$Patch,[Parameter(Mandatory)]$Run)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Hidden203.ps1"
$Game=(Resolve-Path $Game).Path
$Run=(New-Item $Run -ItemType Directory).FullName
$port=Get-Random -Minimum 22000 -Maximum 46000
$profile="$Run/settings/Settings/profile.json"
function Get-InstalledLedger($Path){
    $save=Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
    $players=@($save.players.PSObject.Properties.Value)
    if($players.Count -ne 1 -or !($players[0].stash | Where-Object {$_.id -gt 0 -and $_.key -eq 'bolts' -and $_.qty -gt 0})){
        throw 'Expected one player with purchased bolts'
    }
    [ordered]@{world=$save.worldId;actor=$players[0].id;wallet=$players[0].wallet;progress=$players[0].progress;stash=$players[0].stash} |
        ConvertTo-Json -Depth 30 -Compress
}
foreach($mode in 'install204','patch204'){
    if($mode -eq 'patch204'){
        & $Patch -Destination $Game
        if((Get-FileHash "$Game/Server/Sdvig.dll").Hash -eq $serverHash){throw 'Patch did not update the server'}
    }
    $version=(Get-Content "$Game/release.json" -Raw | ConvertFrom-Json).version
    $expected=if($mode -eq 'install204'){'2.0.4-rc.1'}else{'2.0.4'}
    if($version -ne $expected){throw "Wrong version $version"}
    $log="$Run/$mode.log"
    $client=[Hidden203]::Start("$Game/SdvigYard.exe","-batchmode -campaignTest $mode -proofRT -testPort $port -yardProfileProof --settings-root `"$Run/settings`" -logFile `"$log`"",$Run)
    if(!$client.WaitForExit(65000)){ $client.Kill(); throw "Timeout $mode" }
    if($client.ExitCode -or !(Select-String -LiteralPath $log -SimpleMatch '[Installed204]')){ throw "Failed $mode" }
    $world=Get-ChildItem "$Run/TestData/Worlds/*/world.json"
    if(@($world).Count -ne 1){throw 'Expected one save'}
    # The managed server finishes saving and releases its exclusive lease after Unity exits.
    for($i=0;;$i++){
        try {
            $lease=[IO.File]::Open($world.FullName+'.lock','Open','ReadWrite','None')
            $lease.Dispose()
            break
        } catch [IO.IOException] {
            if($i -ge 120){throw "Server still owns the world after $mode"}
            Start-Sleep -Milliseconds 250
        }
    }
    Copy-Item $world.FullName "$Run/$mode.json"
    $ledger=Get-InstalledLedger "$Run/$mode.json"
    $ledger | Set-Content "$Run/$mode-ledger.json"
    $settings=Get-Content $profile -Raw | ConvertFrom-Json
    if($settings.levels[0] -ne 43 -or $settings.motion -ne 21){throw 'Wrong profile'}
    Copy-Item $profile "$Run/$mode-profile.json"
    if($mode -eq 'install204'){
        $baseline=$ledger
        $serverHash=(Get-FileHash "$Game/Server/Sdvig.dll").Hash
        $profileHash=(Get-FileHash $profile).Hash
        # Explicit offline snapshot for the upgrade only. Scheduled rotation requires 30 active minutes.
        $backup=$world.FullName+'.snapshot-upgrade.bak'
        Copy-Item -LiteralPath ($world.FullName+'.sqlite') -Destination $backup
        $backupHash=(Get-FileHash $backup).Hash
    } elseif($ledger -cne $baseline -or (Get-FileHash $profile).Hash -ne $profileHash -or (Get-FileHash $backup).Hash -ne $backupHash){
        throw 'Patch changed ledger, settings or backup'
    }
}
$restore=(New-Item -ItemType Directory "$Run/restore").FullName
Copy-Item -LiteralPath $backup -Destination $restore
$slot=$world.Directory.Name
$probe=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$probe.Start()
$restorePort=$probe.LocalEndpoint.Port
$probe.Stop()
$server=[Hidden203]::Start("$Game/Server/Sdvig.exe","--campaign --room-loopback --port $restorePort --world `"$restore/world.json`" --resume-slot $slot",$restore)
try {
    $info=$null
    for($i=0;$i -lt 60 -and !$server.HasExited;$i++){
        if(!(Test-Path -LiteralPath "$restore/world.json")){Start-Sleep -Milliseconds 250;continue}
        try {$info=Invoke-RestMethod "http://127.0.0.1:$restorePort/yard-info" -NoProxy -TimeoutSec 2;break}
        catch {Start-Sleep -Milliseconds 250}
    }
    if(!$info.worldId -or ([guid]$info.worldId).ToString('N') -ne $slot -or (Get-InstalledLedger "$restore/world.json") -cne $baseline){
        throw 'Isolated backup recovery failed'
    }
    [ordered]@{world=$info.worldId;backup=$backupHash;profile=$profileHash;base=$serverHash;patched=(Get-FileHash "$Game/Server/Sdvig.dll").Hash;recovery='PASS'} |
        ConvertTo-Json | Set-Content "$Run/upgrade-check.json"
} finally {
    if(!$server.HasExited){$server.Kill();$server.WaitForExit()}
    $server.Dispose()
}
