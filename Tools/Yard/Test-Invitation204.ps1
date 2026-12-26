#requires -Version 7.0
param([Parameter(Mandatory)][string]$Game,[Parameter(Mandatory)][string]$Output,[string]$ServerPath,[switch]$UI02)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Hidden203.ps1"
$Game=(Resolve-Path -LiteralPath $Game).Path
if(Test-Path -LiteralPath $Output){throw 'Use a fresh output directory'}
$Output=(New-Item -ItemType Directory -Path $Output).FullName
if(!$ServerPath){$ServerPath=Join-Path $Game 'Server/Sdvig.exe'}
$server=(Resolve-Path -LiteralPath $ServerPath).Path
$player=(Resolve-Path -LiteralPath (Join-Path $Game 'SdvigYard.exe')).Path
$port=Get-Random -Minimum 47000 -Maximum 48000
$endpoint="127.0.0.1:$port"
$world=Join-Path $Output 'World/world.json'
$processes=@{}
$clock=[Diagnostics.Stopwatch]::StartNew()
function Start-InvitationPlayer([string]$Role,[string]$Options) {
    $location=(New-Item -ItemType Directory -Path (Join-Path $Output $Role)).FullName
    $log=Join-Path $location 'client.log'
    $arguments="-batchmode -screen-width 1280 -screen-height 720 -campaignTest invitation204-$Role -invitationDir `"$Output`" $Options -logFile `"$log`""
    if($UI02){
        $arguments=$arguments.Replace('-batchmode',"-ui02Pair -force-d3d11 -screen-fullscreen 0 -yardProfileProof ui02 --settings-root `"$location`"")
    }
    $processes[$Role]=[Hidden203]::Start($player,$arguments,$location,$UI02.IsPresent)
}
function Wait-InvitationStep([string]$Name){
    while(!(Test-Path -LiteralPath (Join-Path $Output $Name))){
        foreach($key in $processes.Keys){
            if($processes[$key].HasExited -and $processes[$key].ExitCode -ne 0){throw "$key failed before $Name"}
        }
        if($clock.Elapsed.TotalSeconds -gt 145){throw "Timeout before $Name"}
        Start-Sleep -Milliseconds 100
    }
}
try {
    $processes['server']=[Hidden203]::Start($server,"--campaign --room-loopback --port $port --world `"$world`" --stop-when-empty",$Output)
    $info=$null
    while(!$info -and $clock.Elapsed.TotalSeconds -lt 20){
        if($processes.server.HasExited){throw 'Server stopped before first connection'}
        try {$info=Invoke-RestMethod "http://$endpoint/yard-info" -NoProxy -TimeoutSec 2}
        catch { Start-Sleep -Milliseconds 150 }
    }
    if(!$info.managed){throw 'Isolated host endpoint unavailable'}
    Start-InvitationPlayer host "-yardServer $endpoint"
    Wait-InvitationStep 'invites.tmp'
    Start-InvitationPlayer first '-yardJoin'
    Wait-InvitationStep 'joined'
    Start-InvitationPlayer second '-yardJoin'
    foreach($step in 'cancelled','survived','displaced','replacement','host-left'){Wait-InvitationStep $step}
    foreach($role in 'first','host','second'){
        $proc=$processes[$role]
        $log=Join-Path $Output "$role/client.log"
        if(!$proc.WaitForExit(35000) -or $proc.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch '[Campaign] complete')){throw "$role failed"}
        if(Select-String -LiteralPath $log -Pattern 'sdvig://|#[0-9a-fA-F]{32}|\[Campaign\] FAIL|NullReferenceException'){throw "Check $role client log"}
        Select-String -LiteralPath $log -SimpleMatch '[Campaign] PASS 204' | ForEach-Object {"$role $($_.Line)"} | Add-Content (Join-Path $Output 'results.txt')
    }
    $history=(Get-Content -Raw -LiteralPath (Join-Path $Output 'GuestProfiles/connections.txt')).Trim()
    if($history -notmatch '^127\.0\.0\.1:[0-9]{1,5}$'){throw 'History must contain one loopback address without code'}
    'PASS separate loopback server and three Unity clients' | Tee-Object -FilePath (Join-Path $Output 'results.txt') -Append
} finally {
    foreach($proc in $processes.Values){
        if(!$proc.HasExited){$proc.Kill();$proc.WaitForExit()}
        $proc.Dispose()
    }
    foreach($name in 'invites.tmp','invites.tmp.writing'){
        $temp=Join-Path $Output $name
        if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp}
    }
}
