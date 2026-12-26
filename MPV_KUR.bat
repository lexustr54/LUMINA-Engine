@echo off
setlocal
title LUMINA - one-time MPV installation
echo LUMINA uses the open-source MPV player for GPU video rendering.
echo This one-time installation needs internet. Playback is local afterward.
echo Windows Installer may offer file associations; keep existing defaults if desired.
echo If you already have mpv.exe, place it and its companion files in the tools subfolder next to LUMINA.exe instead.
choice /C YN /N /M "Install MPV with Windows Package Manager? [Y/N] "
if errorlevel 2 exit /b 0
where winget >nul 2>&1
if errorlevel 1 goto missing
winget install --id shinchiro.mpv --exact --source winget --interactive
if errorlevel 1 goto failed
echo.
echo Installation finished. Restart LUMINA from the tray to locate MPV.
pause
exit /b 0
:missing
echo WinGet is unavailable. See https://mpv.io/installation/ for Windows builds.
pause
exit /b 1
:failed
echo Installation did not complete. Review the message above. You can use portable MPV instead.
pause
exit /b 1
