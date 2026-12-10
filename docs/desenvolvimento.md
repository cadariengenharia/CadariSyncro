# Desenvolvimento

## Compilar e testar

```bat
scripts\compilar.bat
scripts\testar.bat
```

A compilação gera `%LOCALAPPDATA%\CadariSyncro\build\bin\Syncro\Release\net48\` e `...\net8.0-windows\`.

`bin\` e `obj\` ficam no disco local, não ao lado do código (ver `Directory.Build.props`). No drive de rede Z: o MSBuild não consegue reescrever arquivos de controle em `obj\` e a compilação falha; local também é mais rápido. O ideal é clonar o repositório no disco local (ex.: `C:\Repos\CadariSyncro`).

## Testar no Revit

1. Feche o Revit (a DLL fica travada enquanto ele está aberto).
2. `scripts\instalar.bat 2025` (ou a versão que for testar).
3. Abra o Revit, abra um modelo de teste e use a ferramenta.
4. Confira a linha nova no log (botão **Log de uso**).

Para depurar com pontos de parada: no Visual Studio, em **Depurar > Anexar ao processo**, escolha `Revit.exe` depois de instalar a versão Debug (`dotnet build -c Debug` e copiar `%LOCALAPPDATA%\CadariSyncro\build\bin\Syncro\Debug\...` no lugar da Release).

## Janelas em HTML

As páginas ficam em `src\Syncro\Web` e vão embutidas na DLL. Para mexer no visual sem compilar a cada mudança:

1. Crie a variável de ambiente do usuário `SYNCRO_WEB` com o caminho da pasta `src\Syncro\Web` do seu clone e reabra o Revit.
2. Abra a ferramenta, edite o `.html`, `.css` ou `.js` e aperte F5 na janela: ela recarrega do disco.
3. F12 abre as ferramentas do navegador (console, inspetor de elementos).

Sem a variável, valem as páginas embutidas, F5 e F12 ficam desligados.

A página também abre num navegador comum se você definir antes um `window.chrome.webview` simulado (com `postMessage` e `addEventListener`) que responda aos métodos da ferramenta. Útil para revisar os três temas: `?tema=Claro`, `?tema=Escuro` ou `?tema=Azul` no endereço.

Teste em pelo menos uma versão de cada alvo (2022/2023/2024 e 2025/2026) antes de publicar.

## Publicar uma versão

1. Atualize `<Version>` em `src/Syncro/Syncro.csproj`.
2. Atualize a versão no `Manifesto` das ferramentas que mudaram.
3. Escreva a entrada no topo do `CHANGELOG.md`.
4. Atualize a versão na linha de status do `README.md`.
5. Depois do merge na `main`, crie a tag `vX.Y.Z` e a Release no GitHub.

Até a Fase 6 (instalador), a distribuição é feita rodando `scripts\instalar.bat` nas máquinas do grupo piloto.
