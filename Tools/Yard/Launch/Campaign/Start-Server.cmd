@echo off
setlocal DisableDelayedExpansion
title Sdvig - Start-Server 17002
"%~dp0Server\Sdvig.exe" --campaign --home-layout 17002 --world "%~dp0CampaignData\world.json"
if errorlevel 1 pause
