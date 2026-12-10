# Adicionar Lookup Table

Aba **Sy-BIM**, painel **Família** (antes "Tabela de pesquisa", na aba Syncro; o Id no log continua `tabela-pesquisa`). Carrega um CSV de tabela de pesquisa (lookup table) na família aberta, cria os tipos, grava a chave em cada tipo e as fórmulas `size_lookup` nos parâmetros. Substitui a rotina Dynamo `ADD LOOKUP TABLE.dyn`.

| Entra | Sai |
|---|---|
| Família aberta no editor de famílias | Tabela de pesquisa carregada na família (Gerenciar tabelas de pesquisa) |
| CSV da tabela | Um tipo por nome da primeira coluna |
| | Fórmulas `size_lookup` nos parâmetros da tabela |
| | Fórmula de `CA_Alimentação` (equipamentos com características elétricas) |

## Formato do CSV

O mesmo que o Revit pede para tabelas de pesquisa, como os CSVs da biblioteca (`Z:\Biblioteca\Revit\03-Biblioteca\04-MEC\...\CSV`):

```
,CA_Tipo##other##,CA_Largura##length##millimeters,CA_Altura##length##millimeters,CA_Descrição##other##
AH,AH,225,75,GRELHA AH 225x75mm
AGS-T,AGS-T,225,125,GRELHA AGS-T 225x125mm
```

- **Primeira coluna**: nome do tipo. Linhas com o mesmo nome viram um tipo só.
- **Demais colunas**: parâmetros, no formato `Nome##tipo##unidade` (`other` para texto).
- **Segunda coluna**: a **chave da busca**. É o parâmetro usado no `size_lookup` e o valor que cada tipo recebe.
- Separador vírgula, ponto e vírgula, tab ou barra vertical (detectado sozinho). UTF-8 ou o padrão do Excel em português (Windows-1252).
- O nome da tabela no Revit é o nome do arquivo, sem `.csv`.

## Passo a passo

1. Abra a família (**Editar família**) e clique em **Tabela de pesquisa** na aba Syncro.
2. Clique em **Escolher CSV**.
3. Confira a prévia:
   - **Tabela**: nome no Revit, linhas, colunas, separador e chave. Avisa se a família já tem uma tabela com esse nome (ela é substituída) e se o parâmetro chave não existe na família.
   - **Fórmulas**: cada coluna do CSV, o tipo e a fórmula que o parâmetro vai receber. Parâmetros que não existem na família aparecem apagados. Desmarque os que não quiser.
   - **Tipos**: os tipos que serão criados (novo) ou que já existem, e o valor da chave de cada um. Dá para desligar a criação dos tipos e a gravação da chave.
   - **Alimentação elétrica**: aparece quando o CSV tem a coluna `CA_Características Elétricas do equipamento`.
4. Clique em **Adicionar à família** (ou Ctrl+Enter). A coluna **Situação** mostra o resultado de cada parâmetro e de cada tipo. Tudo fica num só Desfazer: "Syncro: Adicionar tabela de pesquisa". Se o Revit recusar o CSV, nada é alterado.

## Fórmulas

| Parâmetro na família | Fórmula |
|---|---|
| Texto | `size_lookup("TABELA", "PARAMETRO", "NF", CHAVE)` |
| Número, comprimento, ângulo... | `size_lookup("TABELA", "PARAMETRO", 0, CHAVE)*1` |
| A própria chave | sem fórmula: recebe o valor da segunda coluna em cada tipo |

O valor da chave é gravado na unidade do cabeçalho (ex.: `millimeters`), convertido para o Revit.

## Alimentação elétrica (CA_Alimentação)

Vale quando o CSV tem a coluna `CA_Características Elétricas do equipamento` com valores como `1500W - 220V/ 1f` e a família tem `CA_Ordem = EQUIPAMENTOS` (use o **Preencher hierarquia** antes). Monta um `if` encadeado com as potências da tabela, comparando `CA_Potência` (e `CA_Tensão` em 220 V), igual à rotina original:

| Tensão da tabela | Resultado |
|---|---|
| 127 V | `"<potência>W - 127V/ 1f"`, senão `"N/A"` |
| 380 V | `"<potência>W - 380V/ 3f"`, senão `"N/A"` |
| 220 V monofásico | 220 → `"…W - 220V/ 1f"`; 127 → `"…W - 127V/ 2f"`; senão `"NF"` |
| 220 V trifásico | 127 → `"…W - 220V/ 1f"`; 220 → `"…W - 220V/ 3f"`; senão `"NF"` |

Se as linhas tiverem tensões ou fases diferentes, vale a da primeira linha, e a janela avisa.

## Diferenças em relação à rotina Dynamo

- Prévia completa antes de gravar: tipos novos e existentes, valor da chave, fórmula de cada parâmetro e o que já está na família.
- A chave não recebe fórmula. A rotina tentava, e o Revit recusava por referência circular.
- A chave é gravada em cada tipo com o valor da segunda coluna, na unidade certa. Isso funciona também quando a chave é numérica, como no `VDF.csv`. A rotina tentava gravar o nome do tipo.
- A fórmula de `CA_Alimentação` é gravada uma vez só. A rotina gravava duas vezes, por um bloco repetido.
- A rotina gravava em `CA_Descrição` a primeira mensagem de erro, uma sobra de teste. A ferramenta não faz isso.
- Erro do Revit ao importar o CSV desfaz tudo e mostra a linha ou coluna com problema.

## Limitações

- Busca por uma chave só (a segunda coluna), como na rotina. Em tabelas com várias linhas por tipo (ex.: `GRELHAS TROPICAL.csv`, com 1800 linhas para cada modelo), o `size_lookup` devolve a primeira linha do modelo. Para variar por tamanho, a busca precisaria de mais chaves (ex.: `CA_Tipo` e `CA_Largura`).
- Só no editor de famílias. Não cria parâmetros que faltam: crie-os antes (ex.: **Gerenciar parâmetros** ou **Preencher hierarquia**).
