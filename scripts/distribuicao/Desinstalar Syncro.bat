@echo off
rem Remove o Syncro desta maquina (carregador e copias locais das versoes). Revit fechado.
setlocal
for %%V in (2022 2023 2024 2025 2026) do (
  if exist "%APPDATA%\Autodesk\Revit\Addins\%%V\Syncro.addin" del /q "%APPDATA%\Autodesk\Revit\Addins\%%V\Syncro.addin"
  if exist "%APPDATA%\Autodesk\Revit\Addins\%%V\Syncro" rmdir /s /q "%APPDATA%\Autodesk\Revit\Addins\%%V\Syncro"
)
if exist "%LOCALAPPDATA%\Cadari\Syncro\versoes" rmdir /s /q "%LOCALAPPDATA%\Cadari\Syncro\versoes"
echo Syncro removido. Configuracao e log da pessoa ficam em %APPDATA%\Cadari\Syncro.
pause
