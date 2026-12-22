#requires -Version 7.0
param([string]$UnityExe, [string]$Output)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$project = Join-Path $root 'UnityYard'
$version = (Select-String '^m_EditorVersion: (.+)$' (Join-Path $project 'ProjectSettings/ProjectVersion.txt')).Matches[0].Groups[1].Value
if (!$UnityExe) {
    $UnityExe = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
$UnityExe = (Get-Item -LiteralPath $UnityExe).FullName
if (!$Output) { $Output = Join-Path $root 'artifacts/CampaignSlice' }
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if ($Output -eq $root -or !$Output.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Каталог сборки должен находиться в рабочей копии.'
}
if (Test-Path -LiteralPath $output) { throw "Выход уже существует: $output" }
foreach ($inputPath in 'Assets/Sdvig/Scenes/Yard17.unity','Assets/Sdvig/Art/Campaign.bytes','Library/PackageCache') {
    if (!(Test-Path -LiteralPath (Join-Path $project $inputPath))) { throw "Отсутствует локальный ресурс $inputPath" }
}
if (!(Test-Path -LiteralPath (Join-Path $root 'obj/project.assets.json'))) {
    throw 'Для сборки без восстановления требуется локальный obj/project.assets.json.'
}
New-Item $output -ItemType Directory | Out-Null
$server = Join-Path $output 'Server'
& dotnet publish (Join-Path $root 'Sdvig.csproj') --no-restore -c Release --no-self-contained -p:UseAppHost=true -o $server
if ($LASTEXITCODE -ne 0) { throw 'Сборка локального сервера завершилась ошибкой.' }
$previousOutput = $env:SDVIG_YARD_OUT
try {
    $env:SDVIG_YARD_OUT = $output
    & $UnityExe -batchmode -quit -buildTarget Win64 -projectPath $project -executeMethod Sdvig.Yard.Editor.YardScene.Windows -logFile (Join-Path $output 'unity-build.log') | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Ошибка Unity. См. $output/unity-build.log" }
}
finally { $env:SDVIG_YARD_OUT = $previousOutput }
foreach ($entry in 'SdvigYard.exe','UnityPlayer.dll','SdvigYard_Data/globalgamemanagers','Server/Sdvig.exe','Server/Sdvig.dll','Server/Sdvig.deps.json','Server/Sdvig.runtimeconfig.json') {
    if (!(Test-Path -LiteralPath (Join-Path $output $entry) -PathType Leaf)) { throw "Отсутствует $entry" }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'CampaignSlice-Smoke.md') -Destination $output
Write-Output "Готово: $output"
