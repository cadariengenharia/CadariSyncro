@echo off
rem Instala o Syncro nesta maquina (o TI roda uma vez por maquina, com o Revit fechado).
rem Instala so o carregador: as versoes do Syncro vem da pasta de publicacao a cada abertura do Revit.
rem Nao precisa de administrador: grava em %AppData% da pessoa.
setlocal
cd /d "%~dp0"
set VERSOES=2022 2023 2024 2025 2026
for %%V in (%VERSOES%) do call :instalar %%V
echo.
echo Pronto. Abra o Revit: o Syncro baixa a versao publicada e monta a aba.
pause
exit /b 0

:instalar
if not exist "C:\Program Files\Autodesk\Revit %1\Revit.exe" exit /b 0
set ALVO=net48
if %1 GEQ 2025 set ALVO=net8.0-windows
set DESTINO=%APPDATA%\Autodesk\Revit\Addins\%1
if not exist "%DESTINO%\Syncro" mkdir "%DESTINO%\Syncro"
copy /y "%ALVO%\Syncro.addin" "%DESTINO%\" >nul
robocopy "%ALVO%" "%DESTINO%\Syncro" /mir /xf Syncro.addin /njh /njs /ndl /nfl /np >nul
if errorlevel 8 (echo Falha ao copiar para o Revit %1. O Revit esta aberto? & exit /b 1)
copy /y "carregador.json" "%DESTINO%\Syncro\" >nul
echo Revit %1: instalado
exit /b 0
