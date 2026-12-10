# Histórico de versões

Formato: versão, data e o que mudou, da mais nova para a mais antiga. A versão vem de `<Version>` em `src/Syncro/Syncro.csproj`.

## Não lançado

### Corrigido
- Janelas em HTML ficavam pretas até a pessoa mudar o tamanho: o navegador interno agora aparece desde o início e é redesenhado quando a página carrega.
- Ao adicionar uma rotina na Personalização de Rotinas, a aba Personalização vem para a frente, mostrando o botão novo.

### Adicionado
- **Informações de projeto** (aba Syncro, painel Documentação): tradução da rotina Dynamo PREENCHER INFORMAÇÕES DE PROJETO, sem janela. Busca `CA-` + Número do projeto na RELAÇÃO DE PROJETOS e preenche, numa transação só, as Informações do projeto (nome, cliente, CA_Estado, endereço, CA_Nº da RRT/ART, CA_Cliente, CA_CNPJ, CA_Tensão pela UF), o responsável técnico pela CA_Disciplina, CA_CREA/CA_CAU nos carimbos CA_Formato, o logo do cliente (CA_Imagem) e Aprovado por/Verificado por de todas as folhas. Clicou, preencheu: não pergunta nada nem abre janela; o que foi preenchido (ou o motivo de não preencher) vai para o log de uso. Diferenças: valor vazio na planilha não apaga o do modelo; o logo é procurado primeiro pelo nome do tipo de carimbo; não depende do idioma do Revit nem do openpyxl.
- **Abas por disciplina e rotinas Dynamo** (decisão 0007): abas **Sy-BIM**, **Sy-HID** e **Sy-PCI**, cada uma só para quem é da disciplina (coluna `Disciplina` na lista da equipe; HID também vê a Sy-PCI). Rotinas Dynamo da equipe vêm do catálogo `rotinas\rotinas.json` da publicação (ainda vazio: em estruturação). Cada botão de rotina é um botão nativo do Revit, então aceita atalho de teclado.
- **Personalização de Rotinas** (aba Syncro): a pessoa escolhe um `.dyn`, dá nome e ícone, e o botão aparece na hora na aba **Personalização**, só para ela. Liga a aba Sy-BIM e abre a tela de atalhos do Revit. **Ctrl+clique** num botão da Personalização troca o ícone, renomeia ou remove.
- Executor de Dynamo: roda o `.dyn` no Dynamo do próprio Revit (2022 a 2026). Antes, confere a versão em que a rotina foi salva e **baixa os pacotes que faltam** (Data-Shapes, Genius Loci...) do repositório oficial do Dynamo, na versão certa para o Dynamo do Revit aberto.
- **Tabela de pesquisa** (painel Modelagem): escolhe o CSV, mostra a prévia (tabela, tipos novos e existentes, chave, fórmula de cada parâmetro) e adiciona à família numa transação só: importa a tabela, cria os tipos, grava a chave em cada tipo, as fórmulas `size_lookup` e, em equipamentos, a fórmula de `CA_Alimentação`. Substitui a rotina Dynamo ADD LOOKUP TABLE, corrigindo a fórmula circular na chave, a gravação dupla de `CA_Alimentação` e a sobra que gravava erro em `CA_Descrição`.

- **Editar valores no editor de família**: cada linha é um tipo da família; o valor é gravado em cada tipo pelo FamilyManager (uma transação por tipo, um único Desfazer) e o tipo ativo volta no fim.
- **Gerenciar parâmetros**: **Aplicar em famílias do projeto** (abre cada família no editor, cria os parâmetros, recarrega no projeto sobrescrevendo valores e fecha sem salvar; um único Desfazer); **Tornar compartilhado** e **Tornar da família** (troca mantendo valores e fórmulas; a definição vem do arquivo da empresa quando existe, senão de um arquivo temporário, sem mexer no arquivo configurado); coluna **Varia em grupo** para parâmetros de projeto de instância.
- `GrupoTransacaoSyncro` (uma transação por item, um Desfazer só), `SupressaoAvisosAplicacao` (avisos durante lotes) e `RespostaDialogos` (diálogos conhecidos durante lotes).

- **Gerenciar parâmetros** refeito no jeito do ParaManager: uma grade só com os parâmetros existentes e os novos; edição na grade (nome, origem, disciplina, tipo, agrupar sob, instância/tipo, valor, fórmula, categorias, varia em grupo) e gravação só em **Aplicar** (um Ctrl+Z); linha nova no topo como `CA_Parâmetro 00x`, com cores para novo, alterado e a apagar; filtros no estilo do Excel nos cabeçalhos; botão direito e Ações em lote para duplicar (cópia sempre da família), apagar e descartar, inclusive com várias linhas selecionadas; Importar/Exportar Excel (liga por GUID, Id/UniqueId ou nome), Importar parâmetros compartilhados (lista por grupo, busca, marcar vários) e Exportar parâmetros compartilhados. As abas Criar em massa, Parâmetros existentes e Do arquivo de compartilhados viraram essa grade; o Editor de compartilhados continua.

- **Preencher hierarquia**: preenche o **Número OmniClass** da família pelo DECO (tabela própria ligando cada CA_Código à Tabela 23 do Revit; uma coluna `OmniClass` na planilha vale mais); grava **CA_Autor da Família** com o nome completo; gabinete de insuflamento/exaustão com par por CA_Exaustor, como o ventilador axial.
- Conta do Syncro com **nome completo e sigla** (ex.: HVLO): a sigla vai para o log de uso (`SiglaSyncro`, `NomeSyncro`); **Conta > Editar nome completo**; campo `ArquivoEquipe` no config.json.

- **Distribuição** (decisão 0006): carregador (`Syncro.Carregador`) instalado uma vez por máquina, que copia a versão publicada no servidor para o computador e carrega a cópia local; `scripts\publicar.bat`, `scripts\publicar-equipe.bat` e `src\Syncro.Publicador` (publicar, voltar versão, situação); `Instalar Syncro.bat` para o TI; `config.padrao.json` da publicação. Ver `docs/distribuicao.md`.
- Lista da equipe cifrada (`dados\equipe.dat`), gerada das fontes do TI (`nomes_equipe.csv` + `nomes_completos_syncro.csv`); cada pessoa só abre a própria linha. Nada do Syncro fica na Biblioteca.

### Alterado
- Tela de carregamento só com o S girando, sem a barra e sem texto; o "carregando" das janelas HTML também ficou só com o símbolo.
- **Sobre** não deixa mais a tela de carregamento aberta por cima dele e mostra o link do repositório no GitHub (com botão para abrir). Foi para a gaveta do painel Syncro.
- Aba Syncro reorganizada: painel **Syncro** (Conta e Log de uso) primeiro, à esquerda; depois Documentação e Dados; **Personalização de Rotinas** num painel próprio, Personalização, no fim.
- **Preencher hierarquia** e **Tabela de pesquisa** saíram do painel Modelagem da aba Syncro para a aba **Sy-BIM** (painel Família). **Tabela de pesquisa** passou a se chamar **Adicionar Lookup Table** (o Id no log continua `tabela-pesquisa`).
- **Preencher hierarquia**: parâmetros deixam de ser sempre de instância. Pelo manual de revisão MEC, o DECO fica em tipo, e só vai para instância quando depende de CA_Exaustor; CA_Autor da Família e CA_Empresa são sempre instância. Parâmetros do DECO que já existem são convertidos, e a prévia mostra a troca.
- Fluxos alinhados com a base de referência descompilada (Bases/CONTEXTO_DIROOTS_SYNCRO.md), com implementação própria:
  - **Gerenciar parâmetros**: criar, remover, renomear, duplicar e adicionar usam uma transação por parâmetro dentro de um grupo; erro num parâmetro desfaz só ele, e tudo vira um único Desfazer. O **Valor** da criação em família é gravado em todos os tipos (antes, só no tipo atual); família sem tipos não ganha mais um tipo "Padrão". **Duplicar** copia o valor de cada tipo. No projeto, linha sem categorias vai para Modelo genérico; o vínculo usa `Insert` para parâmetro novo e `ReInsert` para existente (categorias somadas). Aplicar em arquivos .rfa descarta avisos durante o lote.
  - **Exportar folhas**: durante o lote, diálogos conhecidos do Revit são respondidos sozinhos (vista com modo temporário: desliga o modo e exporta) e avisos são descartados; diálogos desconhecidos continuam aparecendo e vão para o log. A fila de resultado mostra quantos foram respondidos.
  - Janelas sem travar: antes de executar uma ação, conferem se o projeto da janela ainda está aberto e é o ativo no Revit, para a alteração não cair em outro projeto (Exportar folhas, que trabalha com vários projetos, só confere se está aberto).
- **Editar valores**: janela refeita em HTML, na mesma base do Preencher hierarquia (decisão 0005). Funciona igual: Onde, categorias, parâmetro, filtro pelo valor atual, operações, coluna Novo valor editável, Montar, Selecionar no Revit e Aplicar no modelo. Os valores que o Revit não aceitar aparecem numa faixa vermelha acima da tabela, em vez de numa mensagem à parte. Ctrl+Enter aplica.
- Janelas em HTML (Editar valores e Preencher hierarquia) mais limpas: títulos de seção só em texto, sem o check e a faixa, e sem o rodapé listrado. Decisão 0005 revisada.

## 0.13.0 (2026-12-09)

### Adicionado
- **Preencher hierarquia** (painel Modelagem): escolhe Ordem, Classificação, Especificação e Detalhe da planilha CA_Ordem-Hieraquica-BIM numa janela só, mostra o valor atual e o novo de cada parâmetro, cria na família os parâmetros `CA_` da hierarquia e os da especificação e grava os valores como fórmula. Substitui a rotina Dynamo PREENCHER HIERARQUIA BIM; o caso do ventilador axial (insuflamento/exaustão com `CA_Exaustor`) continua.
- Janelas com conteúdo em HTML (`JanelaHtml`, WebView2), com base visual comum em `Web/base` e ponte JavaScript/C#. Decisão 0005.
- Campo `PlanilhaHierarquiaBim` no config.json.

### Alterado
- Temas pela identidade visual da Cadari, em todas as janelas: **Branco**, **Preto** (azul quase preto, com botão, seleção e destaques em dourado) e **Azul**.

### Corrigido
- **Gerenciar parâmetros** fechava com erro ("builtInParamGroup") em projetos com parâmetro de grupo antigo, desconhecido pela API atual. Esses parâmetros agora aparecem no grupo "Outros".

## 0.12.0 (2026-11-12)

### Alterado
- As janelas das ferramentas (Exportar folhas, Criar folhas, Gerenciar vistas, Tabela do Excel, Gerenciar parâmetros, Editar valores, Planilha de dados) não travam mais o Revit: ficam abertas enquanto você navega no modelo. Clicar de novo no botão traz a janela para a frente; fechar o projeto fecha as janelas dele.
- Avisos do Revit são descartados durante as operações em lote (erros continuam aparecendo).
- Exportar folhas: a janela continua aberta depois de exportar, para exportar de novo com outras opções.
- Editar valores: **Selecionar no Revit** não fecha mais a janela. Tabela do Excel: a vista abre no Revit assim que é gerada.
- O log de uso de cada ferramenta é gravado ao fechar a janela, com o resultado total e o tempo de uso.
- Decisão 0004 (janelas sem travar e avisos suprimidos).

## 0.11.0 (2026-11-11)

### Adicionado
- **Gerenciar parâmetros**: colunas **Descrição**, **Visível** e **Editável** na criação em massa (gravadas no arquivo de compartilhados); **Renomear** e **Duplicar** parâmetros da família; aba **Editor de compartilhados** (grupos, renomear, descrição, visível, editável, ocultar quando vazio, mover de grupo, novo GUID, excluir, salvar com cópia .bak).
- `ArquivoCompartilhados`: leitura e gravação do arquivo de parâmetros compartilhados preservando codificação, comentários e colunas.

## 0.10.0 (2026-11-11)

### Adicionado
- **Tabela do Excel**: vínculo gravado na vista (Extensible Storage); aba **Tabelas vinculadas** com situação, **Atualizar dados** (troca só os textos e mantém os ajustes do Revit), **Recriar**, **Trocar arquivo**, **Desvincular** e opção **Automático**; atualização automática ao abrir o projeto, registrada no log.

## 0.9.0 (2026-11-11)

### Adicionado
- **Exportar folhas**: fila de resultado com a situação de cada arquivo, **Repetir falhas**, **Salvar relatório** (.xlsx) e abrir arquivo com duplo clique; **Ordenar por** qualquer campo; **Separar o PDF combinado por** um parâmetro (um PDF por valor); campos `{Data}`, `{Hora}` e `{Usuario}` no nome e na pasta de destino. Ordenação e agrupamento entram nos perfis.

## 0.8.0 (2026-11-11)

### Adicionado
- **Gerenciar vistas** em quatro abas: Vistas (como antes), **Modelos de vista** (quantas vistas usam, filtros só usados/sem uso, renomear, duplicar, excluir), **Transferir modelo** (copia parâmetros escolhidos, sobreposições de categorias e filtros de um modelo para outros) e **Faixa de vista** (deslocamentos de várias plantas de uma vez, com o motivo quando o Revit recusa).

## 0.7.0 (2026-11-11)

### Adicionado
- **Perfis** de configuração: salvar com nome, aplicar, excluir; perfis locais em `%AppData%\Cadari\Syncro\perfis` e perfis da equipe numa pasta da rede (`PastaPerfisRede`). Primeiro uso: **Exportar folhas**.
- **Montador de nome**: janela para montar o padrão com campos e separadores, com prévia; no Exportar folhas, no Gerenciar vistas (renomear) e no Editar valores.
- Caixa de texto do Syncro para pedir um nome (`Mensagem.PerguntarTexto`).

## 0.6.0 (2026-11-11)

### Adicionado
- **Criar folhas**: aba **Folhas existentes** com edição de número e nome na tabela (pendente até aplicar), renomear em lote, troca de números entre folhas, exportar e importar pelo Excel (linhas sem ID viram folhas novas), converter marcadores de posição em folhas reais, criar revisões e atribuir ou retirar das folhas.

## 0.5.0 (2026-11-11)

### Adicionado
- **Planilha de dados**: cores no Excel (tipo, somente leitura, parâmetro inexistente) com legenda na aba Leia-me; opção **Uma linha por tipo**; escopo **Seleção**; listas suspensas para nível, fase, material e subprojeto.
- Gravação de nível, fase, material e subprojeto pelo nome (vale também no Editar valores).
- `PlanilhaXlsx`: estilos por célula, abas ocultas e listas suspensas.

## 0.4.0 (2026-11-11)

### Adicionado
- **Editar valores**: filtro pelo valor atual (contém, igual, diferente, começa com, termina com, vazio, não vazio), coluna com a quantidade de elementos por linha, operação **Limpar valor** e botão **Selecionar no Revit**.
- Documento `design/referencia-diroots.md`: comparação com as ferramentas DiRoots feita só com a documentação pública.

### Alterado
- Valor vazio em parâmetro numérico ou Sim/Não agora limpa o valor (vale também na importação da Planilha de dados).

## 0.3.0 (2026-11-11)

### Adicionado
- **Gerenciar parâmetros** funciona no editor de família (parâmetros de família ou compartilhados, com fórmula e valor inicial).
- Aba **Criar em massa**: tabela editável, colar do Excel (botão ou Ctrl+V), importar planilha, categorias aplicadas às linhas, coluna Situação com o resultado de cada parâmetro.
- **Aplicar em arquivos .rfa**: cria a mesma lista em várias famílias (abre, cria, salva, fecha) e, opcionalmente, recarrega no projeto.
- **Criar arquivo novo** de parâmetros compartilhados quando a máquina não tem um configurado.
- **Copiar para Criar em massa** a partir dos parâmetros existentes.
- Tipos de dado de instalações: fluxo de ar, tamanho de duto, potência, vazão, tamanho de tubo, pressão, tensão, corrente, potência elétrica, material, moeda e texto multilinha.

### Alterado
- Animação de carregamento no efeito simples (sem as cópias do efeito gradativo).

### Corrigido
- Criação de parâmetros em massa não funcionava sem arquivo de compartilhados configurado e exigia passar por três etapas em abas diferentes.

## 0.2.0 (2026-11-11)

### Adicionado
- Login obrigatório para usar as ferramentas, com criação de conta pelo e-mail da Cadari (base de e-mails configurável; modo provisório aceita o domínio). Senha guardada só como hash. Botão **Conta** (quem está conectado, tema, sair).
- Janelas no visual Cadari + Vizzo, minimalistas, com três temas (Claro, Escuro, Azul) trocados pela barra de título e salvos por pessoa.
- Animação de carregamento do Syncro no login e na tela de carregamento (leitura de folhas e exportação).
- **Exportar folhas** de vários projetos abertos de uma vez, com coluna Projeto, campo `{Projeto}` e subpasta por projeto.
- Ferramentas novas: **Gerenciar parâmetros**, **Editar valores**, **Planilha de dados**, **Tabela do Excel**, **Gerenciar vistas** e **Criar folhas**.
- Leitura e escrita de .xlsx sem biblioteca externa (`PlanilhaXlsx`).
- Campo `UsuarioSyncro` no log de uso.
- Decisão 0003 (login, temas e ferramentas de dados).

### Alterado
- Painéis da aba: Documentação, Dados e Syncro.

## 0.1.0 (2026-11-09)

### Adicionado
- Aba **Syncro** no Revit 2022 a 2026, montada a partir das ferramentas encontradas na DLL.
- `ComandoSyncro`: base das ferramentas C#, com log de uso, tempo de execução e tratamento de erro.
- Log de uso em `%AppData%\Cadari\Syncro\logs` (um `.jsonl` por usuário por mês), com cópia opcional para pasta central.
- Ferramenta **Exportar folhas** (PDF e DWG), com padrão de nome por parâmetros, conjuntos de folhas, PDF combinado e configuração DWG do modelo.
- Ferramentas **Log de uso** e **Sobre**.
- Decisões 0001 (arquitetura) e 0002 (contrato de ferramenta).
