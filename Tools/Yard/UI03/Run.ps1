#requires -Version 7.0
param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run,
      [ValidateSet('build','play','medic','patient','lenses','tests','fixture')][string]$Action='build',
      [ValidatePattern('^[a-z0-9_-]+$')][string]$Build,
      [int]$Width=1600,[int]$Height=900,[switch]$Baseline,[switch]$Optics,[switch]$Events,[switch]$Numbers,[ValidatePattern('^[a-z0-9_-]+$')][string]$Seed)
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$cycle=(Get-Content .forge/handoff.json -Raw|ConvertFrom-Json).cycle_id
if($cycle -ne '5920cc9849584cecb6994be1da478400'){throw 'Wrong cycle'}
$out=(New-Item -ItemType Directory "$root/artifacts/UI03/$Run").FullName
$py="$PSHOME/../../python/python.exe"
function Confirm-Space([string]$Step,[switch]$Prepare) {
    [string[]]$gate=if($Prepare){'prepare','--run',$Run}else{'check'}
    "$(Get-Date -Format o) $Step TEMP=$env:TEMP peak MiB 49152 (4096 player, 4096 server and intermediates, 4096 evidence/temp, 4096 concurrent tests, 32768 concurrent runs and contingency)" | Add-Content "$out/storage.log"
    $result=& $py -B .forge/roles/storage.py @gate --root $root --peak-mib 49152 --path $env:TEMP
    $code=$LASTEXITCODE
    $result,"exit=$code" | Add-Content "$out/storage.log"
    if($code){throw 'Storage gate'}
    if($Prepare){return ($result[-1]|ConvertFrom-Json).scratch}
}
function Save-Revision($path){
    $scope='Server','Tests','UnityYard/Assets/Sdvig','Tools/Yard'
    $before=@{}
    foreach($line in Get-Content artifacts/UI03/base.sha256){$before[$line.Substring(66)]=$line.Substring(0,64)}
    $changed=foreach($file in git ls-files -co --exclude-standard -- @scope){
        if(!(Test-Path -LiteralPath $file -PathType Leaf)){continue}
        $hash=(Get-FileHash -LiteralPath $file).Hash
        if($before[$file] -ne $hash){"$hash  $file"}
        $before.Remove($file)
    }
    if($before.Count){throw "Missing baseline paths $($before.Keys)"}
    $changed | Sort-Object -Unique | Set-Content $path
}
if($Action -eq 'build'){
    $scratch=Confirm-Space build -Prepare
    if(!$scratch){throw 'Missing scratch'}
    Save-Revision "$out/revision.sha256"
    dotnet --version | Set-Content "$out/runtime.txt"
    Get-Content UnityYard/ProjectSettings/ProjectVersion.txt | Add-Content "$out/runtime.txt"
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
    # Instrument the proof in scratch only. Keep the game and UI-02 proof intact.
    $source='UnityYard/Assets/Sdvig/Scripts/CampaignUI02Proof.cs'
    $proof=Get-Content $source -Raw
    $hub='yield return Until(()=>InGame && game.state?.routes?.Length>0,"UI02 base before district transfer",20);'
    $field='yield return Until(()=>game.map?.region==1 && !game.Loading && game.player!=null,"UI02 forced loading complete",35);'
    foreach($anchor in $hub,$field){if($proof.Split([string[]]@($anchor),[StringSplitOptions]::None).Count -ne 2){throw 'Proof anchor changed'}}
    $proof=$proof.Replace($hub,$hub+@"
 
                if(testingDone)yield break;
                yield return ShotCampaign("hud-hub");
"@).Replace($field,$field+@"
 
                if(testingDone)yield break;
                yield return Until(()=>game.InField && game.Captures,"UI03 field ready",15);
                if(testingDone)yield break;
                game.Look(0,0);
                yield return new WaitForSecondsRealtime(1.2f);
                yield return ShotCampaign("hud-field");
                game.proofAim=true;
                yield return new WaitForSecondsRealtime(1.2f);
                yield return ShotCampaign("hud-aim");
                Debug.Log("[UI03] scripted proofAim viewport="+Screen.width+"x"+Screen.height+" fov="+walk.view.fieldOfView);
                game.proofAim=false;
"@)
    if(!$Baseline){
        $proof=$proof.Replace('yield return ShotCampaign("hud-hub");','yield return ShotCampaign("hud-hub"); yield return UI03EventsProof(); if(testingDone)yield break; yield return UI03Job(); if(testingDone)yield break;')
        $proof=$proof.Replace('game.proofAim=false;',@"
                game.proofAim=false;
                yield return UI03Checks();
                if(testingDone)yield break;
                yield return UI03EventsProof();
                if(testingDone)yield break;
                yield return UI03RouteProof();
                if(testingDone)yield break;
"@)
    }
    "Baseline=$Baseline" | Add-Content "$out/runtime.txt"
    $proof | Set-Content "$out/CampaignUI02Proof.cs.txt"
    $proof | Set-Content "$scratch/CampaignUI02Proof.cs"
    Get-FileHash $source,"$scratch/CampaignUI02Proof.cs","$game/Server/Sdvig.dll" | Format-List | Out-File "$out/sources.txt"
    $options+=Get-ChildItem UnityYard/Assets/Sdvig/Scripts -Filter *.cs | Where-Object Name -ne 'CampaignUI02Proof.cs' | ForEach-Object {'"Assets/Sdvig/Scripts/'+$_.Name+'"'}
    $options+='"'+$scratch+'/CampaignUI02Proof.cs"'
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
if($Action -in 'tests','fixture'){
    $scratch=Confirm-Space tests -Prepare
    dotnet build Tests/Sdvig.Tests.csproj -c Release --artifacts-path "$scratch/net" | Tee-Object "$out/tests.log"
    if($LASTEXITCODE){throw 'Tests compilation failed'}
    $runner=Get-ChildItem "$scratch/net/bin" -Recurse -Filter Sdvig.Tests.dll | Select-Object -First 1
    if(!$runner){throw 'Missing test runner'}
    if($Action -eq 'fixture'){return}
    $env:SDVIG_CURRENT=Join-Path $runner.DirectoryName Sdvig.exe
    foreach($suite in 'ui02','coop204','raid-loop'){
        Confirm-Space $suite
        dotnet $runner.FullName "--$suite" *> "$out/$suite.log"
        if($LASTEXITCODE){throw "Regression: $suite"}
    }
    return
}
if(!$Build){throw 'Specify build'}
$game="$root/artifacts/ForgeScratch/$cycle/$Build/Game"
. "$root/Tools/Yard/Hidden203.ps1"
Confirm-Space inputs
Get-FileHash "$game/Server/Sdvig.dll","$game/SdvigYard_Data/Managed/Assembly-CSharp.dll","$root/artifacts/UI03/$Build/revision.sha256" | Format-List | Out-File "$out/inputs.txt"
$port=Get-Random -Minimum 22000 -Maximum 47000
if($Action -eq 'lenses'){
    Confirm-Space lenses
    $log="$out/lenses.log"
    $options="-force-d3d11 -screen-fullscreen 0 -screen-width $Width -screen-height $Height -campaignTest ui03-lenses -testPort $port -yardProfileProof ui02 --settings-root `"$out`" -logFile `"$log`""
    $options | Add-Content "$out/inputs.txt"
    $client=[Hidden203]::Start("$game/SdvigYard.exe",$options,$out,$true)
    try{
        if(!$client.WaitForExit(300000) -or $client.ExitCode){throw "Unity failed $log"}
    }finally{if(!$client.HasExited){$client.Kill($true)}}
    if(!(Select-String -Quiet -SimpleMatch '[Campaign] complete' $log)){throw "No completion $log"}
    return
}
if($Action -in 'medic','patient'){
    Confirm-Space careWorld
    $runner=Get-ChildItem "$root/artifacts/ForgeScratch/$cycle/$Seed/net/bin" -Recurse -Filter Sdvig.Tests.dll | Select-Object -First 1
    if(!$runner){throw 'Use -Seed with test build name'}
    dotnet $runner.FullName --care-world "$out/TestData" $port *> "$out/world.log"
    if($LASTEXITCODE){throw 'Care world failed'}
    Confirm-Space $Action
    $log="$out/client.log"
    $options="-force-d3d11 -screen-fullscreen 0 -screen-width $Width -screen-height $Height -campaignTest ui03-$Action -testPort $port -yardProfileProof ui02 --settings-root `"$out`" -logFile `"$log`""
    $options | Add-Content "$out/inputs.txt"
    $client=[Hidden203]::Start("$game/SdvigYard.exe",$options,$out,$true)
    try{
        if(!$client.WaitForExit(300000) -or $client.ExitCode){throw "Unity failed $log"}
    }finally{if(!$client.HasExited){$client.Kill($true)}}
    if(!(Select-String -Quiet -SimpleMatch '[Campaign] complete' $log)){throw "No completion $log"}
    return
}
$scenarios='ui02','ui02-resume'
if($Seed){
    Confirm-Space seed
    $source="$root/artifacts/UI03/$Seed/seed"
    if(!(Test-Path "$source/TestData/Worlds")){throw 'Missing isolated seed'}
    if(!(Test-Path "$source/CampaignProof/Profiles")){throw 'Seed missing local profiles'}
    Copy-Item "$source/*" -Destination $out -Recurse
    foreach($profile in Get-ChildItem "$out/CampaignProof/Profiles" -Filter '127.0.0.1-*.txt'){
        Rename-Item -LiteralPath $profile.FullName -NewName ($profile.Name -replace '^127\.0\.0\.1-\d+-',"127.0.0.1-$port-")
    }
    $scenarios=@('ui02-resume')
    "Seed=$Seed" | Add-Content "$out/inputs.txt"
}
foreach($scenario in $scenarios){
    Confirm-Space $scenario

    $log="$out/$scenario.log"
    $extra=if($Optics){"--ui03-optics"}elseif($Numbers){"--ui03-numbers"}elseif($Events){"--ui03-events"}else{""}
    $options="$extra -force-d3d11 -screen-fullscreen 0 -screen-width $Width -screen-height $Height -campaignTest $scenario -testPort $port -yardProfileProof ui02 --settings-root `"$out`" -logFile `"$log`""
    $options | Add-Content "$out/inputs.txt"
    $client=[Hidden203]::Start("$game/SdvigYard.exe",$options,$out,$true)
    try{
        if(!$client.WaitForExit(480000) -or $client.ExitCode){throw "Unity failed $log"}
    }finally{if(!$client.HasExited){$client.Kill($true)}}
    if(!(Select-String -Quiet -SimpleMatch '[Campaign] complete' $log)){throw "No completion $log"}
    if($scenario -eq 'ui02-resume' -and (Select-String -Quiet -SimpleMatch 'Baseline=False' "$root/artifacts/UI03/$Build/runtime.txt")){
        if(!(Select-String -Quiet -SimpleMatch '[Campaign] PASS UI03 persisted delivery' $log)){throw "No UI03 route completion $log"}
    }
    if($scenario -eq 'ui02'){
        Confirm-Space snapshot
        New-Item -ItemType Directory "$out/seed" | Out-Null
        Copy-Item "$out/TestData","$out/Settings" -Destination "$out/seed" -Recurse
        New-Item -ItemType Directory "$out/seed/CampaignProof" | Out-Null
        Copy-Item "$out/CampaignProof/Profiles" "$out/seed/CampaignProof" -Recurse
        foreach($marker in 'PASS simulated display','PASS simulated device real clock paused=0'){
            if(!(Select-String -Quiet -SimpleMatch $marker $log)){throw "Missing $marker"}
        }
    }
}








