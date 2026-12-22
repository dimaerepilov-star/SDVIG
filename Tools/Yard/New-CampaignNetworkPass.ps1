[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RunDirectory,
    [Parameter(Mandatory)][string]$ServerDirectory,
    [Parameter(Mandatory)][ValidatePattern('\A[A-Za-z0-9._+-]{1,80}\z')][string]$Pass,
    [Parameter(Mandatory)][ValidateRange(1,2147483647)][int]$FirstActor,
    [Parameter(Mandatory)][ValidateRange(1,2147483647)][int]$SecondActor,
    [ValidateRange(5,180)][int]$StartInSeconds=30
)

$ErrorActionPreference='Stop'
if ($FirstActor -eq $SecondActor) { throw 'The two profiles must have distinct actor IDs.' }
if (Test-Path -LiteralPath $RunDirectory) { throw 'Use a new pass directory.' }
$server = Get-Content -LiteralPath (Join-Path $ServerDirectory 'server-measure.json') -Raw | ConvertFrom-Json
$frequency = [Diagnostics.Stopwatch]::Frequency
if ($server.schema -ne 1 -or $server.frequency -ne $frequency -or !$server.sessionId -or !$server.worldId -or !$server.protocol) {
    throw 'The server metadata or local QPC frequency is incompatible.'
}
$run = (New-Item -ItemType Directory -Path $RunDirectory).FullName
$runId = [guid]::NewGuid().ToString('D')
$epoch = [Diagnostics.Stopwatch]::GetTimestamp() + [long]$StartInSeconds*$frequency
$actors = $FirstActor,$SecondActor
foreach ($slot in 1..2) {
    $dir = (New-Item -ItemType Directory -Path (Join-Path $run "client-$slot")).FullName
    $file = Join-Path $dir 'settings.json'
    [ordered]@{
        runId=$runId;pass=$Pass;worldId=$server.worldId;serverSession=$server.sessionId;protocol=$server.protocol
        client=$slot;actor=$actors[$slot-1];epochQpc=$epoch;frequency=$frequency
    } | ConvertTo-Json | Set-Content -LiteralPath $file -Encoding utf8
    $file
}
