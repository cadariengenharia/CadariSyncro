@echo off
rem Remove o Syncro de todas as versoes do Revit (log e configuracao do usuario ficam).
for %%V in (2022 2023 2024 2025 2026) do (
  if exist "%APPDATA%\Autodesk\Revit\Addins\%%V\Syncro.addin" (
    del /q "%APPDATA%\Autodesk\Revit\Addins\%%V\Syncro.addin"
    rmdir /s /q "%APPDATA%\Autodesk\Revit\Addins\%%V\Syncro"
    echo Revit %%V: removido
  )
)
