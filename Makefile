testar:
	dotnet test tests/Syncro.Nucleo.Tests/Syncro.Nucleo.Tests.csproj -c Release

compilar:
	dotnet build Syncro.sln -c Release

instalar:
	cmd /c scripts\instalar.bat

desinstalar:
	cmd /c scripts\desinstalar.bat

limpar:
	cmd /c scripts\limpar.bat

.PHONY: testar compilar instalar desinstalar limpar
