# Referência DiRoots: o que eles fazem e o que falta no Syncro

Levantamento feito em 2026-11-11 **só com a documentação pública** da DiRoots (docs.dirootsone.diroots.com, docs.prosheets.diroots.com, páginas de produto, notas de versão de revendedores). Nada foi baixado nem descompilado: a licença proíbe. O objetivo é ter lógica parecida com implementação própria. Pontos que a documentação não cobre só se confirmam usando o plugin no Revit.

Observação: parte das ferramentas DiRoots é Premium (SheetLink, TableGen, OneParameter e alguns recursos do ProSheets e do SheetGen).

## Padrões comuns a todas as ferramentas deles

| Padrão | No Syncro hoje | Proposta |
|---|---|---|
| Escopo Modelo / Vista ativa / Seleção em todas as ferramentas | Parcial (Editar valores tem os três; Planilha de dados não tem Seleção) | Padronizar os três escopos |
| Tabelas com busca, ordenação e colunas de parâmetro extras (clique direito no cabeçalho) | Busca e ordenação sim; colunas extras não | Componente de tabela com "Adicionar coluna de parâmetro" |
| Alterações em espera ("staging") e só aplicar no fim; "limpar alterações" | Prévia em Editar valores, Gerenciar vistas e Criar folhas | Manter prévia + botão "Descartar alterações" em todas |
| Renomear em lote e "Build Name" (parâmetros + separadores + contador) | Montador de nome (v0.7.0) em exportação, vistas e valores; contador fica na numeração em sequência | Feito |
| Conjuntos salvos de vistas/folhas (V/S Sets) | Usa os Conjuntos de folhas do Revit | Manter os do Revit (não criar formato próprio) |
| Perfis salvos (configurações por pessoa ou na rede) | Perfis (v0.7.0) no Exportar folhas; `BarraPerfis` pronta para as outras ferramentas | Feito (estender) |
| Exportar lista para Excel, editar e reimportar | Planilha de dados e Gerenciar parâmetros | Estender para vistas e folhas |

## Por ferramenta

### Exportar folhas (referência: ProSheets)

| Deles | Syncro | Prioridade |
|---|---|---|
| Perfis com regras de nome e formatos | Sim (v0.7.0) | Feito |
| PDF combinado agrupado por parâmetro, com ordenação | Sim (v0.9.0) | Feito |
| Variáveis no caminho e no nome (data, usuário, revisão) | Sim (v0.9.0): {Data}, {Hora}, {Usuario} | Feito |
| Fila com status por linha, repetir só as falhas, relatório XLSX | Sim (v0.9.0) | Feito |
| Exportar vistas, não só folhas | Não | Média |
| DWF, DGN, NWC, IFC, imagem | Não | Baixa |
| Tamanho do papel por folha no combinado (Revit 2023+) | Papel = tamanho da folha | Conferir no teste |

### Gerenciar parâmetros (referência: ParaManager)

| Deles | Syncro | Prioridade |
|---|---|---|
| Criar em massa, categorias, projeto e família | Sim (v0.3.0) | Feito |
| Propriedades ao criar: descrição, editável pelo usuário, visível, ocultar sem valor | Sim (v0.11.0); ocultar sem valor pelo editor | Feito |
| Renomear e duplicar parâmetros existentes | Sim em família (v0.11.0); no projeto a API não permite | Feito |
| Transferir parâmetros de uma família para outras | Aplicar lista em vários .rfa (abre cada um) | Feito (outra lógica) |
| Editor do arquivo de compartilhados (grupos, novo GUID) | Sim (v0.11.0) | Feito |
| Parâmetros associados a famílias aninhadas | Não | Baixa |

### Editar valores (referência: OneParameter)

Confirmado: o OneParameter é edição de **valores** em lote (a interpretação do Syncro estava certa).

| Deles | Syncro | Prioridade |
|---|---|---|
| Filtrar elementos pelo valor atual (contém, vazio, não vazio, maiúsculas) | Sim (v0.4.0) | Feito |
| Selecionar no Revit os elementos filtrados | Sim (v0.4.0) | Feito |
| Limpar valor | Sim (v0.4.0) | Feito |
| Prefixo, sufixo, localizar e substituir, definir | Sim, com prévia e combinação de parâmetros | Feito |

### Planilha de dados (referência: SheetLink)

| Deles | Syncro | Prioridade |
|---|---|---|
| Cores no Excel: tipo, somente leitura, parâmetro inexistente; aba de instruções | Sim (v0.5.0) | Feito |
| Uma linha por tipo ("por Type ID") | Sim (v0.5.0) | Feito |
| Listas suspensas no Excel (nível, fase, material, workset) | Sim (v0.5.0) | Feito |
| Categorias de anotação, tabelas (schedules), ambientes e espaços (inclusive criar novos) | Só categorias de modelo | Média |
| Escopo Seleção e caixa de corte | Seleção sim (v0.5.0); caixa de corte não | Baixa |
| Perfis | Não | Média |
| Preservar zeros à esquerda e texto numérico | Já grava tudo como texto | Feito |

### Tabela do Excel (referência: TableGen)

| Deles | Syncro | Prioridade |
|---|---|---|
| Guarda o vínculo com o arquivo; "atualizar só dados" mantendo a formatação; atualização automática ao abrir | Sim (v0.10.0) | Feito |
| Intervalo nomeado, área de impressão | Aba inteira | Média |
| Mapear bordas e estilos do Excel para estilos de linha e texto do Revit | Não | Média |
| Vista de legenda ou desenho; modo imagem; Word e PDF | Só desenho | Baixa |

### Gerenciar vistas (referência: ViewManager)

| Deles | Syncro | Prioridade |
|---|---|---|
| Aba de modelos de vista (editar, duplicar, excluir, só os usados) | Sim (v0.8.0) | Feito |
| Transferir propriedades escolhidas de um modelo para outros | Sim (v0.8.0), com categorias e filtros | Feito |
| Faixa de vista (View Range) em lote, com validação | Deslocamentos (v0.8.0); troca de nível não | Feito (parcial) |
| Exportar para Excel e reimportar | Não | Média |
| Colunas de parâmetro extras e Build Name | Montador de nome (v0.7.0); colunas extras não | Baixa |

### Criar folhas (referência: SheetGen)

| Deles | Syncro | Prioridade |
|---|---|---|
| Criar N folhas a partir de uma folha modelo (com vistas, legendas e tabelas) | Duplicar folhas (equivalente) | Feito |
| Converter marcadores de posição em folhas reais | Sim (v0.6.0) | Feito |
| Editar folhas existentes em lote e por Excel (número, nome, parâmetros) | Sim (v0.6.0) | Feito |
| Escolher e posicionar vistas nas folhas | Não | Média |
| Revisões: criar e atribuir por folha | Sim (v0.6.0) | Feito |
| Build Number com contador | Sequência com prefixo, início, passo e dígitos | Feito |
| Sheet Collections (Revit 2025+) | Não | Baixa |

## Ordem sugerida

1. ~~Editar valores: filtro por valor, selecionar no Revit, limpar valor~~ (feito na v0.4.0).
2. ~~Planilha de dados: cores, linha por tipo, escopo Seleção, listas suspensas~~ (feito na v0.5.0).
3. ~~Criar folhas: editar existentes por Excel, marcadores para folhas reais, revisões~~ (feito na v0.6.0).
4. ~~Padrões comuns: perfis e montador visual de nome~~ (feito na v0.7.0; perfis ainda só no Exportar folhas).
5. ~~Gerenciar vistas: modelos de vista, transferência e faixa de vista~~ (feito na v0.8.0).
6. ~~Exportar folhas: perfis, agrupamento do PDF, fila com repetição, relatório~~ (feito na v0.7.0 e v0.9.0).
7. ~~Tabela do Excel: vínculo e atualizar só dados~~ (feito na v0.10.0).
8. ~~Gerenciar parâmetros: propriedades, renomear e duplicar, editor de compartilhados~~ (feito na v0.11.0).

## Segunda rodada: padrões de arquitetura (2026-11-12)

Fonte: análise só da estrutura do DiRoots.One 2.9.1 (nomes de classes, herança e tipos da API do Revit), feita a partir dos metadados, sem executar a DLL e sem desfazer a ofuscação. A lógica interna dos métodos não ficou visível e nada foi copiado; o que segue são padrões de engenharia comuns a add-ins do Revit, comparados com o Syncro.

| Padrão observado | No Syncro | Prioridade |
|---|---|---|
| Janelas que ficam abertas sem travar o Revit (modeless), gravando no modelo via `ExternalEvent` | Sim (v0.12.0, decisão 0004) | Feito |
| Suprimir avisos do Revit em operações em lote (`FailuresProcessing`) | Sim (v0.12.0, `TransacaoSyncro`) | Feito |
| Editar valores dentro do editor de família, aplicando em cada tipo da família (`FamilyManager` por `FamilyType`) | Editar valores só em projeto | Alta |
| Coluna de ID oculta e protegida na planilha de dados (usa `UniqueId`, que sobrevive a cópia entre arquivos) | ID visível, só leitura por cor | Média |
| Exportar e importar tabelas (`ViewSchedule`) e categorias de anotação/ambientes na planilha de dados | Só categorias de modelo | Média |
| Colocar vistas em folhas, renumerar folhas, nuvens de revisão e conjuntos de folhas (`ViewSheetSetting`) | Revisões e duplicação; colocar vistas e conjuntos não | Média |
| Edição em lote de parâmetros das vistas e colocar vistas em folhas a partir do Gerenciar vistas | Renomear, modelo, duplicar, excluir | Média |
| Mapear estilos do Excel para tipos de texto e de linha, e gerar em vista de legenda | Tipos fixos, só vista de desenho | Baixa |
| Parâmetros associados a famílias aninhadas | Não | Baixa |
| Carregar dependências num contexto isolado | O Syncro não usa bibliotecas de terceiros (Excel próprio), então o risco de conflito é baixo; o Revit 2026 já isola add-ins | Não fazer agora |
| Excel com Syncfusion (pago) | `PlanilhaXlsx` próprio, sem dependência | Manter |

Ordem sugerida para a terceira rodada:

1. ~~Base comum: janelas modeless com `ExternalEvent` e supressão de avisos em lote~~ (feito na v0.12.0).
2. ~~Editar valores no editor de família~~ (feito, não lançado).
3. Planilha de dados: ID oculto por `UniqueId`, tabelas e categorias de anotação.
4. Criar folhas e Gerenciar vistas: colocar vistas em folhas, renumerar, conjuntos de folhas.
