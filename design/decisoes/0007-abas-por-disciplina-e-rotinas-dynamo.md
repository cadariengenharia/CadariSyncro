# 0007 · Abas por disciplina, Personalização e rotinas Dynamo

Data: 2026-12-10 · Situação: **aceita** para a estrutura (abas, Personalização, executor, pacotes). Catálogos de rotinas das abas **em estruturação**.

## Contexto

A Cadari tem muitas rotinas Dynamo (`Z:\Biblioteca\Revit\03-DYNAMO E MACROS`: ~54 em CB/ADI e CB/PCI, 40 em HIS, 20 em MEC, 39 em MULTIDISCIPLINAR, 10 em DESENVOLVIMENTO BIM). Nem todas valem virar ferramenta em C# (como Preencher hierarquia e Tabela de pesquisa viraram), mas todas deveriam abrir com um clique e aceitar atalho de teclado, como no pyRevit.

Hoje o PCI já usa uma extensão do pyRevit (`CB\PLUGIN PCI\Plugin.extension\Cadari PCI.tab`, autor Heverton Cardoso), montada com pastas na mão. Ela serve de modelo para a Sy-PCI.

## Como o pyRevit resolve (pesquisa)

| Assunto | pyRevit |
|---|---|
| Estrutura | Pastas `.extension > .tab > .panel > .stack/.pushbutton`, com `bundle.yaml` (título, tooltip, autor) e `icon.png` |
| Rodar `.dyn` | Abre o DynamoRevit do próprio Revit e passa o caminho do `.dyn` pelos dados de diário (*journal data*). Rotina com janela (Data-Shapes) precisa rodar sem automação |
| Atalho | Cada botão é um `PushButton` nativo, então aparece em **Atalhos de teclado** do Revit. O atalho fica preso ao nome interno do botão |
| Pacotes | Não confere: se faltar pacote, o erro aparece dentro do Dynamo |

Copiar: botão nativo (atalho de graça) e `.dyn` rodado pelo DynamoRevit. Não copiar: montar pastas na mão.

## Decisões (respostas de 10/12)

### Abas

| Aba | Quem vê | Conteúdo |
|---|---|---|
| **Syncro** | todos | Continua como está (Documentação, Dados, conta, tema) + botão **Personalização de Rotinas** |
| **Sy-BIM** | equipe BIM + `mec2` + `hid1`; qualquer pessoa pode ligar | **Preencher hierarquia** e **Adicionar Lookup Table** (novo nome de "Tabela de pesquisa"), saídos do painel Modelagem da aba Syncro. Demais rotinas em estruturação |
| **Sy-HID** | HID | Em estruturação |
| **Sy-PCI** | HID e PCI | Em estruturação (proposta inicial abaixo, da extensão atual) |
| **Sy-MEC / Sy-ADI** | MEC / ADI | Depois; fora do escopo inicial |
| **Personalização** | cada pessoa, só a sua | As rotinas que a pessoa adicionou e que não são padrão |

Quem vê qual aba:

- A lista da equipe (`nomes_equipe.csv` → `equipe.dat`, decisão 0006) ganha a coluna `Disciplina`, uma ou mais separadas por `;` (ex.: `MEC;BIM`). O TI preenche.
- Disciplina → abas: `BIM` → Sy-BIM; `HID` → Sy-HID + Sy-PCI; `PCI` → Sy-PCI; `MEC` → Sy-MEC; `ADI` → Sy-ADI. A regra fica numa tabela no código, fácil de mudar.
- `mec2` e `hid1` recebem `BIM` além da própria disciplina na lista.
- **Mostrar aba Sy-BIM**: opção na tela Personalização de Rotinas, gravada no `config.json` da pessoa (`MostrarSyBim`). Vale a partir do próximo Revit aberto (ou na hora, se a aba puder ser criada com o Revit aberto).
- Sem disciplina na lista: só Syncro e Personalização (e Sy-BIM, se ligada).
- Catálogos ainda não montados: a aba não aparece enquanto não tiver nenhum botão.

### Personalização de Rotinas (tela)

Botão na aba Syncro. Janela HTML (decisão 0005):

1. **Adicionar**: escolhe o `.dyn`; nome e ícone vêm preenchidos (nome do arquivo, ícone padrão). Opção "tem janela?" detectada sozinha (nós Data-Shapes no `.dyn`).
2. O botão aparece **na hora** na aba **Personalização** (`UIApplication.CreateRibbonPanel`/`AddItem` funcionam com o Revit aberto).
3. **Atalho**: "Definir atalho" abre a tela nativa do Revit (`PostableCommand.KeyboardShortcuts`). O Syncro não escreve no `KeyboardShortcuts.xml` (o Revit grava por cima ao fechar).
4. Lista fica no computador: `%AppData%\Cadari\Syncro\rotinas-proprias.json` (o `.dyn` fica onde a pessoa quiser).

**Ctrl+clique** (só nos botões da aba Personalização; nos das abas da equipe o clique é sempre normal) abre uma janelinha com: trocar ícone, renomear, remover da aba. O comando lê as teclas pressionadas no clique (`Keyboard.Modifiers`), igual ao Shift+clique do pyRevit. Remover esconde o botão na hora (`Visible = false`); some de vez ao reabrir o Revit (a API não apaga botão).

### Pacotes antes de abrir o Dynamo

Todo `.dyn` (formato JSON, Dynamo 2.x/3.x) lista o que precisa em `NodeLibraryDependencies`, com nome e versão. Exemplo da Sy-PCI, *Verificar Nível*: Genius Loci 2024.5.29, Clockwork 3.3.0, Rhythm 2024.10.1, Crumple 2024.4.3, archi-lab.net 2024.217.1024, spring nodes 210.1.1.

Antes de rodar, o Syncro:

1. Lê as dependências do `.dyn`.
2. Descobre a versão do Dynamo do Revit aberto (2022 → 2.10, 2025 → 3.3...) e olha `%AppData%\Dynamo\Dynamo Revit\<versão>\packages\<pacote>\pkg.json`.
3. Faltou pacote: baixa do repositório oficial do Dynamo (`dynamopackages.com`: `GET /package/dynamo/<nome>` lista versões, com a versão do Dynamo de cada uma) a versão compatível, descompacta na pasta `packages` e mostra o andamento na `TelaCarregamento`.
4. Sem internet ou pacote não encontrado: mensagem com o nome do pacote, sem abrir o Dynamo.
5. Dependências `External` (imagem da marca, planilha da Direcional) **não** são conferidas: o `.dyn` guarda só o nome do arquivo, não o caminho.

Opcional depois: espelho dos pacotes na publicação (`pacotes\`), para não depender da internet. Endereços conferidos em 10/12: `GET /package/dynamo/<nome>` (id, versões, `engine_version`, dependências) e `GET /download/<id>/<versão>` (redireciona para o .zip). O Syncro também olha as pastas extras de pacotes do `DynamoSettings.xml`.

### Como cada botão sabe qual rotina rodar

O Revit cria a classe do botão e chama `Execute` sem dizer qual botão foi clicado, nem por atalho. Então cada botão precisa de uma classe própria. Três caminhos:

| Caminho | Como | Prós | Contras |
|---|---|---|---|
| **A. Slots** (escolhido em 10/12) | `Syncro.dll` leva classes vazias `RotinaSlot001…` geradas por script na compilação (um arquivo, ninguém mexe). Cada rotina recebe um slot ao abrir o Revit | Simples, sem arquivo gerado na máquina, funciona no isolamento do 2026 | Número máximo fixo (ex.: 300 entre equipe e Personalização; sobra muito) |
| B. DLL gerada (como o pyRevit) | Ao abrir o Revit, gera uma DLL com uma classe por rotina em `%LocalAppData%` | Sem limite | .NET 8 não grava assembly dinâmico (precisa de biblioteca extra, ex. Mono.Cecil); uma DLL nova a cada rotina adicionada (o Revit trava a anterior); risco no isolamento do 2026 |
| C. Uma classe só + evento de clique | Descobre o botão pelo evento de clique da faixa de opções | Sem classes extras | **Não funciona com atalho de teclado**, que é o pedido |

Em todos, o **nome interno** do botão é `SyR_<Id>` e nunca muda: o atalho do Revit fica preso a aba + painel + nome interno, não à classe.

### Catálogo da equipe

As rotinas da equipe ficam na publicação (decisão 0006), não na Biblioteca:

```
<publicação>\rotinas\
  rotinas.json
  PCI\*.dyn  MEC\*.dyn  ADI\*.dyn  BIM\*.dyn
  icones\*.png
```

Cada item: `Id` (nunca muda), `Nome`, `Disciplina`, `Painel`, `Pilha` (opcional, até 3 botões empilhados, como o `.stack`), `Arquivo`, `Descricao`, `Autor`, `Versao`, `VersoesRevit`, `Icone`. Pacotes e "tem janela?" saem do próprio `.dyn`.

**Sy-PCI: proposta inicial, ainda em estruturação** (da extensão atual; não entra no catálogo até a equipe fechar):

| Painel | Botão | Rotina | Dynamo | Pacotes |
|---|---|---|---|---|
| Geral | Links+ | VINCULAR VÁRIAS LINKS DE UMA VEZ | 2.10 | — |
| Ferramentas | Alterar Nível | ALTERAR NÍVEL DE REFERÊNCIA | 3.3 | Genius Loci, Chynamo, Data-Shapes, archi-lab |
| Ferramentas | Pursh Vistas | DELETAR VISTAS QUE NÃO ESTÃO EM FOLHA | 3.3 | — (imagem da marca) |
| Ferramentas | Padronizar Estado | Padronizar Estado | 3.3 | — (imagem da marca) |
| Ferramentas | Verificar Nível | VERIFICAR NÍVEL DE REFERÊNCIA_ESPECIFICO PCI | 3.3 | Genius Loci, Clockwork, Rhythm, Crumple, archi-lab, spring nodes |
| Setor de Hidráulica | Exibir PCI / Ocultar PCI (pilha) | EXIBE / OCULTA CATEGORIAS PCI | 2.10 | — |
| Setor de Hidráulica | Info Tubos | Preencher Descrição dos tubos | 3.3 | archi-lab |
| Setor de Hidráulica | Nº CSx | Nº CSx | 3.3 | — (imagem da marca) |
| Setor de Hidráulica | Nº Hidrantes | Nº Hidrantes | 2.10 | — |
| Padronização Direcional | Preenchimento DIRR-PCI | Preenchimento DIRR-PCI | 3.3 | — (planilha da Direcional) |

Rotinas salvas no Dynamo 3.3 só abrem no Revit 2025 em diante; no 2022–2024 o botão não aparece (`VersoesRevit`). Pode ser ignorado por enquanto (resposta de 10/12).

### Executor de Dynamo

- Localiza o DynamoRevit do Revit aberto e chama por reflexão (sem referência de compilação por versão).
- `DynamoRevitCommandData` com `JournalData` (`dynPath`, `dynShowUI`, `dynAutomation`, `dynPathExecute`, `dynForceManualRun`, `dynModelShutDown`). Nomes conferidos no `DynamoRevitDS.dll` do Revit 2022 ao 2026.
- Rotina com janela: sem automação (senão a janela do Data-Shapes não volta na 2ª vez).
- Mesmo log da decisão 0002 (`FerramentaId` = `Id` da rotina; da Personalização com prefixo `propria:`).
- Lentidão na 1ª execução (Dynamo iniciando) é aceita; mostra `TelaCarregamento`.

## Implementação (10/12)

Feita no Syncro: abas, Personalização de Rotinas, Ctrl+clique, slots, executor e instalação de pacotes. Detalhes em `docs/arquitetura.md` (Abas por disciplina e rotinas Dynamo) e `docs/distribuicao.md` (catálogo). **Ainda não testada dentro do Revit.**

## Pendências

- **Catálogos**: HIS, MULTIDISCIPLINAR e o restante de PCI/BIM ainda serão definidos pela equipe. Nenhuma rotina entra no catálogo até lá.
