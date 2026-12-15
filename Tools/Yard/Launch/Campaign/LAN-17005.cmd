@echo off
setlocal DisableDelayedExpansion
title Sdvig - LAN 17005
"%~dp0Server\Sdvig.exe" --campaign --home-layout 17005 --world "%~dp0CampaignData\world-17005.json" --lan
if errorlevel 1 pause
