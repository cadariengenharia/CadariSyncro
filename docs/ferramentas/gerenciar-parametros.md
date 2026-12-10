# Gerenciar parâmetros

**Id:** `gerenciar-parametros` · **Painel:** Dados · **Revit:** 2022 a 2026 · Funciona em **projeto** e no **editor de família** · Referência de funcionalidade: ParaManager (DiRoots)

Gerencia os parâmetros do documento ativo numa grade só, no jeito do ParaManager: os existentes e os novos ficam na mesma lista, tudo é editado ali e nada vai para o modelo até **Aplicar**. O topo mostra se é PROJETO ou FAMÍLIA e qual arquivo de parâmetros compartilhados está em uso (**Escolher arquivo** ou **Criar arquivo novo**).

## Aba Parâmetros

| Coluna | O que é | Editável |
|---|---|---|
| ✓ / + / ✎ / ✕ | Existente, novo, alterado ou a apagar (passe o mouse para ver a situação) | não |
| Nome do parâmetro | | linha nova e parâmetro da família (compartilhado tem o nome do arquivo) |
| Origem | Parâmetro compartilhado, da família, de projeto ou incorporado (interno do Revit) | só linha nova |
| Disciplina e Tipo de parâmetro | Listas lidas do próprio Revit, no idioma dele | só linha nova (o Revit não troca o tipo de dado) |
| Agrupar sob | Grupo nas Propriedades | tudo menos incorporado |
| Instância/Tipo | | tudo menos incorporado |
| Valor (família) | Valor no tipo atual; ao aplicar, é gravado em **todos os tipos** | sem fórmula, editável e não de relatório |
| Fórmula (família) | Sem o sinal de igual | não incorporado e não de relatório |
| Categorias (projeto) | Botão **…** escolhe na lista. Tirar uma categoria apaga os valores do parâmetro nela | tudo menos incorporado |
| Varia em grupo (projeto) | Parâmetro de instância: o valor pode variar entre instâncias do mesmo grupo de modelo | instância |

Linhas novas ficam douradas, alteradas em azul e as marcadas para apagar em vermelho. O rodapé conta: total, criar, modificar, apagar e existentes.

- **+ Adicionar parâmetro**: linha nova no topo, com o nome `CA_Parâmetro 001` (o próximo número livre), Texto, Outros, Instância. Em família, nasce como parâmetro da família; no projeto, como compartilhado.
- **Filtros nos cabeçalhos** (Origem, Disciplina, Tipo de parâmetro, Agrupar sob, Instância/Tipo): a seta abre a lista de valores da coluna para marcar o que aparece, como no Excel. Cabeçalho com filtro ativo fica dourado. **Procurar** busca pelo nome (e pelas categorias). **Mostrar parâmetros existentes** desmarcado deixa só o que tem alteração pendente.
- **Botão direito** numa linha, ou em várias selecionadas com Ctrl ou Shift: **Duplicar parâmetros**, **Apagar parâmetros** e **Descartar alterações**. A tecla Delete também marca para apagar.
- **Ações em lote** (valem para as linhas marcadas na caixa; sem nenhuma marcada, para as selecionadas): Duplicar, Apagar, Descartar alterações; no projeto, **Definir categorias**, **Aplicar em famílias do projeto** e **Aplicar em arquivos .rfa**; na família, **Tornar compartilhado** e **Tornar da família**.
- **Duplicar**: a cópia entra no topo como linha nova, com o nome `Nome Cópia 01`. Em família, a cópia é sempre parâmetro da família, mesmo quando o original é compartilhado. No projeto todo parâmetro é compartilhado (exigência do Revit), então a cópia ganha um GUID novo.
- **Apagar**: linha nova sai da lista; existente fica marcada e só é apagada ao aplicar (apagar de novo tira a marca). Parâmetros internos do Revit não saem.
- **Aplicar**: confere nomes vazios, repetidos e com caractere proibido, pede confirmação e grava: apaga, altera e cria, um parâmetro por transação (erro num não desfaz os outros), tudo num único Ctrl+Z. Linhas novas que o Revit recusar voltam para o topo com o motivo.
- **Descartar tudo** volta a grade ao modelo; **↻** lê o modelo de novo. Fechar a janela com alteração pendente pede confirmação.

Parâmetro compartilhado novo: se o arquivo de compartilhados configurado tiver a definição (mesmo GUID, ou mesmo nome e tipo), ela é usada. Senão, o Syncro cria a definição num arquivo temporário (GUID novo), sem mexer no arquivo da empresa, e volta o arquivo configurado no fim.

### Importar / Exportar

- **Exportar para Excel**: as marcadas (ou todas as visíveis). Colunas: GUID, Id (família) ou UniqueId (projeto), Nome, Origem, Disciplina, Tipo de parâmetro, Agrupar sob, Instância/Tipo e Valor e Fórmula (família) ou Categorias e Varia em grupo (projeto). Listas suspensas nas colunas de escolha; células cinza não são alteradas pela importação.
- **Importar do Excel**: liga cada linha ao parâmetro pelo GUID, depois pelo Id/UniqueId e por fim pelo nome. Com correspondência, altera o parâmetro (inclusive o nome de parâmetros da família); sem, vira linha nova no topo. Linha nova com disciplina, tipo ou grupo desconhecido é ignorada; nome repetido ganha número (`Nome 001`). O relatório mostra tudo o que foi ignorado ou ajustado. Nada vai para o modelo até Aplicar.
- **Importar parâmetros compartilhados**: lista o arquivo de compartilhados configurado em ordem de grupo e de nome, com lista de grupos (Todos ou um grupo), busca pelo nome, marcar vários e **Ocultar parâmetros não marcados**. Os importados entram no topo como linhas novas, com Agrupar sob sugerido pelo tipo de dado (texto em Texto, comprimento em Cotas...). Os que já estão na lista aparecem apagados.
- **Exportar parâmetros compartilhados**: grava as marcadas (ou visíveis) num arquivo de compartilhados, num grupo escolhido. Se o arquivo existir, acrescenta e pula o que já está lá. Compartilhados mantêm o GUID; os da família ganham um GUID novo no arquivo (no modelo continuam como estão).

### Levar para famílias (projeto)

- **Aplicar em famílias do projeto**: as linhas marcadas vão para as famílias escolhidas: cada uma é aberta no editor, recebe os parâmetros, é recarregada no projeto sobrescrevendo os valores e fechada sem salvar. Famílias no local e protegidas ficam de fora. Um único Ctrl+Z.
- **Aplicar em arquivos .rfa**: abre cada arquivo escolhido, cria os parâmetros, salva e fecha; pergunta se recarrega no projeto.

### Família

- **Tornar compartilhado** e **Tornar da família** trocam o parâmetro mantendo valores, fórmulas e associações e gravam na hora (por isso pedem que não haja alteração pendente).

## Editor de compartilhados

Edita o arquivo de parâmetros compartilhados configurado no topo da janela.

- **Grupos**: criar, renomear (duplo clique) e excluir (só vazios). **Só o grupo selecionado** filtra a lista.
- **Parâmetros**: editar nome e descrição, ligar e desligar Visível, Editável e Ocultar quando vazio; **Mover marcados** para outro grupo; **Novo GUID nos marcados**; **Excluir marcados**.
- Nada muda até **Salvar arquivo**, que confere nomes e GUIDs repetidos e guarda uma cópia `.bak` do arquivo anterior. **Recarregar** descarta o que não foi salvo.
- Atenção: mudar nome ou GUID de um parâmetro já usado em projetos e famílias faz o Revit tratá-lo como outro parâmetro.

Remover, renomear, duplicar e as trocas acima também usam uma transação por parâmetro e um único Desfazer.

## Limitações

- No projeto, parâmetro não compartilhado não pode ser criado pela API do Revit; por isso todo parâmetro de projeto é compartilhado.
- Não muda o tipo de dado de parâmetros existentes (nem o Revit permite).
- Não edita Descrição, Visível, Editável e Ocultar quando vazio de parâmetros compartilhados pela grade: use o Editor de compartilhados.
- Não cria parâmetros associados a famílias aninhadas.
