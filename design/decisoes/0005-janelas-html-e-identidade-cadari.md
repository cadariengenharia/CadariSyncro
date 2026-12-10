# 0005. Janelas em HTML e temas pela identidade visual da Cadari

**Data:** 2026-12-09
**Situação:** aceita

## Contexto

Montar uma janela nova em WPF (XAML, estilos, conversores, DataGrid) é lento e pouca gente da equipe domina. As ferramentas da Cadari feitas fora do Revit (Hierarquia DECO, Vizzo) já usam HTML e CSS, que é mais fácil de montar, de revisar e de testar fora do Revit.

Os temas do Syncro seguiam o acabamento do Cadari Vizzo (caminho B da seção 17.0 do guia de identidade visual), com o tema escuro em preto puro e destaques azuis. Foi pedido seguir a identidade da Cadari (caminho A): listra para tópicos, rodapé com linhas diagonais, tema escuro com os destaques em dourado.

A primeira ferramenta a pedir isso foi a migração da rotina Dynamo PREENCHER HIERARQUIA BIM, que abria quatro janelas seguidas (Data-Shapes) para escolher Ordem, Classificação, Especificação e Detalhe.

## Decisão

1. **Janela em HTML** (`Interface/Html/JanelaHtml.cs`): herda de `JanelaSyncro` (mesma barra de título, tema, uma janela por ferramenta, sem travar o Revit) e mostra uma página de `src/Syncro/Web/` no **WebView2**, o motor do Microsoft Edge.
   - As páginas vão embutidas na DLL e são servidas em `https://syncro.cadari/`. Nada é baixado nem gravado fora da pasta local do Syncro (`%LocalAppData%\Cadari\Syncro\WebView2`, dados do navegador).
   - A página chama o C# por `Syncro.chamar("metodo", dados)` (Promise). No C#, `Registrar` para métodos sem API do Revit e `RegistrarNoRevit` para os que usam a API (vão para a fila do `ExecutorRevit`, decisão 0004). A troca é em JSON (`Syncro.Nucleo.Json.JsonSimples`, sem biblioteca externa).
   - Base comum: `Web/base/syncro.css` (temas e componentes) e `Web/base/syncro.js` (ponte, avisos, listas com rolagem e busca sem acento).
   - Versões do WebView2: no net48 (Revit 2022 a 2024) o Syncro leva a mesma versão que o Revit 2024 traz (1.0.1343.22), para não conflitar com a dele; no 2022 e no 2023 vai a cópia do Syncro com o `WebView2Loader.dll`. No net8 (Revit 2025 e 2026) usa a do próprio Revit, sem copiar.
   - Desenvolvimento: com a variável `SYNCRO_WEB` apontando para `src\Syncro\Web`, as páginas são lidas do disco (F5 recarrega, F12 abre as ferramentas do navegador).
2. **Temas pela identidade Cadari** (caminho A da seção 17.0), com os mesmos valores no WPF (`Paleta.cs`) e no HTML (`syncro.css`):
   - **Branco** (`Claro`): fundo cinza claro `#F1F2F2`, cartões brancos, texto e botão principal azul `#10475C`, foco dourado.
   - **Preto** (`Escuro`): azul quase preto da seção 2.5 (`#060D11`), botão principal, seleção, foco e detalhes em dourado `#BCA985`.
   - **Azul** (`Azul`): fundo azul Cadari, cartões `#17546C`, dourado nos destaques.
   - Os nomes salvos no config.json continuam `Claro`, `Escuro` e `Azul`, para não perder a escolha de quem já usa.
3. **Ferramentas novas com janela** usam `JanelaHtml`. As janelas WPF existentes continuam e recebem a nova paleta; migrar cada uma para HTML é trabalho separado, ferramenta por ferramenta.

## Consequências

- Janela nova = um `.html` (e `.js`) em `Web/ferramentas/` e uma classe que herda de `JanelaHtml` registrando os métodos. A regra continua no `Syncro.Nucleo` e o acesso ao modelo em `Revit/`.
- A página pode ser aberta num navegador comum com uma ponte simulada para revisar o visual sem o Revit.
- Depende do **Microsoft Edge WebView2 Runtime** no computador (já vem no Windows 10 atualizado e no 11). Sem ele, a janela explica o que instalar.
- A fonte Inter vem do Google Fonts; sem internet, cai na Segoe UI.
- **Revisão (2026-12-09):** a pedido, as janelas HTML ficaram mais limpas, como as WPF: os títulos de seção (`h2.topico`) são só texto, sem o check e a faixa da listra para tópicos, e saiu o rodapé com linhas diagonais (`footer.rodape`). Continuam a paleta, o dourado no tema Preto e os componentes.
- Duas bases visuais convivem até as janelas WPF serem migradas; a paleta é a mesma nas duas.
