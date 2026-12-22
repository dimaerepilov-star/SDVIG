$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot '../UnityYard/Assets/Sdvig/Scripts'
Add-Type -Path "$source/SettlementDriveRoute.cs","$source/SettlementLab.cs" -CompilerOptions '/define:SDVIG_LAB'
$points = [Sdvig.Yard.SettlementLab]::Create()
$start = -($points | Where-Object id -eq arrival).z
$finish = -($points | Where-Object id -eq north).z
if ($finish -le $start) { throw 'Invalid northbound route' }
foreach ($hz in 30,60,120) {
    $dt = 1/$hz
    $pose = [Sdvig.Yard.SettlementDriveRoute]::new()
    $pose.Z = $start
    $frames = [int][Math]::Ceiling(($finish - $start) / 10 * $hz)
    for ($i=0; $i -lt $frames+1; $i++) { $pose = $pose.Advance(1,0,$dt,0,$start,$finish) }
    if ($pose.Z -ne $finish) { throw "North limit at $hz Hz" }
    for ($i=0; $i -lt $frames+1; $i++) { $pose = $pose.Advance(-1,0,$dt,0,$start,$finish) }
    if ($pose.Z -ne $start) { throw "South limit at $hz Hz" }
    if ($pose.Advance(0,1,$dt,0,$start,$finish).Heading -ne 0) { throw 'Stationary steering' }
    for ($i=0; $i -lt 3*$hz; $i++) {
        $pose = $pose.Advance(1,1,$dt,0,$start,$finish)
        $width = 1.25*[Math]::Abs($pose.ForwardZ) + 3*[Math]::Abs($pose.ForwardX)
        if ([Math]::Abs($pose.X)+$width -gt 4.00001) { throw 'Footprint outside road' }
    }
    if ($pose.X -le 0 -or $pose.Heading -le 0 -or $pose.Advance(1,1,$dt,0,$start,$finish).X -ne $pose.X) { throw 'Turn or edge stop' }
    $reverse = $pose.Advance(-1,1,$dt,0,$start,$finish)
    if ($reverse.Heading -ge $pose.Heading -or $reverse.X -ge $pose.X) { throw 'Reverse steering' }
    $dx = $pose.DoorX-$pose.X
    $dz = $pose.DoorZ-$pose.Z
    if ([Math]::Abs($dx*$pose.ForwardX+$dz*$pose.ForwardZ) -gt .001 -or
        [Math]::Abs($dx*$pose.ForwardZ-$dz*$pose.ForwardX+2.05) -gt .001) { throw 'Exit offset' }
    Write-Output "PASS $hz Hz, round trip, heading $($pose.Heading), rotated edge and exit"
}
