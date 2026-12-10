@echo off
rem Publica a versao atual do Syncro no servidor (quem publica: desenvolvimento/TI).
rem Uso: scripts\publicar.bat "\\servidor\pasta\Syncro"   (ou defina SYNCRO_PUBLICACAO)
rem Antes: subir <Version> em src\Syncro\Syncro.csproj e atualizar o CHANGELOG.
setlocal
cd /d "%~dp0.."
set PUB=%~1
if "%PUB%"=="" set PUB=%SYNCRO_PUBLICACAO%
if "%PUB%"=="" (echo Informe a pasta de publicacao. & exit /b 1)
call scripts\compilar.bat || exit /b 1
dotnet run --project src\Syncro.Publicador -c Release -- versao --publicacao "%PUB%" --build "%LOCALAPPDATA%\CadariSyncro\build\bin" --scripts "scripts\distribuicao" %2
