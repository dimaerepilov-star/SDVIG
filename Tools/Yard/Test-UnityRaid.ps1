param([Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9]+$')] [string]$Name,
      [string]$Build='artifacts/CampaignSlice',[switch]$OfflineReceipt)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "artifacts/$Name").Path
$game=(Resolve-Path $Build).Path
$mode=if($OfflineReceipt){'-offlineReceipt'}else{''}
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$listener.Start()
$port=$listener.LocalEndpoint.Port
$listener.Stop()
$server=Start-Process -FilePath "$game/Server/Sdvig.exe" -WindowStyle Hidden -ArgumentList "--campaign --room-loopback --port $port --world `"$root/world.json`"" -PassThru -RedirectStandardOutput "$root/server.log" -RedirectStandardError "$root/server-error.log"
$players=@()
try {
    for($i=0;$i -lt 50;$i++){
        if($server.HasExited){throw "server exited"}
        try { $null=Invoke-RestMethod "http://127.0.0.1:$port/yard-info" -NoProxy -TimeoutSec 2; break } catch { Start-Sleep -Milliseconds 200 }
    }
    foreach($role in 'runner','partner'){
        $path=(New-Item -ItemType Directory -Path "$root/$role").FullName
        $players+=Start-Process -FilePath "$game/SdvigYard.exe" -WindowStyle Normal -ArgumentList "-yardServer 127.0.0.1:$port -campaignTest raid-$role $mode -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile `"$path/unity.log`"" -PassThru
    }
    foreach($client in $players){
        if(!$client.WaitForExit(260000)){throw 'client timeout'}
        if($client.ExitCode){throw "Unity exited $($client.ExitCode)"}
    }
    foreach($role in 'runner','partner'){
        if(!(Select-String -Quiet -SimpleMatch '[Campaign] complete' "$root/$role/unity.log")){throw "incomplete $role"}
        "PASS $role"
    }
} finally {
    foreach($p in $players+@($server)){if(!$p.HasExited){Stop-Process -InputObject $p}}
}
