#requires -Version 7.0
param([Parameter(Mandatory)][string]$Package,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference = 'Stop'
$Package = (Resolve-Path -LiteralPath $Package).Path
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if (Test-Path -LiteralPath $Output) { throw 'Use a clean directory' }
New-Item -ItemType Directory -Path $Output | Out-Null
$installed = "$Output/Installed"
$manifest = Get-Content -LiteralPath "$Package/inventory.json" -Raw | ConvertFrom-Json
if (@(Get-ChildItem -LiteralPath $Package -Recurse -File -Force).Count -ne $manifest.Count + 1) { throw 'Unexpected package contents' }
foreach ($entry in $manifest) {
    if ((Get-FileHash -LiteralPath "$Package/$($entry.path)").Hash -ne $entry.sha256) { throw "Package mismatch $($entry.path)" }
}
Copy-Item -LiteralPath "$Package/Setup" -Destination "$Output/Negative" -Recurse
'unlicensed' | Set-Content "$Output/Negative/Files/SdvigYard_Data/unknown.resource"
try {
    & "$Output/Negative/Install.ps1" -Destination $installed
    throw 'Missing rejection'
} catch {
    if ($_.Exception.Message -ne 'Unexpected payload file') { throw }
}
function Test-Server($Path,$Label) {
    $probe = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    $probe.Start()
    $port = $probe.LocalEndpoint.Port
    $probe.Stop()
    $start = [Diagnostics.ProcessStartInfo]::new("$Path/Sdvig.exe")
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.WorkingDirectory = $Output
    $start.Environment['DOTNET_HOST_TRACE'] = '1'
    $start.Environment['DOTNET_HOST_TRACEFILE'] = "$Output/$Label.trace"
    foreach ($arg in '--campaign','--port',"$port",'--world',"$installed/CampaignData/world.json") { $start.ArgumentList.Add($arg) }
    $process = [Diagnostics.Process]::Start($start)
    try {
        for ($i = 0; $i -lt 60 -and !$process.HasExited; $i++) {
            try { $info = Invoke-RestMethod "http://127.0.0.1:$port/yard-info" -NoProxy -TimeoutSec 2; break }
            catch { Start-Sleep -Milliseconds 250 }
        }
        if (!$info.worldId) { throw "No campaign on $Label" }
        $core = ($process.Modules | Where-Object ModuleName -eq 'coreclr.dll').FileName
        if (!$core -or !$core.StartsWith([IO.Path]::GetFullPath("$Path/runtime/"),[StringComparison]::OrdinalIgnoreCase)) { throw "External runtime $core" }
        $info | ConvertTo-Json | Set-Content "$Output/$Label.json"
        return $info.worldId
    } finally {
        if (!$process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
}
& "$Package/Setup/Install.ps1" -Destination $installed
$before = (Get-FileHash "$installed/Server/Sdvig.dll").Hash
$id = Test-Server "$installed/Server" base
if (!(Test-Path "$installed/CampaignData/world.json")) { throw 'No saved campaign' }

Copy-Item "$installed/CampaignData/world.json" "$installed/CampaignData/backup.json"
$hash = (Get-FileHash "$installed/CampaignData/backup.json").Hash
& "$Package/Patch/Install.ps1" -Destination $installed
if ((Get-FileHash "$installed/CampaignData/backup.json").Hash -ne $hash) { throw 'Backup changed' }
if ((Get-FileHash "$installed/Server/Sdvig.dll").Hash -eq $before) { throw 'No server change' }
if ((Test-Server "$installed/Server" patched) -ne $id -or (Test-Server "$Package/Server" standalone) -ne $id) { throw 'World identity changed' }
try {
    & "$Package/Patch/Install.ps1" -Destination $installed
    throw 'Duplicate patch accepted'
} catch {
    if ($_.Exception.Message -ne 'Wrong patch base') { throw }
}
"Server smoke PASS. World $id. Private runtime, negative payload, patch, backup, duplicate rejection, standalone. Unity gameplay and rights NOT_RUN." | Tee-Object "$Output/result.txt"

