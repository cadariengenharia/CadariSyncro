<p align="center">
  <img src="assets/marca/assinatura_cor@2x.png" alt="Marca do Syncro" width="260">
</p>

# Syncro

Plugin geral da Cadari Engenharia para o Revit: reúne as automações da empresa numa aba só e registra cada uso.

**Status:** em desenvolvimento · **Versão:** 0.13.0 · **Revit:** 2022 a 2026 · [Histórico de versões](CHANGELOG.md)

## Índice

- [Sobre o projeto](#sobre-o-projeto)
- [Funcionalidades](#funcionalidades)
- [Como usar](#como-usar)
- [Conceitos rápidos](#conceitos-rápidos)
- [Tecnologias](#tecnologias)
- [Instalação para desenvolvimento](#instalação-para-desenvolvimento)
- [Comandos](#comandos)
- [Criar uma ferramenta nova](#criar-uma-ferramenta-nova)
- [Estrutura do repositório](#estrutura-do-repositório)
- [Onde fica cada coisa](#onde-fica-cada-coisa)
- [Como contribuir](#como-contribuir)
- [Documentação](#documentação)
- [Pessoas desenvolvedoras](#pessoas-desenvolvedoras)
- [Licença](#licença)

## Sobre o projeto

Ao longo dos anos a Cadari juntou rotinas Dynamo, scripts Python, add-ins e programas externos espalhados em pastas e máquinas diferentes. O Syncro junta tudo numa aba do Revit, com o mesmo jeito de instalar, de atualizar e de registrar o uso: quem usou cada ferramenta, quando, em qual modelo e se deu certo.

O objetivo principal é que adicionar uma automação nova seja fácil e não quebre nada que já existe. O plano completo está em [design/plano.md](design/plano.md).

| Entra | Sai |
|---|---|
| Modelo do Revit aberto | Arquivos exportados, alterações no modelo (conforme a ferramenta) |
| Uso das ferramentas | Log de uso (`.jsonl`) por usuário e por mês |

## Funcionalidades

Aba **Syncro** (todos):

| Painel | Botão | O que faz |
|---|---|---|
| Documentação | **Exportar folhas** | Exporta folhas para PDF e DWG, de um ou de vários projetos abertos, com o nome do arquivo montado a partir dos parâmetros da folha e perfis salvos |
| Documentação | **Criar folhas** | Cria folhas em lote, edita as existentes (inclusive pelo Excel), converte marcadores em folhas, atribui revisões e duplica folhas com as vistas |
| Documentação | **Gerenciar vistas** | Vistas e modelos de vista em lote (renomear, aplicar, duplicar, excluir), transferência entre modelos e faixa de vista de várias plantas |
| Documentação | **Informações de projeto** | Busca o projeto (CA- + Número do projeto) na RELAÇÃO DE PROJETOS e preenche Informações do projeto, responsável técnico, carimbos CA_Formato, logo do cliente e Aprovado/Verificado por das folhas, sem janela (substitui a rotina Dynamo PREENCHER INFORMAÇÕES DE PROJETO) |
| Documentação | **Tabela do Excel** | Desenha uma aba de planilha como tabela numa vista de desenho vinculada à planilha; atualiza só os dados, recria ou atualiza sozinho ao abrir o projeto |
| Dados | **Gerenciar parâmetros** | Cria parâmetros em massa (digitando, colando do Excel ou pela planilha) em projetos, famílias abertas e vários .rfa; lista, renomeia, duplica, remove e exporta os existentes; edita o arquivo de compartilhados |
| Dados | **Editar valores** | Altera o valor de um parâmetro em vários elementos (definir, substituir, prefixo, sufixo, combinar, numerar, limpar), com filtro pelo valor atual e seleção no Revit |
| Dados | **Planilha de dados** | Leva parâmetros dos elementos para o Excel (com cores, listas suspensas e opção por tipo) e traz de volta o que foi editado |
| Syncro | **Conta** | Entrar, ver quem está conectado, trocar o tema, sair |
| Syncro | **Log de uso** | Abre a pasta com o registro de uso desta máquina |
| Syncro (gaveta: seta embaixo do painel) | **Sobre** | Mostra a versão, as ferramentas carregadas, onde ficam log e configuração e o link do repositório no GitHub |
| Personalização | **Personalização de Rotinas** | Põe rotinas Dynamo suas na aba Personalização (nome, ícone, atalho de teclado) e liga a aba Sy-BIM |

Ordem dos painéis: Syncro (Conta e Log de uso), Documentação, Dados, Personalização.

Abas por disciplina (decisão [0007](design/decisoes/0007-abas-por-disciplina-e-rotinas-dynamo.md)). Cada pessoa vê só as da sua disciplina, pela lista da equipe; a Sy-BIM também pode ser ligada na Personalização de Rotinas. Aba sem nenhum botão não aparece.

| Aba | Quem vê | Botões |
|---|---|---|
| **Sy-BIM** | equipe BIM e quem ligar | **Preencher hierarquia** (grava na família a hierarquia BIM a partir da planilha CA_Ordem-Hieraquica-BIM; substitui a rotina Dynamo) e **Adicionar Lookup Table** (carrega um CSV de tabela de pesquisa na família, cria os tipos, grava a chave e as fórmulas `size_lookup`; substitui a rotina Dynamo ADD LOOKUP TABLE). Rotinas Dynamo da equipe em estruturação |
| **Sy-HID** | HID | Rotinas Dynamo da equipe (em estruturação) |
| **Sy-PCI** | HID e PCI | Rotinas Dynamo da equipe (em estruturação) |
| **Personalização** | cada pessoa, só a sua | Rotinas Dynamo que a pessoa adicionou. Ctrl+clique num botão: trocar ícone, renomear ou remover |

As rotinas Dynamo rodam no Dynamo do próprio Revit; antes de abrir o Dynamo, o Syncro instala os pacotes que faltarem.

Detalhe de cada ferramenta em [docs/ferramentas/](docs/ferramentas/). As ferramentas de parâmetros, vistas e folhas têm como referência de funcionalidade os produtos ParaManager, OneParameter, SheetLink, TableGen, ViewManager e SheetGen, da DiRoots; a implementação é própria.

## Como usar

1. Peça a instalação ao responsável pelo Syncro (por enquanto é manual, ver [Instalação](#instalação-para-desenvolvimento)).
2. Abra o Revit. Na primeira vez, o Revit avisa que o Syncro não tem assinatura digital: clique em **Sempre carregar**. Se clicar em **Não carregar**, a aba não aparece até reabrir o Revit.
3. Aparece a aba **Syncro**. Na primeira ferramenta usada, entre com sua conta ou clique em **Criar conta** (detalhes em [docs/ferramentas/login-e-temas.md](docs/ferramentas/login-e-temas.md)).
4. Passe o mouse em cima de cada botão para ver o que ele faz e a versão. As janelas das ferramentas não travam o Revit: dá para navegar no modelo com elas abertas.
5. Para trocar o tema (Branco, Preto ou Azul), use as bolinhas no canto da barra de título de qualquer janela do Syncro.

Se uma ferramenta der erro, a janela mostra a mensagem. Clique em **Log de uso** e mande o arquivo do mês junto com o print do erro.

## Conceitos rápidos

| Termo | O que significa aqui |
|---|---|
| Add-in | Programa que roda dentro do Revit e cria botões na faixa de opções. |
| Ferramenta | Uma automação do Syncro (um botão). |
| Manifesto | A ficha da ferramenta: nome, versão, autor, painel, versões do Revit. |
| Log de uso | Arquivo com uma linha por execução de ferramenta (quem, quando, resultado). |
| `.jsonl` | Arquivo de texto com um registro em formato JSON por linha. Abre no Bloco de Notas. |
| `net48` / `net8.0-windows` | As duas versões do .NET. O Revit 2022 a 2024 usa a primeira; o 2025 e o 2026, a segunda. O Syncro é compilado para as duas. |
| Repositório, commit, branch, PR | Ver o padrão de repositórios da Cadari. |

## Tecnologias

| Tecnologia | Para que é usada |
|---|---|
| C# e Revit API | Add-in, aba e ferramentas |
| WPF | Janelas e barra de título |
| HTML, CSS e JavaScript no WebView2 (motor do Edge) | Conteúdo das janelas novas (decisão 0005) |
| .NET Framework 4.8 e .NET 8 | Revit 2022-2024 e 2025-2026 |
| xUnit | Testes automáticos do núcleo |

## Instalação para desenvolvimento

**Pré-requisitos**

| Item | Como conferir |
|---|---|
| Windows 10 ou 11 | |
| .NET SDK 8 ou mais novo | no terminal: `dotnet --list-sdks` |
| Revit 2022 e Revit 2025 instalados (são as referências da compilação) | existem `C:\Program Files\Autodesk\Revit 2022\RevitAPI.dll` e `...\Revit 2025\RevitAPI.dll` |
| Git ou GitHub Desktop | no terminal: `git --version` |
| Acesso à internet na primeira compilação | baixa os pacotes do NuGet |

**Passo a passo**

1. Baixe o repositório e entre na pasta:

   ```bat
   git clone https://github.com/cadariengenharia/CadariSyncro.git
   cd CadariSyncro
   ```

2. Rode os testes. No final deve aparecer `Aprovado!`:

   ```bat
   scripts\testar.bat
   ```

3. Feche o Revit e instale nesta máquina. O comando compila e copia para todas as versões do Revit instaladas:

   ```bat
   scripts\instalar.bat
   ```

   Deve aparecer uma linha `Revit 20XX: instalado em ...` para cada versão. Para uma versão só: `scripts\instalar.bat 2025`.

4. Abra o Revit e confira a aba **Syncro**.

## Comandos

Todos rodam no terminal, a partir da pasta do repositório.

| Windows | Com make | O que faz |
|---|---|---|
| `scripts\compilar.bat` | `make compilar` | Compila para os dois alvos em `%LOCALAPPDATA%\CadariSyncro\build\bin\Syncro\Release\` |
| `scripts\testar.bat` | `make testar` | Roda os testes automáticos do núcleo |
| `scripts\instalar.bat [versão]` | `make instalar` | Compila e instala em `%AppData%\Autodesk\Revit\Addins\<versão>` |
| `scripts\desinstalar.bat` | `make desinstalar` | Remove o Syncro de todas as versões (log e configuração ficam) |
| `scripts\limpar.bat` | `make limpar` | Apaga a pasta de compilação local e `dist\` |

## Criar uma ferramenta nova

Resumo (passo a passo completo em [docs/criar-ferramenta.md](docs/criar-ferramenta.md)):

1. Crie `src/Syncro/Comandos/<Verbo><Objeto>Comando.cs` herdando de `ComandoSyncro`.
2. Preencha o `Manifesto` (Id, nome, versão, autor, descrição, painel, versões do Revit).
3. Implemente `Executar`. Log, tempo e tratamento de erro já vêm prontos.
4. Compile e instale. O botão aparece sozinho no painel indicado.

## Estrutura do repositório

```
CadariSyncro/
├── src/
│   ├── Syncro/                     # add-in do Revit
│   │   ├── Syncro.csproj           # versão do Syncro (<Version>) e os dois alvos
│   │   ├── Syncro.addin            # manifesto do Revit
│   │   ├── App.cs                  # entrada: monta a aba
│   │   ├── Infra/                  # ComandoSyncro (log e login), sessão, catálogo, abas, ícones, contexto, pacotes do Dynamo
│   │   │   └── Rotinas/            # botões das rotinas Dynamo: ComandoRotina, slots gerados, registro, rotinas próprias
│   │   ├── Comandos/               # uma ferramenta por arquivo
│   │   ├── Revit/                  # tudo que lê ou altera o modelo (Revit API)
│   │   ├── Interface/              # janelas e seus modelos
│   │   │   ├── Html/               # JanelaHtml: janela com página HTML (WebView2) e a ponte com o C#
│   │   │   ├── Hierarquia/         # Preencher hierarquia
│   │   │   ├── TabelaPesquisa/     # Adicionar Lookup Table
│   │   │   ├── Rotinas/            # Personalização de Rotinas e edição pelo Ctrl+clique
│   │   │   ├── Tema/               # paleta dos 3 temas, estilos, JanelaSyncro (barra de título), mensagens
│   │   │   ├── Carregamento/       # S animado e tela de carregamento
│   │   │   ├── Login/              # entrar e criar conta
│   │   │   ├── Parametros/         # Gerenciar parâmetros, Editar valores, Planilha de dados
│   │   │   └── Folhas/             # Criar folhas, Gerenciar vistas, Tabela do Excel
│   │   ├── Web/                    # páginas HTML embutidas na DLL: base/ (temas, ponte) e ferramentas/
│   │   └── Recursos/               # Icones/ (nome_16.png, nome_32.png) e Marca/ (assinatura do Syncro)
│   └── Syncro.Nucleo/              # regras sem Revit: manifesto, log, configuração, usuários, planilhas, hierarquia BIM, tabelas de pesquisa, rotinas Dynamo (abas, catálogo, .dyn), JSON, textos
├── tests/
│   └── Syncro.Nucleo.Tests/        # testes do núcleo (xUnit)
├── design/                         # plano, inventário e decisões (design/decisoes/)
├── data/                           # dados versionados (vazio por enquanto)
├── assets/marca/                   # identidade visual do Syncro (SVG e PNG)
├── scripts/                        # compilar, testar, instalar, desinstalar, limpar, publicar, gerar-slots
├── docs/                           # arquitetura, desenvolvimento, configuração, ferramentas
├── .github/                        # modelo de descrição de Pull Request
├── Syncro.sln                      # solução do Visual Studio
├── Directory.Build.props           # manda bin/ e obj/ para o disco local
├── config.example.json             # exemplo do config.json (sem valores reais)
├── .gitignore  .gitattributes  Makefile
├── CHANGELOG.md
└── README.md
```

## Onde fica cada coisa

| O quê | Onde | Vai para o GitHub? |
|---|---|---|
| Código, ícones, testes e documentação | este repositório | Sim |
| Add-in instalado | `%AppData%\Autodesk\Revit\Addins\<versão>\Syncro\` | Não |
| Log de uso local | `%AppData%\Cadari\Syncro\logs\` | **Não, nunca** |
| Configuração do usuário | `%AppData%\Cadari\Syncro\config.json` | **Não, nunca** |
| Contas e sessão salva | `%AppData%\Cadari\Syncro\usuarios.json` e `sessao.json` (ou `ArquivoUsuarios` na rede) | **Não, nunca** |
| Base de e-mails da Cadari | arquivo definido com o TI, em `ArquivoEmailsCadari` | **Não, nunca** |
| Log central (Fase 2) | pasta definida com o TI, em `PastaLogCentral` | **Não, nunca** |
| Dados do navegador das janelas HTML | `%LocalAppData%\Cadari\Syncro\WebView2\` | Não |
| Planilha da hierarquia BIM | `Z:\Biblioteca\Revit\03-Biblioteca\04-MEC\00-PLANILHAS\CA_Ordem-Hieraquica-BIM.xlsx` (caminho em `PlanilhaHierarquiaBim`) | **Não, nunca** |
| Versões publicadas, instalador e lista da equipe cifrada | pasta de publicação no servidor ([docs/distribuicao.md](docs/distribuicao.md)) | **Não, nunca** |
| Fontes da lista da equipe (só TI) | `Z:\Desenvolvimento\Dados\Chamados\entrada\nomes_equipe.csv` e `nomes_completos_syncro.csv` | **Não, nunca** |
| Cópias locais das versões | `%LocalAppData%\Cadari\Syncro\versoes\` | Não |
| Identidade visual original e vídeo | `Z:\Desenvolvimento\Projetos\Cadari Syncro\Syncro · Identidade visual` | Só as cópias em `assets/marca` |

## Como contribuir

Toda alteração segue o Processo de desenvolvimento do TI Cadari:

1. Pegue o ticket no Jira e mova para **Desenvolvimento**.
2. Crie a branch a partir da `develop`: `feature/CHAVE-12-descricao-curta` (ou `fix/`, `refactor/`).
3. Faça os commits no padrão: `[CHAVE-12] feat: criar ferramenta de renomear vistas`.
4. Abra o PR para a `develop` com o título `[CHAVE-12] Syncro x Criar ferramenta de renomear vistas`, preencha a descrição e peça revisão. Mova o card para **Code review**.
5. Depois da aprovação, faça o **squash and merge** e mova o card para **Teste**.

| Tipo | Quando usar | Exemplo |
|---|---|---|
| `feat` | Nova funcionalidade | `[CHAVE-12] feat: criar ferramenta de renomear vistas` |
| `fix` | Correção de erro | `[CHAVE-31] fix: corrigir nome do PDF combinado` |
| `docs` | Documentação | `[CHAVE-45] docs: atualizar README com instalação` |
| `refactor` | Melhoria sem mudar comportamento | `[CHAVE-40] refactor: extrair leitura de folhas` |
| `test` | Testes automáticos | `[CHAVE-41] test: adicionar testes do padrão de nome` |
| `style` | Formatação, sem mudar lógica | `[CHAVE-60] style: padronizar janela de exportação` |
| `chore` | Configuração e dependências | `[CHAVE-52] chore: atualizar SDK do .NET` |

`CHAVE` é a chave do projeto Syncro no Jira.

## Documentação

| Documento | Conteúdo |
|---|---|
| [docs/arquitetura.md](docs/arquitetura.md) | Camadas, fluxo de uma execução e formato do log |
| [docs/desenvolvimento.md](docs/desenvolvimento.md) | Compilar, testar, depurar no Revit e publicar versão |
| [docs/configuracao.md](docs/configuracao.md) | Campos do `config.json` |
| [docs/criar-ferramenta.md](docs/criar-ferramenta.md) | Passo a passo para adicionar uma ferramenta |
| [docs/ferramentas/](docs/ferramentas/) | Uma página por ferramenta, mais login e temas |
| [design/plano.md](design/plano.md) | Fases do projeto |
| [design/decisoes/](design/decisoes/) | Decisões de arquitetura (0005: janelas em HTML e temas) |
| [CHANGELOG.md](CHANGELOG.md) | O que mudou em cada versão |

## Pessoas desenvolvedoras

| Nome | Função |
|---|---|
| Henrique Viana | Desenvolvimento e manutenção |

## Licença

Uso interno da Cadari Engenharia. Todos os direitos reservados.
