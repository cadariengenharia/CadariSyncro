# Editar valores

**Id:** `editar-valores` · **Painel:** Dados · **Revit:** 2022 a 2026 · Referência de funcionalidade: OneParameter (DiRoots)

Muda o valor de um parâmetro em vários elementos de uma vez, com prévia antes de gravar. Também filtra os elementos pelo valor atual e seleciona no Revit os que casam.

Funciona em projeto e no **editor de família**. Na família, cada linha é um **tipo da família**: o Syncro torna cada tipo o atual e grava o valor nele (uma transação por tipo, um único Desfazer, e o tipo ativo volta no fim). Só aparecem parâmetros sem fórmula, editáveis e que não são de relatório. Seleção, Vista ativa e Selecionar no Revit não se aplicam na família.

## Passo a passo

1. **Onde:** Seleção (o que está selecionado no Revit), Vista ativa ou Projeto.
2. Marque as **categorias**. Marque **Mostrar parâmetros de tipo** para editar tipos.
3. Escolha o **parâmetro** (só aparecem os editáveis).
4. (Opcional) **Filtrar pelo valor atual**: Contém, Igual a, Diferente de, Começa com, Termina com, Vazio ou Não vazio, com opção de diferenciar maiúsculas. A tabela passa a mostrar só o que casa, e a operação vale só para essas linhas. A coluna **Qtd.** mostra quantos elementos cada linha representa (em parâmetro de tipo, quantos usam o tipo).
5. Escolha **o que fazer**:

| Operação | Exemplo |
|---|---|
| Definir valor | `{Nível} - {Marca}` combina outros parâmetros do elemento |
| Localizar e substituir | `Pav` por `Pavimento` |
| Prefixo / Sufixo | `PCI-` no começo |
| MAIÚSCULAS, minúsculas, Primeira Letra Maiúscula, Limpar espaços | |
| Numerar em sequência | prefixo `EXT-`, início 1, passo 1, 2 dígitos: EXT-01, EXT-02... |
| Limpar valor | deixa o parâmetro vazio (número e Sim/Não ficam sem valor quando o parâmetro permite) |

6. Confira a coluna **Novo valor** (dá para editar à mão; mudar a operação ou o texto recalcula a coluna e descarta o que foi editado) e clique **Aplicar no modelo** (ou Ctrl+Enter). O Syncro pede confirmação, e tudo vira uma única ação no Desfazer. Os valores que o Revit não aceitar aparecem numa faixa vermelha acima da tabela.

**Montar** (ao lado do campo Valor) abre o montador de nome com os outros parâmetros do elemento e separadores, como no Exportar folhas.

**Selecionar no Revit** seleciona os elementos que estão na lista (depois do filtro). A janela continua aberta. Serve para achar, por exemplo, todos os equipamentos com "Marca" vazia.

Números aceitam unidade (`1200 mm`). Sim/Não aceita Sim ou Não. Parâmetros de referência (nível, material) não são editados por texto.

## Para quem mantém

- Janela em HTML (decisão 0005): `src/Syncro/Web/ferramentas/editar-valores.html` e `.js`, aberta por `Interface/Parametros/EditarValoresJanela.cs` (herda de `JanelaHtml`).
- A página só guarda as escolhas e desenha. Lista de elementos, filtro e prévia são calculados no C#: `Revit/EdicaoValores.cs` (elementos, linhas e gravação) e, no `Syncro.Nucleo`, `FiltroValor`, `TransformacaoTexto` e `Numeracao`.
- Métodos chamados pela página: `iniciar`, `escopo`, `categorias`, `parametro`, `aplicar` e `selecionar` (usam a API do Revit, `RegistrarNoRevit`); `filtrar`, `previa` e `montar` (sem API, `Registrar`).
- O botão **Montar** ainda abre o montador de nome em WPF (`Interface/Folhas/MontadorNomeJanela.cs`), compartilhado com Exportar folhas e Gerenciar vistas.
