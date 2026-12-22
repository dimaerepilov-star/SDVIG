#requires -Version 7.0
param([Parameter(Mandatory)][string]$Player, [Parameter(Mandatory)][string]$Output,
    [ValidateNotNullOrEmpty()][string]$Scratch)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$Player = (Resolve-Path -LiteralPath $Player).Path
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if (Test-Path -LiteralPath $Output) { throw 'Use a new output directory' }
$dotnet = Split-Path (Get-Command dotnet.exe).Source
$runtime = '10.0.15'
$fxr = '11.0.0'
$unity = ((Get-Content "$root/UnityYard/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
if ($PSBoundParameters.ContainsKey('Scratch')) {
    $work = (Resolve-Path -LiteralPath $Scratch).Path
    if (!(Test-Path -LiteralPath $work -PathType Container) -or (Get-ChildItem -LiteralPath $work -Force)) {
        throw 'Scratch must be an empty registered directory'
    }
    # storage.py validates the active cycle, registered path and directory identity.
    $python = "$HOME/AppData/Roaming/uv/python/cpython-3.12-windows-x86_64-none/python.exe"
    if (!(Test-Path -LiteralPath $python)) { $python = 'python.exe' }
    $plan = & $python "$root/.forge/roles/storage.py" plan --root $root --run (Split-Path $work -Leaf)
    if ($LASTEXITCODE -ne 0 -or ($plan | ConvertFrom-Json).path -ne $work) {
        throw 'Scratch does not match the registered ForgeScratch directory'
    }
    if ($Output.StartsWith($work + '\',[StringComparison]::OrdinalIgnoreCase)) {
        throw 'Keep release output outside Scratch'
    }
} else {
    $work = Join-Path $root "artifacts/Forge204/F/build-$([guid]::NewGuid().ToString('N'))"
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
function Get-Inventory($Path) {
    foreach ($file in Get-ChildItem -LiteralPath $Path -File -Recurse -Force | Sort-Object FullName) {
        $name = [IO.Path]::GetRelativePath($Path,$file.FullName).Replace('\','/')
        $origin = switch -Regex ($name -replace '^(Setup|Patch)/Files/','') {
            '^Notices/([^/]+)/' { "Unity package $($Matches[1]), local package license and notices"; break }
            '^(Server/)?runtime/' { "Microsoft .NET $runtime / hostfxr $fxr, runtime/LICENSE.txt + ThirdPartyNotices.txt"; break }
            '^(Server/)?Sdvig\.' { 'Sdvig.csproj, Server and shared campaign sources'; break }
            '^SdvigYard_Data/(sharedassets|resources|level|globalgame)' { "Unity $unity, project assets, ASSETS.md, packed provenance pending"; break }
            '^(SdvigYard|Unity|MonoBleedingEdge|D3D12)' { "Unity Player $unity, redistribution review pending"; break }
            default { 'Sdvig project and notices' }
        }
        [ordered]@{path=$name;sha256=(Get-FileHash -LiteralPath $file.FullName).Hash;origin=$origin}
    }
}
foreach ($name in 'SdvigYard.exe','UnityPlayer.dll','SdvigYard_Data/globalgamemanagers','SdvigYard_Data/level0','SdvigYard_Data/Managed/Assembly-CSharp.dll') {
    if (!(Test-Path -LiteralPath "$Player/$name" -PathType Leaf)) { throw "Missing $name" }
}
$lock = (Get-Content "$root/UnityYard/Packages/packages-lock.json" -Raw | ConvertFrom-Json).dependencies
$used = Get-Content -LiteralPath "$Player/unity-build.log" | ForEach-Object {
    if ($_ -match '^\s*[\d.]+ \w+\s+[\d.]+% Packages/([^/]+)/') { $Matches[1] }
} | Sort-Object -Unique
$requiredPackages = 'com.unity.burst','com.unity.render-pipelines.core','com.unity.render-pipelines.universal'
foreach ($required in $requiredPackages) {
    if ($required -notin $used) { throw "Missing Unity build inventory for $required" }
}
foreach ($name in $used) {
    $version = $lock.$name.version
    $dirs = @(Get-ChildItem "$root/UnityYard/Library/PackageCache" -Directory -Filter "$name@*" | Where-Object {
        $metadata = Get-Content "$($_.FullName)/package.json" -Raw | ConvertFrom-Json
        $metadata.name -eq $name -and $metadata.version -eq $version
    })
    if ($dirs.Count -ne 1) { throw "Expected one local package $name@$version" }
    $texts = Get-ChildItem -LiteralPath $dirs[0].FullName -File | Where-Object Name -Match '^(LICENSE|Third Party Notices)\.(md|txt)$'
    if (!($texts.Name -match '^LICENSE\.') -or ($name -in $requiredPackages -and !($texts.Name -match '^Third Party Notices\.'))) {
        throw "Incomplete notices for $name@$version"
    }
    $dest = New-Item -ItemType Directory -Path "$work/Notices/$name@$version" -Force
    Copy-Item -LiteralPath $texts.FullName -Destination $dest.FullName
}
foreach ($kind in 'Setup','Patch') {
    $version = if ($kind -eq 'Setup') { '2.0.4-rc.1' } else { '2.0.4' }
    $folder = "$Output/$kind"
    $files = "$folder/Files"
    $server = "$files/Server"
    $build = "$work/$kind"
    New-Item -ItemType Directory -Path $server | Out-Null
    dotnet publish "$root/Sdvig.csproj" --no-restore --disable-build-servers -c Release --no-self-contained -p:UseAppHost=true -p:AppHostDotNetSearch=AppRelative -p:AppHostRelativeDotNet=runtime "-p:Version=$version" "-p:CustomAfterMicrosoftCommonTargets=$PSScriptRoot/Forge204.targets" "-p:IntermediateOutputPath=$build/obj/" "-p:OutputPath=$build/bin/" -o "$build/pub"
    if ($LASTEXITCODE) { throw 'Server publish failed' }
    foreach ($name in 'Sdvig.exe','Sdvig.dll','Sdvig.deps.json','Sdvig.runtimeconfig.json') { Copy-Item -LiteralPath "$build/pub/$name" -Destination $server }
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$server/Sdvig.dll"))
    if ($assembly.GetManifestResourceNames() | Where-Object { $_ -notin 'Sdvig.Yard17.layout','Sdvig.Yard17.layout17005' }) { throw 'Unexpected embedded server asset' }
    foreach ($path in "shared/Microsoft.NETCore.App/$runtime","shared/Microsoft.AspNetCore.App/$runtime","host/fxr/$fxr") {
        $dest = "$server/runtime/$path"
        New-Item -ItemType Directory -Path (Split-Path $dest) -Force | Out-Null
        Copy-Item -LiteralPath "$dotnet/$path" -Destination $dest -Recurse
    }
    Copy-Item -LiteralPath "$dotnet/LICENSE.txt","$dotnet/ThirdPartyNotices.txt" -Destination "$server/runtime"
    '@echo off','"%~dp0Sdvig.exe" --campaign --world "%~dp0CampaignData\world.json" %*' | Set-Content "$server/Start.cmd" -Encoding ascii
    foreach ($path in 'settlement-layout.json','SdvigYard.exe','UnityPlayer.dll','UnityCrashHandler64.exe','SdvigYard_Data','D3D12','MonoBleedingEdge') {
        Copy-Item -LiteralPath "$Player/$path" -Destination $files -Recurse
    }
    foreach ($file in Get-ChildItem "$files/D3D12","$files/MonoBleedingEdge" -Recurse -File -Force) {
        $path = [IO.Path]::GetRelativePath($files,$file.FullName).Replace('\','/')
        if ($path -notmatch '^(D3D12/D3D12Core\.dll|MonoBleedingEdge/(EmbedRuntime/(mono-2\.0-bdwgc|MonoPosixHelper)\.dll|etc/mono/(browscap\.ini|config|mconfig/config\.xml|(2\.0|4\.0|4\.5)/(DefaultWsdlHelpGenerator\.aspx|machine\.config|settings\.map|web\.config|Browsers/Compat\.browser))))$') { throw "Unverified runtime file $path" }
    }
    foreach ($file in Get-ChildItem "$files/SdvigYard_Data" -Recurse -File -Force) {
        $path = [IO.Path]::GetRelativePath("$files/SdvigYard_Data",$file.FullName).Replace('\','/')
        if ($path -notmatch '^(app.info|boot.config|globalgamemanagers(\.assets(\.resS)?)?|level0|resources\.(assets(\.resS)?|resource)|sharedassets0\.(assets(\.resS)?|resource)|RuntimeInitializeOnLoads.json|ScriptingAssemblies.json|Managed/(Unity|Mono|System|Microsoft|mscorlib|netstandard|Assembly-CSharp)[\w.-]*\.dll|Plugins/x86_64/lib_burst_generated.dll|Resources/(unity default resources|unity_builtin_extra))$') { throw "Unverified player asset $path" }
    }
    Copy-Item -LiteralPath "$root/UnityYard/ASSETS.md","$root/UnityYard/Assets/Sdvig/Art/RussoOne-LICENSE.txt" -Destination $files
    Copy-Item -LiteralPath "$work/Notices" -Destination $files -Recurse
    Copy-Item -LiteralPath "$PSScriptRoot/Install-Forge204.ps1" -Destination "$folder/Install.ps1"
    $notes = @"
Сдвиг $version • Windows x64 • внутренняя проверка
Передача заблокирована. Поставка предназначена для локальных испытаний владельца.

Запускайте SdvigYard.exe из папки игры. Для переносимых настроек используйте --portable.
В меню доступны перенос настроек и добровольный отчёт локальному приёмнику.
Server/Start.cmd запускает отдельный сервер с локальной средой .NET.
Вход по приглашению проверяет код. Для замены открытого сеанса требуется подтверждение.
Фоновое поручение патруля продолжается, пока напарник в хабе. Шаг мира равен 1/30 с.

Для установки запустите Setup/Install.ps1 -Destination <новая папка>.
Перед обновлением закройте игру и сервер. Запустите Patch/Install.ps1 -Destination <папка установки>.
Патч предназначен только для 2.0.4-rc.1 и обновляет сервер до 2.0.4. Unity Player общий у обеих версий.
Резервная папка рядом с установкой содержит заменённые файлы программы.

Полная приёмка 2.0.4 открыта. Проверка двух ПК отложена по DEC-067.
AC-2722 заблокирован до документирования прав на Unity Player, PolyMolly, реплики Irina Desktop
и условий передачи поставляемой среды .NET. Не передавайте архивы или установку третьим лицам.
"@
    $notes | Set-Content "$server/RELEASE.txt"
    if ($kind -eq 'Patch') {
        Copy-Item -LiteralPath "$Output/Setup/release.json" -Destination "$folder/source.json"
        Copy-Item -LiteralPath $server -Destination "$Output/Server" -Recurse
        Get-Inventory "$Output/Server" | ConvertTo-Json | Set-Content "$Output/server.json"
    }
    [ordered]@{version=$version;distribution='BLOCKED';files=@(Get-Inventory $files)} | ConvertTo-Json -Depth 5 | Set-Content "$folder/release.json"
    & "$folder/Install.ps1" -Destination "$work/verify" -VerifyOnly
}
Get-Inventory $Output | ConvertTo-Json | Set-Content "$Output/inventory.json"


