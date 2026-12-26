@echo off
cd /d "%~dp0"
echo Exit LUMINA before emergency restore.
if exist "portable\LUMINA.exe" (
  start "" /wait "portable\LUMINA.exe" --restore
) else (
  echo Extract the portable application first.
)
pause
