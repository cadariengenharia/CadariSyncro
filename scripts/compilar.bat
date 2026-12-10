@echo off
rem Compila o Syncro para Revit 2022-2024 (net48) e 2025-2026 (net8.0-windows).
cd /d "%~dp0.."
dotnet build Syncro.sln -c Release
if errorlevel 1 exit /b 1
echo.
echo Compilado em %LOCALAPPDATA%\CadariSyncro\build\bin\Syncro\Release\
