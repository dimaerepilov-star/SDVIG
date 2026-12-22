$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../Tests/Sdvig.Tests.csproj'
dotnet build $project --no-restore -v:q
if ($LASTEXITCODE) { throw 'Не удалось собрать тесты 2.0.1' }
foreach ($scenario in '--equal-walk', '--weapon-cycle', '--field-kit', '--raid-reset', '--groups', '--settlement-events') {
    dotnet run --no-build --project $project -- $scenario
    if ($LASTEXITCODE) { throw "Сбой проверки $scenario" }
    Write-Output "PASS $scenario"
}
& (Join-Path $PSScriptRoot 'Test-SettlementDrive.ps1')
Write-Output 'Проверены сервер и расчёт маршрута. Физика Unity и графика требуют отдельного запуска.'
