[CmdletBinding()]
param([switch]$Measure)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path $root 'artifacts/Lab2000'
$data = Join-Path $build 'Settlement-2000'
$packet = Join-Path $data 'simulation.json'
if (!(Test-Path -LiteralPath $packet)) { throw 'Run Tests with --settlement-lab first.' }
if ($Measure) {
    $exe = Join-Path $build 'StreetLab.exe'
    $start = [DateTime]::UtcNow
    $player = Start-Process -FilePath $exe -WorkingDirectory $build -WindowStyle Normal -PassThru -ArgumentList @(
        '-screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -requireSimulation'
        '-logFile run.log'
    )
    if (!$player.WaitForExit(90000)) { throw "Lab timed out, check run.log (PID $($player.Id))" }
    if ($player.ExitCode -ne 0) { throw "Unity exited $($player.ExitCode), check run.log" }
    foreach ($name in 'unity-replay.csv','points.csv','fullhd.png','fullhd.txt') {
        if ((Get-Item -LiteralPath (Join-Path $data $name)).LastWriteTimeUtc -lt $start) { throw "Stale file: $name" }
    }
}
$points = Get-FileHash -LiteralPath (Join-Path $data 'points.csv')
$server = Get-FileHash -LiteralPath (Join-Path $data 'server.csv')
if ($points.Hash -ne $server.Hash) { throw 'District manifest mismatch' }
$frames = (Get-Content -Raw -LiteralPath $packet | ConvertFrom-Json).samples
$unity = @(Import-Csv -LiteralPath (Join-Path $data 'unity-replay.csv'))
if ($frames.Count -lt 2 -or $frames.Count -ne $unity.Count) { throw 'Replay length mismatch' }
for ($i=0; $i -lt $frames.Count; $i++) {
    $a = $frames[$i]
    $b = $unity[$i]
    $cell = [Math]::Floor($a.x/64) + 4*[Math]::Floor($a.z/64)
    if ($a.tick -ne [int]$b.tick -or $a.intent -cne $b.intent -or $cell -ne [int]$b.cell -or
        [Math]::Abs($a.x-[double]$b.x) -gt 0.0001 -or [Math]::Abs($a.z+[double]$b.z) -gt 0.0001) {
        throw "Unity coordinate, cell or intent mismatch at sample $i"
    }
}
$png = [IO.File]::ReadAllBytes((Join-Path $data 'fullhd.png'))
if ([BitConverter]::ToString($png,0,8) -ne '89-50-4E-47-0D-0A-1A-0A' -or
    [BitConverter]::ToString($png,16,8) -ne '00-00-07-80-00-00-04-38') { throw 'Expected a 1920x1080 PNG' }
$stats = Get-Content -LiteralPath (Join-Path $data 'fullhd.txt')
foreach ($pattern in '^1920x1080 ', '^pass 1 .*max_ms=', '^reload_ms=', '^pass 2 .*max_ms=') {
    if (@($stats -match $pattern).Count -ne 1) { throw "Missing or duplicate benchmark line: $pattern" }
}
$stats
"PASS 1920x1080 PNG, two passes, district manifest, $($unity.Count) simulation samples"
