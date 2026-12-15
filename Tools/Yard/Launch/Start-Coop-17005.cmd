@echo off
setlocal DisableDelayedExpansion
start "Sdvig Yard 17005 server" /d "%~dp0." "%~dp0Server\Sdvig.exe" --yard --yard-layout 17005 --port 8818 --world "%~dp0YardData\world-17005.json" --start-yard-client
