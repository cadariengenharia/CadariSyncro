# Planilha de dados

**Id:** `planilha-dados` · **Painel:** Dados · **Revit:** 2022 a 2026 · Referência de funcionalidade: SheetLink (DiRoots)

Leva parâmetros dos elementos para o Excel e traz de volta o que foi editado.

## Exportar para Excel

1. **Onde:** Seleção (o que está selecionado no Revit), Vista ativa ou Projeto.
2. Marque as categorias. Opções:
   - **Incluir parâmetros de tipo:** colunas `[Tipo] Nome` ao lado dos de instância;
   - **Uma linha por tipo:** cada linha é um tipo (só parâmetros de tipo), com a coluna **Qtd. elementos**. É o jeito mais seguro de editar tipos.
3. Marque os parâmetros (colunas). A coluna Edição diz se o parâmetro é editável.
4. **Exportar planilha**. Sai um .xlsx com uma aba por categoria e a aba Leia-me.

### Como a planilha vem

| Cor da célula | Significa |
|---|---|
| Amarelo | Valor de parâmetro de tipo: vale para todos os elementos do tipo |
| Vermelho claro, texto cinza | Somente leitura: é ignorado na importação (inclui ID, Categoria e Família e tipo) |
| Cinza | O parâmetro não existe naquele elemento |

Parâmetros de **nível, fase, material e subprojeto** ganham lista suspensa com os nomes do projeto (os valores ficam numa aba oculta chamada Listas).

## Importar do Excel

1. **Escolher planilha** (a mesma gerada acima, editada; funciona com as duas formas: por elemento ou por tipo).
2. A tabela mostra só o que mudou: aba, ID, parâmetro, valor no modelo e na planilha.
3. **Aplicar alterações no modelo**.

## Regras da planilha

- Não altere a coluna **ID** nem os cabeçalhos.
- Colunas `[Tipo] Nome` alteram o tipo: todos os elementos daquele tipo mudam juntos. Se linhas do mesmo tipo tiverem valores diferentes, vale a última.
- Números aceitam unidade (`1200 mm`). Sim/Não aceita Sim ou Não. Célula vazia limpa o valor.
- Nível, fase, material e subprojeto são gravados pelo nome (use a lista suspensa).
- Parâmetros somente leitura são ignorados.
