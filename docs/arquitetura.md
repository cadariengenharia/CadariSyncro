# Arquitetura

## Camadas

```
Revit
  └── Syncro.dll (add-in, net48 ou net8.0-windows)
        App.cs ............ IExternalApplication: lê configuração, descobre ferramentas, monta a aba
        Infra/ ............ ComandoSyncro (log + login), SessaoSyncro, CatalogoFerramentas, MontadorAba, Icones, Contexto
        Comandos/ ......... uma ferramenta por arquivo (herda de ComandoSyncro)
        Revit/ ............ tudo que chama a Revit API (coletores, exportação, parâmetros, vistas, folhas)
        Interface/
          Tema/ ........... Paleta (3 temas), Estilos.xaml, JanelaSyncro, Mensagem
          Carregamento/ ... MarcaCarregando (S animado), TelaCarregamento (thread própria)
          Login/ .......... JanelaLogin
          Html/ ........... JanelaHtml (página HTML no WebView2 + ponte JavaScript/C#)
          Hierarquia/ ..... Preencher hierarquia
          TabelaPesquisa/ . Tabela de pesquisa
          Parametros/ ..... Gerenciar parâmetros, Editar valores, Planilha de dados
          Folhas/ ......... Criar folhas, Gerenciar vistas, Tabela do Excel
          (raiz) .......... Exportar folhas, ModeloNotificavel, diálogos de arquivo
  └── Syncro.Nucleo.dll (netstandard2.0, sem Revit)
        Ferramentas/ ...... ManifestoFerramenta
        Telemetria/ ....... RegistroExecucao, LogUso
        Configuracao/ ..... ConfiguracaoSyncro (config.json)
        Usuarios/ ......... ServicoAutenticacao, RepositorioUsuarios, BaseEmailsCadari, ArquivoSessao
        Planilhas/ ........ PlanilhaXlsx (ler e escrever .xlsx sem biblioteca externa)
        Exportacao/ ....... opções e resultado da exportação
        Hierarquia/ ....... CatalogoHierarquia (planilha), FormulasHierarquia (valores, fórmulas, grupos)
        TabelaPesquisa/ ... TabelaPesquisaCsv (CSV da lookup table), FormulasTabela (size_lookup, CA_Alimentação)
        Json/ ............. JsonSimples (mensagens das janelas HTML)
        PadraoNome, OrdemNatural, TransformacaoTexto, Numeracao
  └── Web/ (embutido na Syncro.dll, servido em https://syncro.cadari/)
        base/ ............. syncro.css (temas e componentes), syncro.js (ponte, utilidades)
        ferramentas/ ...... uma página (.html + .js) por ferramenta
```

Regras:
- `Syncro.Nucleo` não referencia Revit nem WPF; é o que os testes cobrem.
- `Revit/` é a única pasta que lê ou altera o modelo. As janelas chamam as classes de `Revit/`, sempre dentro de `Transaction` com nome começando por `Syncro:`.
- Toda janela herda de `JanelaSyncro` e só usa `DynamicResource` com as chaves de `Paleta` (ver abaixo). Janela nova com conteúdo em HTML herda de `JanelaHtml` (decisão 0005).

## Fluxo de uma execução

1. A pessoa clica no botão. O Revit cria a classe do comando e chama `Execute`.
2. `ComandoSyncro.Execute` inicia o cronômetro e monta o registro (usuário do Windows, máquina, versões, ferramenta, documento).
3. Se não há ninguém conectado, `SessaoSyncro.Garantir` usa a sessão salva ou abre a tela de login. Sem login, a execução termina como `Cancelado` ("Sem login").
4. Chama `Executar` da ferramenta.
5. Conforme o retorno (ou exceção), preenche `Resultado`, `Mensagem`, `Detalhe` e `UsuarioSyncro`.
6. Grava a linha no log local e, se configurado, no central. Falha de gravação nunca derruba a ferramenta.

## Janelas sem travar o Revit (decisão 0004)

- `ExecutorRevit` é o único `ExternalEvent` do Syncro, criado no `OnStartup`, com uma fila de ações.
- `JanelaSyncro.NoRevit(() => ...)` executa uma ação que usa a API: na hora, se a janela é modal ou se já está no contexto da API; na fila, se a janela está aberta sem travar. As ações rodam na thread principal do Revit (a mesma das janelas), então podem mexer na tela e abrir mensagens.
- `ComandoSyncro.AbrirSemTravar(janela, doc, dono, aoFechar)` abre a janela, garante uma janela por ferramenta e grava o log quando ela fecha.
- No `DocumentClosing`, as janelas do documento que está fechando são fechadas.
- Antes de rodar uma ação da fila, a janela confere o documento (`JanelaSyncro.ProblemaDocumento`): o projeto da janela precisa estar aberto e ser o ativo no Revit; senão a ação não roda e a pessoa vê o motivo. Ferramentas que trabalham em vários projetos abertos desligam a exigência de documento ativo (`ExigeDocumentoAtivo = false`, ex.: Exportar folhas).
- `TransacaoSyncro` substitui `Transaction` e descarta avisos em lote.

## Transações e lotes

- **Uma transação por item, um Desfazer só:** `GrupoTransacaoSyncro` abre um `TransactionGroup`; cada item roda em `Item(nome, ação, out erro)` com a sua `TransacaoSyncro`. Erro num item desfaz só aquele item; `Assimilar()` junta tudo num único Desfazer (sem nada confirmado, desfaz o grupo). Usado em Gerenciar parâmetros (criar, remover, renomear, duplicar, tornar compartilhado/da família, adicionar) e no Editar valores em família.
- **Lote em famílias do projeto:** `TransactionGroup` no projeto → para cada família editável `EditFamily` → alterações com `GrupoTransacaoSyncro` → `LoadFamily` com `IFamilyLoadOptions` que sobrescreve valores → `Close(false)`. Famílias no local e não editáveis são puladas.
- **Avisos fora das nossas transações:** `SupressaoAvisosAplicacao` assina `Application.FailuresProcessing` só durante o lote (por exemplo, a transação que o próprio Revit abre no `LoadFamily`).
- **Diálogos durante lotes:** `RespostaDialogos` assina `UIApplication.DialogBoxShowing` só durante o lote e responde aos `DialogId` conhecidos; os desconhecidos continuam aparecendo para a pessoa e vão para o log.
- **Parâmetro compartilhado sem mexer no arquivo da empresa:** quando é preciso criar uma definição só para uma troca (`ReplaceParameter`), o Syncro aponta o Revit para um `.txt` temporário e restaura o arquivo original no `finally` da mesma operação.

## Como a aba é montada

`CatalogoFerramentas.Descobrir()` procura, na própria DLL, toda classe concreta que herda de `ComandoSyncro` (menos os slots de rotina), lê e valida o manifesto e confere se não há `Id` repetido. `MontadorAba` separa por `Aba` do manifesto (padrão `Syncro`), agrupa por `Painel` (ordem em `MontadorAba.OrdemPaineis`) e cria um botão por ferramenta.

### Abas por disciplina e rotinas Dynamo (decisão 0007)

- **Quem vê cada aba**: `AbasSyncro` (Núcleo) tem a regra disciplina → abas (`BIM` → Sy-BIM; `HID` → Sy-HID e Sy-PCI; `PCI` → Sy-PCI...). As disciplinas vêm da lista da equipe (`MembroEquipe.Disciplinas`) e ficam guardadas em `DisciplinasSalvas` no config.json, para montar as abas ao abrir o Revit sem ler a rede. `MostrarSyBim` liga a Sy-BIM para quem não é da equipe BIM.
- **Abas com o Revit aberto**: depois do login (`ComandoSyncro.Execute` → `MontadorAba.AtualizarAbas`) entram as abas que faltam, pela `UIApplication`. A API não apaga aba nem botão: tirar só vale ao reabrir o Revit (botão removido fica oculto).
- **Rotinas**: `RegistroRotinas` lê o catálogo da equipe (`<publicação>\rotinas\rotinas.json`, ou `PastaRotinas`) e as próprias (`rotinas-proprias.json`), filtradas por `VersoesRevit`. Aba sem botão não é criada.
- **Slots**: o Revit cria a classe do botão sem dizer qual botão foi clicado. `SlotsRotina.cs` (gerado por `scripts\gerar-slots.ps1`) tem 300 classes `RotinaSlotNNN : ComandoRotina`; cada rotina recebe um slot ao montar a aba. O nome interno do botão é `SyR_<Id>` e é a ele que o atalho de teclado do Revit fica preso, então o slot pode mudar entre sessões.
- **Execução** (`Revit/ExecutorDynamo`): lê o `.dyn` (`ArquivoDyn`: versão do Dynamo, pacotes, se usa Data-Shapes), recusa rotina de um Dynamo de versão principal mais nova, instala pacotes que faltam (`Infra/PacotesDynamo`, repositório dynamopackages.com, versão escolhida por `VersoesDynamo.Escolher`) e chama `Dynamo.Applications.DynamoRevit.ExecuteCommand` por reflexão, com os dados de diário `dynPath`, `dynShowUI=False`, `dynAutomation` (falso com Data-Shapes), `dynPathExecute=True`, `dynModelShutDown=False`. Sem tela "Abrindo..." (`MostraCarregamento = false`), para não cobrir as janelas da rotina.
- **Ctrl+clique** num botão da Personalização: `ComandoRotina` lê `Keyboard.Modifiers` e abre `EditarRotinaJanela` em vez de rodar.

## Temas e janelas

- Três temas pela identidade visual da Cadari (decisão 0005): Branco (`Claro`), Preto (`Escuro`, destaques dourados) e Azul. Os valores estão em `Paleta.cs` (WPF) e em `Web/base/syncro.css` (HTML): mudou num, mude no outro.
- `Paleta.Criar(tema)` devolve um dicionário com as cores (chaves `Canvas`, `Surface`, `Ink`, `Muted`, `Fill`, `Line`, `LineStrong`, `Primary`, `OnPrimary`, `AccentText`, `AccentSoft`, `Focus`, `DangerText`, `Gold`, `Marca`, `Trilho`) e as imagens (`ImagemSimbolo`, `ImagemAssinatura`).
- `Estilos.xaml` define a janela (barra de título própria), botões (`BotaoPrimario`, `BotaoLink`), campos, caixa de seleção, lista suspensa, tabela, abas, controle segmentado (`Segmento`), textos (`TextoTitulo`, `TextoSecao`, `TextoRotulo`, `TextoMeta`) e `Cartao`.
- `GerenciadorTema.Aplicar` troca o dicionário de cores em todas as janelas abertas e salva o tema no config.json.
- Caixa de texto com `Tag` mostra o texto como dica quando vazia.

## Janelas em HTML (decisão 0005)

- `JanelaHtml` (herda de `JanelaSyncro`) mostra uma página de `Web/` no WebView2. Barra de título, tema, uma janela por ferramenta e fechamento com o projeto vêm da `JanelaSyncro`.
- Página → C#: `Syncro.chamar("metodo", dados)` devolve uma Promise. C#: `Registrar(nome, funcao)` (sem API do Revit) ou `RegistrarNoRevit(nome, funcao)` (vai para a fila do `ExecutorRevit`). O retorno é convertido em JSON (`JsonSimples`); exceção vira rejeição da Promise com a mensagem.
- C# → página: `Enviar(evento, dados)`; na página, `Syncro.ao(evento, funcao)`. A troca de tema chega assim.
- Arquivos servidos da DLL (recursos `Syncro.Web.*`) por `WebResourceRequested`; links externos abrem no navegador padrão. Com `SYNCRO_WEB`, lidos do disco.
- Ambiente do WebView2 único, com dados em `%LocalAppData%\Cadari\Syncro\WebView2`. Revit 2022/2023: o loader vai junto com o Syncro (`runtimes\win-x64\native`); 2024 em diante: usa o do Revit.

## Carregamento

`TelaCarregamento.Mostrar(texto, donoRevit)` abre a tela numa thread STA própria (continua animada com o Revit ocupado) e devolve um objeto com `Texto`, `Detalhe` e `Dispose()`. Usar sempre com `using`. A tela mostra só o S girando, sem barra nem texto (`Texto` e `Detalhe` são aceitos, mas não aparecem). Ferramenta que abre diálogo do Revit (TaskDialog) ou seletor de arquivo desliga a tela automática (`MostraCarregamento = false`), senão ela fica por cima.

## Formato do log

Uma linha JSON por execução, arquivo `AAAA-MM_<usuario>.jsonl`:

```json
{"DataHora":"2026-11-11T13:00:00.0000000Z","DuracaoMs":5321,"Usuario":"fulano.tal","Maquina":"CAD-01","VersaoRevit":"2025","VersaoSyncro":"0.2.0","FerramentaId":"exportar-folhas","FerramentaVersao":"0.2.0","Documento":"OBRA_PCI.rvt","Resultado":"Sucesso","Mensagem":"12 arquivo(s) gerado(s), 0 falha(s), 2 projetos","UsuarioSyncro":"fulano.tal@cadariengenharia.com.br"}
```

Campos descritos na decisão [0002](../design/decisoes/0002-contrato-de-ferramenta.md).

## Duas versões do .NET

| Alvo | Compilado contra | Instalado em | Diferenças tratadas no código |
|---|---|---|---|
| `net48` | Revit 2022 | 2022, 2023, 2024 | `ElementId.IntegerValue` |
| `net8.0-windows` | Revit 2025 | 2025, 2026 | `ElementId.Value` (constante `REVIT2025_OR_GREATER`) |

Diferenças de API ficam isoladas em `Revit/` (ex.: `IdsRevit`). Grupos e tipos de parâmetro usam `ForgeTypeId` (`GroupTypeId`, `SpecTypeId`), que existem do 2022 ao 2026.
