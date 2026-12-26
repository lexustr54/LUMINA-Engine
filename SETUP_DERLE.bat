@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0"
title LUMINA Engine 0.3.2 - Inno Setup build
if not exist "%~dp0portable\LUMINA.exe" goto missingpayload
if not exist "%~dp0portable\hostfxr.dll" goto missingpayload
if not exist "%~dp0assets\lumina.ico" goto missingpayload
set "ISCC="
for %%P in ("%ProgramFiles%\Inno Setup 7\ISCC.exe" "%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe" "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" "%ProgramFiles%\Inno Setup 6\ISCC.exe" "%LOCALAPPDATA%\Programs\Inno Setup 7\ISCC.exe" "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe") do if exist "%%~fP" if not defined ISCC set "ISCC=%%~fP"
if not defined ISCC for /f "delims=" %%P in ('where ISCC.exe 2^>nul') do if not defined ISCC set "ISCC=%%P"
if not defined ISCC (
 echo Inno Setup 6 or 7 was not found.
 echo Install Inno Setup from https://jrsoftware.org/inno-setup/downloads
 echo Then run this file again.
 pause
 exit /b 1
)
echo Using compiler: "%ISCC%"
"%ISCC%" "%~dp0Lumina.iss"
if errorlevel 1 goto failed
if not exist "%~dp0installer\LUMINA-Engine-Setup-v0.3.2.exe" goto failed
echo.
echo Setup compiled successfully:
echo "%~dp0installer\LUMINA-Engine-Setup-v0.3.2.exe"
explorer "%~dp0installer"
pause
exit /b 0
:missingpayload
echo Complete LUMINA v0.3.2 portable payload is required. Extract the full builder archive.
pause
exit /b 1
:failed
echo Setup compilation failed. Review the output above.
pause
exit /b 1
