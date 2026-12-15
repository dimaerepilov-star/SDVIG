@echo off
setlocal DisableDelayedExpansion
title Sdvig - LAN 17002
"%~dp0Server\Sdvig.exe" --campaign --home-layout 17002 --world "%~dp0CampaignData\world.json" --lan
if errorlevel 1 pause
