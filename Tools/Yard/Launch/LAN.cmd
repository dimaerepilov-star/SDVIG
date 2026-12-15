@echo off
setlocal DisableDelayedExpansion
start "Sdvig Yard 17 LAN" /d "%~dp0." "%~dp0Server\Sdvig.exe" --yard --port 8817 --world "%~dp0YardData\world.json" --lan
