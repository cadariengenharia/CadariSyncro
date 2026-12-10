# Tabela do Excel

**Id:** `tabela-excel` · **Painel:** Documentação · **Revit:** 2022 a 2026 · Referência de funcionalidade: TableGen (DiRoots)

Desenha uma aba de planilha como tabela numa vista de desenho (linhas de detalhe + textos), em escala 1:1, pronta para arrastar para a folha. A vista fica **vinculada** à planilha.

## Nova tabela

1. **Escolher planilha** e a **Aba**. A prévia mostra as linhas.
2. Confira o **Nome da vista de desenho** e os tipos de texto do corpo e do cabeçalho.
3. Se quiser, marque **Atualizar sozinho ao abrir o projeto**.
4. **Gerar tabela**. A vista abre quando a janela fecha.

## Tabelas vinculadas

Lista as vistas que vieram de planilhas, com a **Situação**: Atualizada, Planilha mudou ou Arquivo não encontrado.

| Botão | O que faz |
|---|---|
| **Atualizar dados** | Troca só os textos. Mantém posições, tipos de texto e linhas ajustados no Revit. Se a planilha ganhou ou perdeu linhas ou colunas, recria a tabela |
| **Recriar** | Apaga e desenha de novo, com larguras recalculadas (ajustes feitos à mão se perdem) |
| **Trocar arquivo** | Aponta as marcadas para outra planilha (mesma aba) e atualiza |
| **Desvincular** | Mantém a vista e o desenho, só desfaz o vínculo |
| **Abrir vista** | Abre a vista selecionada ao fechar a janela |
| Coluna **Automático** | Liga ou desliga a atualização ao abrir o projeto |

## Atualização automática

Ao abrir um projeto, as tabelas com **Automático** cuja planilha mudou têm os textos atualizados numa ação "Syncro: Atualizar tabelas do Excel" (dá para desfazer). Projetos somente leitura e vínculos são ignorados. O resultado vai para o log de uso.

## Como o vínculo é guardado

Na própria vista de desenho (Extensible Storage do Revit): arquivo, aba, tipos de texto, data da planilha na última atualização e a posição de cada célula. Por isso ele vai junto com o modelo, inclusive em projetos colaborativos.

## Limitações (v0.10.0)

- Atualizar dados não recalcula larguras de coluna: se um texto ficar maior que a coluna, use **Recriar**.
- Não copia formatação, cores ou células mescladas do Excel, nem intervalos nomeados.
- O caminho da planilha é absoluto: se a pasta mudar, use **Trocar arquivo**.
