#requires -Version 7.0
param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run,
      [ValidateSet('build','managed','baseline','raid','restart','layout','seal')][string]$Action='build',
      [ValidatePattern('^[a-z0-9_-]+$')][string]$Build,
      [ValidatePattern('^[a-z0-9_-]+$')][string]$Previous,
      [int]$Width=1600,[int]$Height=900)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
Set-Location $root
$cycle=(Get-Content .forge/handoff.json -Raw|ConvertFrom-Json).cycle_id
$base="$root/artifacts/ForgeScratch/$cycle"
$out="$root/artifacts/UI01/$Run"
New-Item -ItemType Directory -Path $out | Out-Null
$py="$HOME/AppData/Roaming/uv/python/cpython-3.12.16-windows-x86_64-none/python.exe"
$gate=@('check')
if($Action -in 'build','managed'){$gate=@('prepare','--run',$Run)}
"$(Get-Date -Format o) $Action TEMP=$env:TEMP peak 24576 MiB: project and imports 12288, player 4096, logs and temp 4096, concurrent core tests 4096" | Set-Content "$out/storage.log"
& $py .forge/roles/storage.py @gate --root $root --peak-mib 24576 --path $env:TEMP | Tee-Object "$out/storage.log" -Append
$code=$LASTEXITCODE
"exit=$code" | Add-Content "$out/storage.log"
if($code){throw 'Storage gate'}
function Write-Revision([string]$Path) {
    $files=@(git diff --name-only HEAD -- UnityYard/Assets/Sdvig/Scripts Tools/Yard/UI01 Tools/Yard/Hidden203.ps1) +
           @(git ls-files --others --exclude-standard -- UnityYard/Assets/Sdvig/Scripts Tools/Yard/UI01 Tools/Yard/Hidden203.ps1)
    $files | Sort-Object -Unique | ForEach-Object { "$((Get-FileHash -LiteralPath $_).Hash)  $_" } | Set-Content $Path
    Get-FileHash $Path
}
if($Action -eq 'seal'){Write-Revision "$out/revision.sha256";return}
. "$root/Tools/Yard/Hidden203.ps1"
if($Action -in 'build','managed'){
    $scratch=(Get-Content "$out/storage.log" | Where-Object {$_ -match '"scratch"'} | ConvertFrom-Json).scratch
    if(!$scratch){throw 'Missing scratch'}
    if($Action -eq 'managed'){
        Write-Revision "$out/revision.sha256"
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
        $game=(New-Item -ItemType Directory "$scratch/Game").FullName
        foreach($item in 'SdvigYard.exe','UnityPlayer.dll','MonoBleedingEdge','SdvigYard_Data','D3D12','settlement-layout.json'){
            Copy-Item -LiteralPath "artifacts/Forge204/Game8/$item" -Destination $game -Recurse
        }
        Copy-Item -LiteralPath "$scratch/Assembly-CSharp.dll" -Destination "$game/SdvigYard_Data/Managed/Assembly-CSharp.dll" -Force
        Get-FileHash "$game/SdvigYard_Data/Managed/Assembly-CSharp.dll" | Format-List | Out-File "$out/assembly.txt"
        return
    }
    $project=(New-Item -ItemType Directory "$scratch/UnityYard").FullName
    Write-Revision "$out/revision.sha256"
    foreach($part in 'Assets/Sdvig','Assets/Sdvig.meta','Assets/Settings','Assets/Settings.meta','Packages','ProjectSettings','Library/PackageCache'){
        New-Item -ItemType Directory -Force (Split-Path "$project/$part") | Out-Null
        Copy-Item -LiteralPath "UnityYard/$part" -Destination "$project/$part" -Recurse
    }
    $env:SDVIG_YARD_OUT="$scratch/Game"
    $unity="$env:ProgramFiles/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe"
    $process=[Hidden203]::Start($unity,"-batchmode -quit -buildTarget Win64 -projectPath `"$project`" -executeMethod Sdvig.Yard.Editor.YardScene.Windows -logFile `"$out/unity.log`"",$scratch)
    if(!$process.WaitForExit(900000)){throw 'Build timed out'}
    if($process.ExitCode -or !(Test-Path "$scratch/Game/SdvigYard.exe")){throw "Unity build failed $out/unity.log"}
    Get-FileHash "$scratch/Game/SdvigYard_Data/Managed/Assembly-CSharp.dll" | Format-List | Out-File "$out/assembly.txt"
    return
}
if(!$Build){throw 'Specify build'}
$game="$base/$Build/Game"
$serverPath="$root/artifacts/Forge204/Game8/Server/Sdvig.exe"
$layout="$game/settlement-layout.json"
Get-FileHash $layout,$serverPath,"$game/SdvigYard_Data/Managed/Assembly-CSharp.dll" | Format-List | Out-File "$out/inputs.txt"
if($Action -eq 'restart'){
    if(!$Previous){throw 'Specify previous raid'}
    $profiles=(New-Item -ItemType Directory "$out/CampaignProof/Profiles").FullName
    Copy-Item -LiteralPath "$root/artifacts/UI01/$Previous/CampaignProof/Profiles/Controls" -Destination "$profiles/Controls" -Recurse
}
$legacy=(New-Item -ItemType Directory "$out/Settings").FullName
'{"schema":1,"levels":[37,49,61,83],"muted":true,"motion":28}' | Set-Content "$legacy/profile.json"
$before=(Get-Content "$legacy/profile.json" -Raw | ConvertFrom-Json | ConvertTo-Json -Compress)
# A closed, isolated second campaign. Do not mount it on the running server.
$other=(New-Item -ItemType Directory "$out/OtherWorld").FullName
foreach($file in 'world.json','world.json.sqlite'){
    Copy-Item -LiteralPath "$root/artifacts/UI01/baseline08/world/$file" -Destination $other
}
$prior=(Get-FileHash "$other/world.json","$other/world.json.sqlite").Hash -join ','
"Before $prior $before" | Add-Content "$out/inputs.txt"
$id=[guid]::NewGuid().ToString('N')
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$listener.Start()
try{$port=$listener.LocalEndpoint.Port}finally{$listener.Stop()}
New-Item -ItemType Directory "$out/world" | Out-Null
$server=[Hidden203]::Start($serverPath,"--campaign --room-loopback --stop-when-empty --home-layout 17002 --port $port --world `"$out/world/world.json`" --create-slot $id --difficulty 0 --settlement-campaign `"$layout`" --settlement-scenario control",$out)
try{
    $ready=$null
    for($i=0;$i -lt 60;$i++){
        if($server.HasExited){throw "Server exited $($server.ExitCode)"}
        try{$ready=Invoke-RestMethod "http://127.0.0.1:$port/yard-info" -NoProxy -TimeoutSec 1;break}
        catch{Start-Sleep -Milliseconds 200}
    }
    if(!$ready -or ([guid]$ready.worldId).ToString('N') -ne $id){throw 'Wrong test world'}
    $client=[Hidden203]::Start("$game/SdvigYard.exe","-force-d3d11 -screen-fullscreen 0 -screen-width $Width -screen-height $Height -campaignTest ui01 -yardProfileProof ui01 --settings-root `"$out`" -ui01-$Action -yardServer 127.0.0.1:$port -foundationWorld $id -logFile `"$out/Player.log`"",$out,$true)
    try{
        if(!$client.WaitForExit(270000) -or $client.ExitCode){throw "Unity failed $out/Player.log"}
    }finally{if(!$client.HasExited){$client.Kill()}}
    if(!$server.WaitForExit(20000) -or $server.ExitCode){throw 'Server flush'}
    $after=(Get-Content "$legacy/profile.json" -Raw | ConvertFrom-Json | ConvertTo-Json -Compress)
    $later=(Get-FileHash "$other/world.json","$other/world.json.sqlite").Hash -join ','
    "After $later $after" | Add-Content "$out/inputs.txt"
    if($later -ne $prior -or $before -ne $after){throw 'Other world or legacy profile changed'}
    "Legacy profile unchanged $before" | Add-Content "$out/inputs.txt"
    if(!(Select-String -Quiet -SimpleMatch '[Campaign] complete' "$out/Player.log")){throw 'No completion'}
}finally{if(!$server.HasExited){$server.Kill()}}
