@echo off
cd /d "%~dp0"
if not exist "portable\LUMINA.exe" (
  echo Portable app missing. Extract the complete ZIP or run BUILD_EXE.bat.
  pause
  exit /b 1
)
start "" "portable\LUMINA.exe"
