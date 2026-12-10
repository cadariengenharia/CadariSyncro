@echo off
rem Apaga as pastas geradas pela compilacao (ficam no disco local, ver Directory.Build.props).
cd /d "%~dp0.."
if exist "%LOCALAPPDATA%\CadariSyncro\build" rmdir /s /q "%LOCALAPPDATA%\CadariSyncro\build"
if exist dist rmdir /s /q dist
echo Limpo.
