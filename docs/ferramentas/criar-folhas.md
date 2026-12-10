# Criar folhas

**Id:** `criar-folhas` · **Painel:** Documentação · **Revit:** 2022 a 2026 · Referência de funcionalidade: SheetGen (DiRoots)

## Novas folhas

1. Monte a lista:
   - **Gerar sequência:** prefixo, início, passo, dígitos, quantidade e nome (ex.: A-101 a A-105, "Planta");
   - ou **Importar planilha:** coluna A número, coluna B nome, demais colunas = outros parâmetros da folha (cabeçalho com o nome exato);
   - a tabela também aceita edição e linhas novas à mão.
2. Escolha o **carimbo** ou marque **marcador de posição**.
3. A coluna **Situação** aponta número vazio, repetido ou já existente.
4. **Criar folhas**.

## Folhas existentes

Lista todas as folhas e marcadores de posição, com revisões. Número e nome podem ser editados direto na tabela; nada muda no modelo até **Aplicar alterações** (a coluna Alteração mostra o que está pendente e **Descartar alterações** volta tudo).

- **Renomear marcadas:** escolha Nome ou Número e a operação (localizar e substituir, prefixo, sufixo, maiúsculas...). **Aplicar na lista** só muda a tabela.
- **Trocar números entre folhas** funciona (A-101 vira A-102 e vice-versa): o Syncro passa por um número temporário.
- **Exportar planilha / Importar planilha:** ID, Número, Nome, Tipo e os parâmetros editáveis das folhas. Na volta, linhas com ID atualizam as folhas (ficam pendentes para conferir); linhas sem ID, com número e nome, vão para a aba **Novas folhas**.
- **Marcadores de posição:** marque os marcadores (use **Só marcadores**), escolha o carimbo e clique **Converter marcados em folhas**. Número, nome, parâmetros e revisões passam para a folha nova e o marcador é excluído.
- **Revisões:** escolha uma revisão e use **Atribuir às marcadas** ou **Retirar**. **Nova revisão** cria a revisão (descrição, data, emitida por e para) e já deixa selecionada na lista.

Números vazios ou repetidos aparecem na coluna Situação e bloqueiam a aplicação.

## Duplicar folhas

Marque as folhas, a quantidade de cópias e o sufixo do número (padrão `-COPIA`).

- **Duplicar as vistas:** cada vista é duplicada com detalhamento e colocada na mesma posição, com o mesmo tipo de viewport.
- Legendas e tabelas entram nas novas folhas sem duplicar.
- **Copiar parâmetros:** copia os parâmetros da folha e do carimbo.
