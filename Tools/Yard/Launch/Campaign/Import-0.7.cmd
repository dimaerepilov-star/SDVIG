@echo off
setlocal DisableDelayedExpansion
title Sdvig - Import 0.7
if "%~1"=="" goto help
if not "%~2"=="" goto help
if not exist "%~f1" goto help
set "layout=17002"
set "file=world.json"
if /I "%~nx1"=="world-17005.json" (
    set "layout=17005"
    set "file=world-17005.json"
)
"%~dp0Server\Sdvig.exe" --campaign --home-layout %layout% --import-world "%~f1" --world "%~dp0CampaignData\%file%"
set "result=%errorlevel%"
pause
exit /b %result%
:help
echo Drop one world.json or world-17005.json file from 0.7 onto Import-0.7.cmd.
echo See README.txt for details.
pause
exit /b 2
