#requires -Version 7.0
# WAV frame zero corresponds to replay tick zero. Levels are linear full scale.
param(
    [string]$WavPath = "$PSScriptRoot/../artifacts/Lab201/Proof/Replay.wav",
    [string]$EventsPath = "$PSScriptRoot/../artifacts/Lab201/events.json",
    [ValidateRange(1,32767)][int]$SilenceLevel = 32,
    [switch]$SelfTest
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Measure-Replay([IO.Stream]$stream, $packet) {
    $reader = [IO.BinaryReader]::new($stream)
    function Read-Tag { [Text.Encoding]::ASCII.GetString($reader.ReadBytes(4)) }
    if ((Read-Tag) -ne 'RIFF') { throw 'Expected RIFF' }
    $end = 8L + $reader.ReadUInt32()
    if ((Read-Tag) -ne 'WAVE' -or $end -gt $stream.Length) { throw 'Invalid WAVE header' }
    $rate = 0
    $offset = 0
    while ($stream.Position -lt $end) {
        $tag = Read-Tag
        $size = $reader.ReadUInt32()
        $next = $stream.Position + $size + ($size % 2)
        if ($next -gt $end) { throw "Truncated $tag chunk" }
        if ($tag -eq 'fmt ') {
            if ($size -lt 16 -or $reader.ReadUInt16() -ne 1 -or $reader.ReadUInt16() -ne 2) { throw 'Expected PCM stereo' }
            $rate = $reader.ReadUInt32()
            $byteRate = $reader.ReadUInt32()
            if ($byteRate -ne 4L*$rate -or $reader.ReadUInt16() -ne 4 -or $reader.ReadUInt16() -ne 16) { throw 'Expected PCM16 stereo' }
        }
        if ($tag -eq 'data') { $offset = $stream.Position; $length = $size }
        $stream.Position = $next
    }
    if (!$rate -or !$offset -or !$length -or $length % 4) { throw 'Invalid WAV data' }
    if ($packet.rate -le 0) { throw 'Invalid replay rate' }
    $ticks = @($packet.events | Where-Object kind -eq shot | ForEach-Object {
        if ($null -eq $_.tick -or $_.tick -lt 0) { throw 'Invalid shot tick' }
        [long]$_.tick
    } | Sort-Object -Unique)
    if (!$ticks.Count) { throw 'No shot events' }

    $frames = $length / 4
    $stream.Position = $offset
    $peak = $silent = $clips = 0L
    $energy = 0.0
    $pending = 0
    $hits = [Collections.Generic.List[long]]::new()
    for ($i = 0; $i -lt $frames; $i++) {
        $left = [int]$reader.ReadInt16()
        $right = [int]$reader.ReadInt16()
        $level = [Math]::Max([Math]::Abs($left), [Math]::Abs($right))
        $peak = [Math]::Max($peak, $level)
        $energy += [double]$left*$left + [double]$right*$right
        if ($left -in -32768,32767) { $clips++ }
        if ($right -in -32768,32767) { $clips++ }
        if ($level -le $SilenceLevel) { $silent++; continue }
        $time = $i / $rate
        while ($pending -lt $ticks.Count -and $time -gt $ticks[$pending]/$packet.rate + 0.150000000001) { $pending++ }
        if ($pending -lt $ticks.Count -and $time -ge $ticks[$pending]/$packet.rate) {
            $hits.Add($ticks[$pending])
            $pending++
        }
    }
    [pscustomobject]@{
        Peak = $peak/32768
        RMS = [Math]::Sqrt($energy/(2*$frames))/32768
        SilentSeconds = $silent/$rate
        SilentFraction = $silent/$frames
        ClippedSamples = $clips
        ShotIntervals = $ticks.Count
        MissingTicks = @($ticks | Where-Object { !$hits.Contains($_) })
        Passed = !$clips -and $hits.Count -eq $ticks.Count
    }
}

if ($SelfTest) {
    $stream = [IO.MemoryStream]::new()
    $writer = [IO.BinaryWriter]::new($stream)
    $writer.Write([Text.Encoding]::ASCII.GetBytes('RIFF'))
    $writer.Write([int]1636)
    $writer.Write([Text.Encoding]::ASCII.GetBytes('WAVEfmt '))
    $writer.Write([int]16)
    $writer.Write([short]1)
    $writer.Write([short]2)
    $writer.Write([int]1000)
    $writer.Write([int]4000)
    $writer.Write([short]4)
    $writer.Write([short]16)
    $writer.Write([Text.Encoding]::ASCII.GetBytes('data'))
    $writer.Write([int]1600)
    $writer.Write([byte[]]::new(1600))
    $stream.Position = 44 + 150*4
    $writer.Write([short]-16384)
    $packet = @{rate=10; events=@(@{kind='shot';tick=0},@{kind='shot';tick=0})}
    $stream.Position = 0
    $result = Measure-Replay $stream $packet
    if (!$result.Passed -or $result.ShotIntervals -ne 1 -or $result.Peak -ne 0.5 -or $result.SilentFraction -ne 0.9975 -or [Math]::Abs($result.RMS-0.5/[Math]::Sqrt(800)) -gt 1e-10) { throw 'Level or timing regression' }
    $packet.events += @{kind='shot';tick=2}
    $stream.Position = 44
    $writer.Write([short]32767)
    $stream.Position = 0
    $result = Measure-Replay $stream $packet
    if ($result.Passed -or $result.ClippedSamples -ne 1 -or $result.MissingTicks.Count -ne 1 -or $result.MissingTicks[0] -ne 2) { throw 'Missing shot or clipping regression' }
    'Self-test passed'
    return
}
$packet = Get-Content -Raw -LiteralPath $EventsPath | ConvertFrom-Json
$stream = [IO.File]::OpenRead($WavPath)
try { $result = Measure-Replay $stream $packet } finally { $stream.Dispose() }
$result | ConvertTo-Json
if (!$result.Passed) { throw 'Replay audio check failed' }
