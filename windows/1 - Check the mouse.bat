@echo off
title MX Bridge
echo   Preparing the check. A report window opens in a few seconds...
call "%~dp0program\build.cmd"
if errorlevel 1 exit /b 1
start "" "%~dp0MouseSwitcher2.exe" --check
