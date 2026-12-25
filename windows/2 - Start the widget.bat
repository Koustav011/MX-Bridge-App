@echo off
title MX Bridge
echo   Preparing the widget. It opens in a few seconds...
call "%~dp0program\build.cmd"
if errorlevel 1 exit /b 1
start "" "%~dp0MouseSwitcher2.exe"
