@echo off
rem Wrapper for relay-setup.ps1 - usable from cmd, PowerShell or an agent shell.
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0relay-setup.ps1" %*
exit /b %ERRORLEVEL%
