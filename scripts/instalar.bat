@echo off
rem Instala o Syncro em todas as versoes do Revit encontradas nesta maquina.
rem Uso: scripts\instalar.bat            (compila e instala)
rem      scripts\instalar.bat 2025       (so uma versao)
setlocal
cd /d "%~dp0.."
call scripts\compilar.bat || exit /b 1
set VERSOES=2022 2023 2024 2025 2026
if not "%~1"=="" set VERSOES=%~1
for %%V in (%VERSOES%) do call :instalar %%V
echo.
echo Pronto. Abra (ou reabra) o Revit e procure a aba Syncro.
exit /b 0

:instalar
if not exist "C:\Program Files\Autodesk\Revit %1\Revit.exe" exit /b 0
set ALVO=net48
if %1 GEQ 2025 set ALVO=net8.0-windows
set ORIGEM=%LOCALAPPDATA%\CadariSyncro\build\bin\Syncro\Release\%ALVO%
set DESTINO=%APPDATA%\Autodesk\Revit\Addins\%1
if not exist "%DESTINO%\Syncro" mkdir "%DESTINO%\Syncro"
copy /y "%ORIGEM%\Syncro.addin" "%DESTINO%\" >nul
robocopy "%ORIGEM%" "%DESTINO%\Syncro" /mir /xf Syncro.addin *.xml /njh /njs /ndl /nfl /np >nul
if errorlevel 8 (echo Falha ao copiar para o Revit %1. O Revit esta aberto? & exit /b 1)
echo Revit %1: instalado em %DESTINO%
exit /b 0
