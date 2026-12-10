@echo off
rem Gera a lista cifrada da equipe (dados\equipe.dat) a partir das fontes do TI.
rem Rodar sempre que o nomes_equipe.csv ou o complemento mudarem.
rem Uso: scripts\publicar-equipe.bat "\\servidor\pasta\Syncro"   (ou defina SYNCRO_PUBLICACAO)
setlocal
cd /d "%~dp0.."
set PUB=%~1
if "%PUB%"=="" set PUB=%SYNCRO_PUBLICACAO%
if "%PUB%"=="" (echo Informe a pasta de publicacao. & exit /b 1)
set FONTE=Z:\Desenvolvimento\Dados\Chamados\entrada
dotnet run --project src\Syncro.Publicador -c Release -- equipe --publicacao "%PUB%" --ativos "%FONTE%\nomes_equipe.csv" --complemento "%FONTE%\nomes_completos_syncro.csv"
