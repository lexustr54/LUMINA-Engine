@echo off
cd /d "%~dp0"
dotnet run --project Lumina.Tests\Lumina.Tests.csproj -c Release
pause
