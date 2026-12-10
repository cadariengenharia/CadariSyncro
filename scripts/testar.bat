@echo off
rem Roda os testes automaticos do nucleo (sem Revit).
cd /d "%~dp0.."
dotnet test tests\Syncro.Nucleo.Tests\Syncro.Nucleo.Tests.csproj -c Release
