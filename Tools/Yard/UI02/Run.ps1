#requires -Version 7.0
param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run,
      [ValidateSet('build','play','seal','coop','pair','legacy')][string]$Action='build',
      [ValidatePattern('^[a-z0-9_-]+$')][string]$Build,
      [int]$Width=1600,[int]$Height=900)
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$cycle=(Get-Content .forge/handoff.json -Raw|ConvertFrom-Json).cycle_id
if($cycle -ne 'ccd72896e72b4f15922145958f5df13a'){throw 'Wrong cycle'}
$out=(New-Item -ItemType Directory "$root/artifacts/UI02/$Run").FullName
$py="$HOME/.codex/tools/headroom-venv/Scripts/python.exe"
function Confirm-Space([string]$Step,[switch]$Prepare) {
    [string[]]$gate=if($Prepare){'prepare','--run',$Run}else{'check'}
    "$(Get-Date -Format o) $Step TEMP=$env:TEMP peak MiB 24576 (4096 player, 4096 server and intermediates, 4096 evidence/temp, 12288 concurrent tests)" | Add-Content "$out/storage.log"
    $result=& $py -B .forge/roles/storage.py @gate --root $root --peak-mib 24576 --path $env:TEMP
    $code=$LASTEXITCODE
    $result,"exit=$code" | Add-Content "$out/storage.log"
    if($code){throw 'Storage gate'}
    if($Prepare){return ($result[-1]|ConvertFrom-Json).scratch}
}
function Save-Revision($path){
    $scope='Server','Tests','UnityYard/Assets/Sdvig','Tools/Yard'
    $before=@{}
    foreach($line in Get-Content artifacts/UI02/base.sha256){$before[$line.Substring(66)]=$line.Substring(0,64)}
    $changed=foreach($file in git ls-files -co --exclude-standard -- @scope){
        if(!(Test-Path -LiteralPath $file -PathType Leaf)){continue}
        $hash=(Get-FileHash -LiteralPath $file).Hash
        if($before[$file] -ne $hash){"$hash  $file"}
        $before.Remove($file)
    }
    if($before.Count){throw "Missing baseline paths $($before.Keys)"}
    $changed | Sort-Object -Unique | Set-Content $path
}
if($Action -eq 'seal'){
    Confirm-Space seal
    Save-Revision "$out/revision.sha256"
    Confirm-Space patch
    & $py -B "$PSScriptRoot/Review.py" "$out/revision.sha256"
    if($LASTEXITCODE){throw 'Review patch failed'}
    (Get-FileHash "$out/revision.sha256").Hash
    return
}
if($Action -in 'build','coop'){
    $scratch=Confirm-Space build -Prepare
    if(!$scratch){throw 'Missing scratch'}
    Save-Revision "$out/revision.sha256"
    dotnet --version | Set-Content "$out/runtime.txt"
    Get-Content UnityYard/ProjectSettings/ProjectVersion.txt | Add-Content "$out/runtime.txt"
    if($Action -eq 'coop'){
        Confirm-Space tests
        dotnet build Tests/Sdvig.Tests.csproj -c Release --artifacts-path "$scratch/net" | Tee-Object "$out/tests.log"
        if($LASTEXITCODE){throw 'Tests compilation failed'}
        $runner=Get-ChildItem "$scratch/net/bin" -Recurse -Filter Sdvig.Tests.dll | Select-Object -First 1
        if(!$runner){throw 'Missing tests'}
        $env:SDVIG_CURRENT=Join-Path $runner.DirectoryName Sdvig.exe
        Get-FileHash $runner.FullName,(Join-Path $runner.DirectoryName Sdvig.dll) | Format-List | Out-File "$out/inputs.txt"
        foreach($suite in 'coop204','ui02','sqlite203','backup203','raid-loop'){
            Confirm-Space $suite
            dotnet $runner.FullName "--$suite" 2>&1 | Tee-Object "$out/$suite.log"
            if($LASTEXITCODE){throw "Regression: $suite"}
        }
        return
    }
    $game=(New-Item -ItemType Directory "$scratch/Game").FullName
    Confirm-Space server
    dotnet publish Sdvig.csproj -c Release --artifacts-path "$scratch/net" -o "$game/Server" | Tee-Object "$out/server.log"
    if($LASTEXITCODE){throw 'Server publish failed'}
    Confirm-Space client
    $data="$env:ProgramFiles/Unity/Hub/Editor/6000.3.30f1/Editor/Data"
    $rsp=Get-ChildItem UnityYard/Library/Bee/artifacts/*P.dag/Assembly-CSharp.rsp | Select-Object -First 1
    if(!$rsp){throw 'Missing cached player compiler inputs'}
    $options=Get-Content $rsp.FullName | Where-Object {$_ -notmatch '^-out:|^-refout:|^"Assets/Sdvig/Scripts/'}
    $options+='-out:"'+$scratch+'/Assembly-CSharp.dll"'
    $options+=Get-ChildItem UnityYard/Assets/Sdvig/Scripts -Filter *.cs | ForEach-Object {'"Assets/Sdvig/Scripts/'+$_.Name+'"'}
    $options | Set-Content "$scratch/compile.rsp"
    Push-Location UnityYard
    try{
        & "$data/NetCoreRuntime/dotnet.exe" "$data/DotNetSdkRoslyn/csc.dll" /noconfig /nostdlib "@$scratch/compile.rsp" | Tee-Object "$out/compiler.log"
        if($LASTEXITCODE){throw 'Managed compilation failed'}
    }finally{Pop-Location}
    foreach($item in 'SdvigYard.exe','UnityPlayer.dll','MonoBleedingEdge','SdvigYard_Data','D3D12','settlement-layout.json'){
        Copy-Item -LiteralPath "artifacts/Forge204/Game8/$item" -Destination $game -Recurse
    }
    Copy-Item -LiteralPath "$scratch/Assembly-CSharp.dll" -Destination "$game/SdvigYard_Data/Managed/Assembly-CSharp.dll" -Force
    Get-FileHash "$game/SdvigYard_Data/Managed/Assembly-CSharp.dll" | Format-List | Out-File "$out/assembly.txt"
    Save-Revision "$out/after.sha256"
    if((Get-FileHash "$out/after.sha256").Hash -ne (Get-FileHash "$out/revision.sha256").Hash){throw 'Sources changed during compilation'}
    return
}
if(!$Build){throw 'Specify build'}
$game="$root/artifacts/ForgeScratch/$cycle/$Build/Game"
. "$root/Tools/Yard/Hidden203.ps1"
Confirm-Space inputs
Get-FileHash "$game/Server/Sdvig.dll","$game/SdvigYard_Data/Managed/Assembly-CSharp.dll","$root/artifacts/UI02/$Build/revision.sha256" | Format-List | Out-File "$out/inputs.txt"
if($Action -eq 'pair'){
    Confirm-Space invitation
    & "$PSScriptRoot/../Test-Invitation204.ps1" -Game $game -Output "$out/room" -UI02
    return
}
if($Action -eq 'legacy'){
    $scratch=Confirm-Space fixture -Prepare
    dotnet build "$PSScriptRoot/Legacy/Legacy.csproj" -c Release "-p:GameServer=$game/Server" --artifacts-path $scratch | Tee-Object "$out/build.log"
    if($LASTEXITCODE){throw 'Legacy fixture build'}
    $fixture="$scratch/bin/Legacy/release/Legacy.dll"
    Confirm-Space generate
    dotnet $fixture $out
    if($LASTEXITCODE){throw 'Legacy worlds'}
    foreach($scenario in 'ui02-root-mismatch','ui02-root-busy','ui02-root-ok'){
        Confirm-Space $scenario
        $dir="$out/$scenario"
        $log="$dir/client.log"
        $port=Get-Random -Minimum 22000 -Maximum 47000
        $files=Get-ChildItem "$dir/TestData" -File | Sort-Object Name
        if($files.Count -ne 4){throw 'Expected two JSON and SQLite pairs'}
        $before=($files | Get-FileHash).Hash
        $before | Set-Content "$dir/before.sha256"
        $third=$null
        try{
            if($scenario -eq 'ui02-root-busy'){
                $third=[Hidden203]::Start("$game/Server/Sdvig.exe","--campaign --room-loopback --port $port --world `"$out/third.json`"",$out)
                $info=$null
                for($i=0;$i -lt 50;$i++){
                    try{$info=Invoke-RestMethod "http://127.0.0.1:$port/yard-info" -NoProxy -TimeoutSec 1;break}
                    catch{Start-Sleep -Milliseconds 150}
                }
                if(!$info.managed -or $third.HasExited -or $info.worldId -ne (Get-Content "$out/third.json" -Raw | ConvertFrom-Json -AsHashtable).worldId){throw 'Wrong third world'}
            }
            $options="-force-d3d11 -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -campaignTest $scenario -testPort $port -yardProfileProof ui02 --settings-root `"$dir`" -logFile `"$log`""
            $options | Add-Content "$out/inputs.txt"
            $client=[Hidden203]::Start("$game/SdvigYard.exe",$options,$dir,$true)
            try{
                if(!$client.WaitForExit(180000) -or $client.ExitCode){throw "Legacy client failed $log"}
            }finally{if(!$client.HasExited){$client.Kill($true)}}
            if(!(Select-String -Quiet -SimpleMatch '[Campaign] complete' $log)){throw "No completion $log"}
        }finally{
            if($third -and !$third.HasExited){$third.Kill();$third.WaitForExit()}
            $after=($files | Get-FileHash).Hash
            $after | Set-Content "$dir/after.sha256"
            if($scenario -ne 'ui02-root-ok' -and ($before -join ',') -ne ($after -join ',')){throw "Changed files $scenario"}
        }
    }
    Confirm-Space verify
    dotnet $fixture $out verify | Tee-Object "$out/verify.log"
    if($LASTEXITCODE){throw 'Legacy verification'}
    return
}
$port=Get-Random -Minimum 22000 -Maximum 47000
foreach($scenario in 'ui02','ui02-resume'){
    Confirm-Space $scenario

    $log="$out/$scenario.log"
    $options="-force-d3d11 -screen-fullscreen 0 -screen-width $Width -screen-height $Height -campaignTest $scenario -testPort $port -yardProfileProof ui02 --settings-root `"$out`" -logFile `"$log`""
    $options | Add-Content "$out/inputs.txt"
    $client=[Hidden203]::Start("$game/SdvigYard.exe",$options,$out,$true)
    try{
        if(!$client.WaitForExit(270000) -or $client.ExitCode){throw "Unity failed $log"}
    }finally{if(!$client.HasExited){$client.Kill($true)}}
    if(!(Select-String -Quiet -SimpleMatch '[Campaign] complete' $log)){throw "No completion $log"}
    if($scenario -eq 'ui02'){
        foreach($marker in 'PASS simulated display','PASS simulated device real clock paused=0'){
            if(!(Select-String -Quiet -SimpleMatch $marker $log)){throw "Missing $marker"}
        }
    }
}


