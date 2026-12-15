@echo off
setlocal DisableDelayedExpansion
title Sdvig - Start-Server 17005
"%~dp0Server\Sdvig.exe" --campaign --home-layout 17005 --world "%~dp0CampaignData\world-17005.json"
if errorlevel 1 pause
