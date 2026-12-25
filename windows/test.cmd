@echo off
rem Every Windows test set on a real Windows with its own compiler. Usage: windows\test.cmd <folder for results>
setlocal
set "OUT=%~f1"
cd /d "%~dp0"
if not exist "%OUT%" mkdir "%OUT%"
set "MXB_PROFILES=%~dp0..\tests\profiles"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%CSC%" /nologo /main:T /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /resource:program\mouse.png,mouse.png /resource:program\mouse-dark.png,mouse-dark.png /out:"%OUT%\tests.exe" program\src\*.cs tests\*.cs
if errorlevel 1 exit /b 1
set BAD=0
for %%s in (core window more looks center) do (
  mkdir "%OUT%\%%s" 2>nul
  pushd "%OUT%\%%s"
  "%OUT%\tests.exe" . %%s > log.txt 2>&1
  if errorlevel 1 set BAD=1
  echo == %%s
  findstr /b /c:"FAIL" log.txt
  findstr /c:"passed" log.txt || powershell -NoProfile -Command "Get-Content log.txt -Tail 25"
  popd
)
exit /b %BAD%
