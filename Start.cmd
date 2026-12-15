@echo off
setlocal
cd /d "%~dp0"
if not exist "Play\Sdvig.exe" (
  echo Missing game build. Run Build.ps1 first.
  pause
  exit /b 1
)
if exist "Play\coreclr.dll" (
  "Play\Sdvig.exe" --open %* --port 8806
) else (
  "Play\Sdvig.exe" --open %*
)
if errorlevel 1 pause
