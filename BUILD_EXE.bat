@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>&1
if errorlevel 1 (
  echo .NET 10 SDK required only to rebuild source. The portable EXE needs no SDK.
  pause
  exit /b 1
)
dotnet run --project Lumina.Tests\Lumina.Tests.csproj -c Release
if errorlevel 1 goto fail
dotnet publish Lumina.App\Lumina.App.csproj -c Release -r win-x64 --self-contained true -o portable
if errorlevel 1 goto fail
if not exist portable\licenses mkdir portable\licenses
copy /Y "licenses\runtime\*.txt" "portable\licenses\" >nul
if errorlevel 1 goto fail
echo Build ready: portable\LUMINA.exe
pause
exit /b 0
:fail
echo Build failed. See details above.
pause
exit /b 1
