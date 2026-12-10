# Gerenciar vistas

**Id:** `gerenciar-vistas` · **Painel:** Documentação · **Revit:** 2022 a 2026 · Referência de funcionalidade: ViewManager (DiRoots)

Quatro abas. Toda operação vira uma ação no Desfazer do Revit (Ctrl+Z).

## Vistas

Lista as vistas do projeto (nome, tipo, escala, modelo de vista, folha) e faz operações em lote nas marcadas.

- **Filtros:** busca por nome, tipo de vista e **Só fora de folhas**.
- **Renomear:** localizar e substituir, prefixo, sufixo, maiúsculas, ou **Definir valor** com parâmetros da vista entre chaves. **Montar** abre o montador de nome. A coluna **Novo nome** mostra o resultado antes de aplicar.
- **Modelo de vista:** aplica o modelo nas vistas compatíveis.
- **Duplicar:** simples, com detalhamento ou como dependente, de 1 a 20 cópias.
- **Excluir:** pede confirmação e avisa quantas estão em folhas. A vista ativa não é excluída.

## Modelos de vista

Lista os modelos com o tipo de vista e quantas vistas usam cada um. Filtros **Só os usados** e **Só sem uso** (bom para limpar o projeto).

- **Renomear marcados**, com prévia na coluna Novo nome.
- **Duplicar marcados.**
- **Excluir marcados:** avisa quantas vistas usam os modelos; essas vistas ficam sem modelo e mantêm a aparência atual.

## Transferir modelo

Copia propriedades de um modelo para outros:

1. Escolha o **modelo de origem**.
2. Marque **o que copiar**: os parâmetros do modelo (escala, nível de detalhe, faixa de vista, estilo visual...) e, se quiser, **Visibilidade/Gráficos: categorias** (visível e sobreposições de cada categoria e subcategoria) e **Visibilidade/Gráficos: filtros** (adiciona os filtros que faltam e copia visibilidade e sobreposições).
3. Marque os **modelos de destino** (por padrão, só os do mesmo tipo de vista).
4. **Transferir.** Propriedades que não existem no destino aparecem no aviso final.

## Faixa de vista

Lista as plantas com os quatro planos (superior, corte, inferior, profundidade) no formato "nível + deslocamento em mm".

1. Marque as plantas (filtre por nome ou nível).
2. Preencha os deslocamentos novos em milímetros; deixe vazio o que não deve mudar. Os níveis de cada plano não mudam.
3. **Aplicar nas marcadas.** A coluna **Situação** mostra Alterada, ou o motivo da recusa: faixa inválida (o Revit não aceita corte abaixo do inferior, por exemplo) ou faixa controlada pelo modelo de vista (nesse caso, altere o modelo).

## Limitações (v0.8.0)

- Faixa de vista: muda só deslocamentos, não troca o nível de referência dos planos.
- Não exporta a lista de vistas para Excel.
