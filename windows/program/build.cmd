@echo off
rem Turns src\*.cs into MouseSwitcher2.exe with the compiler that is part of Windows.
rem Nothing is downloaded or installed. It builds the first time, and again after an update of these files.
set "WANT="
set "HAVE="
if exist "%~dp0version.txt" set /p WANT=<"%~dp0version.txt"
if exist "%~dp0built.txt" set /p HAVE=<"%~dp0built.txt"
if not exist "%~dp0..\MouseSwitcher2.exe" goto source
if "%WANT%"=="%HAVE%" exit /b 0
:source
if exist "%~dp0src\Program.cs" goto find
echo.
echo   Please extract the zip first: right-click it and choose "Extract All".
goto fail
:find
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if exist "%CSC%" goto build
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if exist "%CSC%" goto build
echo.
echo   Windows' own compiler (.NET Framework 4) was not found on this PC.
goto fail
:build
if not exist "%~dp0new" mkdir "%~dp0new"
"%CSC%" /nologo /target:winexe /optimize+ /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32icon:"%~dp0app.ico" /resource:"%~dp0mouse.png",mouse.png /resource:"%~dp0mouse-dark.png",mouse-dark.png /out:"%~dp0new\MouseSwitcher2.exe" "%~dp0src\*.cs"
if errorlevel 1 goto fail
move /y "%~dp0new\MouseSwitcher2.exe" "%~dp0..\MouseSwitcher2.exe" >nul 2>nul
if errorlevel 1 goto open
copy /y "%~dp0version.txt" "%~dp0built.txt" >nul
exit /b 0
:open
echo.
echo   The widget is still open. Right-click it, choose "Close the widget",
echo   then double-click this file again.
echo.
pause
exit /b 1
:fail
echo   Keep a picture of this window. It says what went wrong.
echo.
pause
exit /b 1
