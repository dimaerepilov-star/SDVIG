#requires -Version 7.0
param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_-]+$')][string]$Run,
      [ValidateSet('build','tests')][string]$Action='build')
$ErrorActionPreference='Stop'
$root=(Get-Item "$PSScriptRoot/../../..").FullName
Set-Location $root
$cycle=(Get-Content .forge/handoff.json -Raw|ConvertFrom-Json).cycle_id
if($cycle -ne 'a2e792315bc44dc9a884a59560f0d192'){throw 'Wrong cycle'}
$out=(New-Item -ItemType Directory "$root/artifacts/UI08/$Run").FullName
$py="$HOME/.codex/tools/headroom-venv/Scripts/python.exe"
function Confirm-Space([string]$Step,[switch]$Prepare,[string]$Registration=$Run) {
    [string[]]$gate=if($Prepare){'prepare','--run',$Registration}else{'check'}
    "$(Get-Date -Format o) $Step TEMP=$env:TEMP peak MiB 49152 (4096 player, 4096 server and intermediates, 4096 evidence/temp, 4096 concurrent tests, 32768 concurrent runs and contingency)" | Add-Content "$out/storage.log"
    $result=& $py -B .forge/roles/storage.py @gate --root $root --peak-mib 49152 --path $env:TEMP
    $code=$LASTEXITCODE
    $result,"exit=$code" | Add-Content "$out/storage.log"
    if($code){throw 'Storage gate'}
    if($Prepare){return ($result[-1]|ConvertFrom-Json).scratch}
}
function Save-Revision($path){
    $scope='Server','Tests','UnityYard/Assets/Sdvig','Tools/Yard'
    $files=foreach($file in git -c core.quotepath=false ls-files -co --exclude-standard -- @scope){
        if(!(Test-Path -LiteralPath $file -PathType Leaf)){continue}
        $hash=(Get-FileHash -LiteralPath $file).Hash
        "$hash  $file"

    }

    $files | Sort-Object -Unique | Set-Content $path
    if($path.EndsWith("revision.sha256")){
        $base=@{}
        foreach($line in Get-Content artifacts/UI07/b12/revision.sha256){$base[$line.Substring(66)]=$line.Substring(0,64)}
        $diff=foreach($line in $files){
            $file=$line.Substring(66)
            if($base[$file] -ne $line.Substring(0,64)){
                [pscustomobject]@{path=$file;before=$base[$file];after=$line.Substring(0,64)}
            }
            $base.Remove($file)
        }
        if($base.Count){throw "Missing baseline paths $($base.Keys)"}
        $diff|Export-Csv "$out/change.csv" -NoTypeInformation
    }
}
if($Action -eq 'build'){
    $scratch=Confirm-Space build -Prepare
    if(!$scratch){throw 'Missing scratch'}
    Save-Revision "$out/revision.sha256"
    dotnet --version | Set-Content "$out/runtime.txt"
    Get-Content UnityYard/ProjectSettings/ProjectVersion.txt | Add-Content "$out/runtime.txt"
    # Keep generated C# and test worlds outside the replaceable Player directory.
    $net=Confirm-Space managed -Prepare -Registration "$Run-net"
    if(!$net){throw "Missing managed output"}
    $game=(New-Item -ItemType Directory "$scratch/Game").FullName
    Confirm-Space server
    dotnet publish Sdvig.csproj -c Release -p:NuGetAudit=false --artifacts-path "$net/net" -o "$game/Server" | Tee-Object "$out/server.log"
    if($LASTEXITCODE){throw 'Server publish failed'}
    Confirm-Space testcompiler
    dotnet build Tests/Sdvig.Tests.csproj -c Release -p:NuGetAudit=false --artifacts-path "$net/net" | Tee-Object "$out/tests.log"
    if($LASTEXITCODE){throw 'Tests compilation failed'}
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
if($Action -eq 'tests'){
    $scratch=Confirm-Space tests -Prepare
    Save-Revision "$out/revision.sha256"
    Confirm-Space testcompiler
    dotnet build Tests/Sdvig.Tests.csproj -c Release -p:NuGetAudit=false --artifacts-path "$scratch/net" | Tee-Object "$out/tests.log"
    if($LASTEXITCODE){throw 'Tests compilation failed'}
    Save-Revision "$out/after.sha256"
    if((Get-FileHash "$out/after.sha256").Hash -ne (Get-FileHash "$out/revision.sha256").Hash){throw 'Sources changed during compilation'}
}
