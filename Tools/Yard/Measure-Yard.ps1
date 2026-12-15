# Standard comparison for the two real renderers. Run from the repository root with PowerShell 7.
[CmdletBinding()]
param(
    [string]$Client='.local/yard-06-play',
    [string]$Server='.local/yard-06-server',
    [string]$Output='.local/yard-check/comparison',
    [ValidateSet('Both','Unity','Web')][string]$Mode='Both'
)

$ErrorActionPreference='Stop'
$folder=[IO.Path]::GetFullPath($Output)
[void][IO.Directory]::CreateDirectory($folder)
$config=(Resolve-Path -LiteralPath 'Tests/yard-view.json').Path
$route=Get-Content -Raw -LiteralPath $config|ConvertFrom-Json
$testRoot=[IO.Path]::GetFullPath('.local/yard-check')
[void][IO.Directory]::CreateDirectory($testRoot)
$counters=[Diagnostics.PerformanceCounterCategory]::new('GPU Engine')
$cpuCount=[Environment]::ProcessorCount
function Get-YardSampleTime { [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() }

function Measure-YardRun([string]$Kind) {
    $unity=$Kind -eq 'Unity'
    $log=Join-Path $folder "$Kind.log"
    if(Test-Path -LiteralPath $log){ throw "Please choose an unused output directory for $Kind" }
    $results=[Collections.Generic.List[object]]::new()
    $gpu=[Collections.Generic.List[object]]::new()
    $targets=@()
    if($unity){
        $exe=Join-Path (Resolve-Path -LiteralPath $Client).Path 'SdvigYard.exe'
        $arguments="-yardProof -yardCompare `"$config`" -yardMeasure -screen-fullscreen 0 -screen-width $($route.width) -screen-height $($route.height) -logFile `"$log`""
        $launched=Get-YardSampleTime
        $test=Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -ArgumentList $arguments -PassThru -WindowStyle Normal
        $ids=@($test.Id)
    }else{
        Add-Type -LiteralPath (Join-Path $Server 'Sdvig.dll')
        foreach($seed in @(17002,17005)){
            $data=[Sdvig.Messages]::Scene([Sdvig.Sector]::Generate(2,'drone',$seed),[Sdvig.Player]::new())
            [IO.File]::WriteAllBytes((Join-Path $testRoot "classic-$seed.json"),$data)
        }
        $arguments="Tests/browser.mjs --yard-compare --measure `"--folder=$Server`""
        $test=Start-Process -FilePath 'node.exe' -ArgumentList $arguments -PassThru -WindowStyle Hidden -RedirectStandardOutput $log -RedirectStandardError "$log.stderr"
        $ids=@()
    }
    $start=Get-YardSampleTime
    try {
        while(!$test.WaitForExit(1000)){
            if((Get-YardSampleTime)-$start -gt 345000){throw "$Kind timeout"}
            if(!$ids.Count){
                $line=Get-Content -LiteralPath $log|Where-Object {$_ -match '^\[Yard17\] ids '}
                if(!$line){continue}
                $ids=@(($line -split ' ' | Select-Object -Skip 2)|ForEach-Object {[int]$_})
            }
            if(!$targets.Count){
                $targets=@(Get-Process -Id $ids -ErrorAction SilentlyContinue|Where-Object {
                    if($unity){$_.ProcessName -eq 'SdvigYard'}else{$_.ProcessName -eq 'msedge'}
                })
            }
            if(!$gpu.Count){
                $pidList=$targets.Id -join '|'
                foreach($name in $counters.GetInstanceNames()){
                    if($name -match "^pid_($pidList)_.*_engtype_3D$"){
                        $counter=[Diagnostics.PerformanceCounter]::new('GPU Engine','Utilization Percentage',$name,$true)
                        [void]$counter.NextValue()
                        $gpu.Add($counter)
                    }
                }
            }
            $cpu=0.0; $private=0L; $active=0
            foreach($p in $targets){
                $p.Refresh()
                if($p.HasExited){continue}
                $cpu+=$p.TotalProcessorTime.TotalSeconds
                $private+=$p.PrivateMemorySize64
                $active++
            }
            $load=0.0
            $gpuValid=$gpu.Count -gt 0
            foreach($g in $gpu){
                # On a counter reset Windows can report a huge unsigned delta.
                # Reject that interval only. A sum over several engines can exceed 100.
                try {
                    $usage=$g.NextValue()
                    if([double]::IsFinite($usage) -and $usage -ge 0 -and $usage -le 100){$load+=$usage}
                    else{$gpuValid=$false}
                } catch [InvalidOperationException] { $gpuValid=$false }
            }
            $time=Get-YardSampleTime
            if($prior -and $active -eq $prior.Active -and $time -gt $prior.Time){
                $results.Add([pscustomobject]@{
                    start=$prior.Time; end=$time; processes=$active
                    cpu=[Math]::Round(($cpu-$prior.CPU)*100000/(($time-$prior.Time)*$cpuCount),3)
                    gpu3D=if($gpuValid){[Math]::Round($load,3)}else{$null}
                    privateMiB=[Math]::Round($private/1MB,2)
                })
            }
            $prior=@{Time=$time;CPU=$cpu;Active=$active}
        }
    } finally {
        foreach($c in $gpu){$c.Dispose()}
        foreach($p in $targets){$p.Dispose()}
        if(!$test.HasExited){[void]$test.CloseMainWindow()}
    }
    if($test.ExitCode -ne 0){throw "$Kind failed (see $log)"}
    $lines=Get-Content -LiteralPath $log|Where-Object {$_ -like '[[]Yard17] *'}
    $lines
    if(!($lines -match 'comparison complete')){throw 'No completion marker'}
    if(!$unity){ $launched=[long](($lines -match ' launched ')[0].Split(' ')[2]) }
    $first=[long](($lines -match ' first ')[0].Split(' ')[2])
    $window=($lines -match ' interval ')[0].Split(' ')
    $capture=@($results|Where-Object {$_.start -ge [long]$window[2] -and $_.end -le [long]$window[3]})
    $capture|Export-Csv -LiteralPath (Join-Path $folder "$Kind.csv")
    if($capture.Count -lt 10){throw 'Insufficient samples'}
    $runs=@()
    [long]$begin=$window[2]
    foreach($line in ($lines -match ' timing ')){
        $fields=$line.Split(' ')
        $end=$begin+[long][Math]::Round([double]$fields[3])
        $matched=@($capture|Where-Object {$_.start -ge $begin -and $_.end -le $end})
        $memory=$matched.privateMiB|Measure-Object -Average -Maximum
        $gpuStats=$matched | Where-Object { $null -ne $_.gpu3D } | Measure-Object -Property gpu3D -Average
        $runs+=[ordered]@{
            frames=[int]$fields[2]; durationMs=[double]$fields[3]; fps=[double]$fields[4]
            p50Ms=[double]$fields[5]; p95Ms=[double]$fields[6]; p99Ms=[double]$fields[7]
            samples=$matched.Count
            cpuPercent=[Math]::Round(($matched.cpu|Measure-Object -Average).Average,2)
            gpuSamples=$gpuStats.Count
            gpu3DPercent=if($gpuStats.Count){[Math]::Round($gpuStats.Average,2)}else{$null}
            meanPrivateMiB=[Math]::Round($memory.Average,1); peakPrivateMiB=$memory.Maximum
        }
        $begin=$end
    }
    if($runs.Count -ne $route.passes){throw 'Missing pass'}
    [ordered]@{kind=$Kind; toFrameMs=($first-$launched);logicalProcessors=$cpuCount
        renderer=($lines -match ' first ')[0].Split(' / ',2)[1]; runs=$runs
    } | ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $folder "$Kind.json") -Encoding utf8
    $source=if($unity){Join-Path $Client 'YardProof'}else{'.local/shots'}
    foreach($seed in @(17002,17005)){
        foreach($view in $route.views){
            $name=$Kind.ToLowerInvariant()+"-$seed-$($view.name).png"
            $file=Get-Item -LiteralPath (Join-Path $source $name)
            if(([DateTimeOffset]$file.LastWriteTimeUtc).ToUnixTimeMilliseconds() -lt $launched){throw "Stale screenshot $name"}
            Copy-Item -LiteralPath $file.FullName -Destination $folder
        }
    }
}

if($Mode -ne 'Web'){ Measure-YardRun 'Unity' }
if($Mode -ne 'Unity'){ Measure-YardRun 'Web' }
