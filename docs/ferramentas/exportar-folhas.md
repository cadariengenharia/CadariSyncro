# Exportar folhas

**Id:** `exportar-folhas` · **Painel:** Documentação · **Revit:** 2022 a 2026

Exporta as folhas marcadas para PDF e DWG de uma vez, de um ou de vários projetos abertos, com o nome de cada arquivo montado a partir dos parâmetros da folha. Usa o exportador de PDF nativo do Revit (2022+), sem impressora virtual.

## Passo a passo

1. Abra o projeto (ou os projetos). Se quiser, selecione folhas no Navegador de Projeto antes: elas já vêm marcadas.
2. Clique em **Syncro > Exportar folhas**. Com mais de um projeto aberto, aparece o quadro **Projetos abertos**: marque os que entram. A coluna **Projeto** mostra de onde vem cada folha e **Uma subpasta por projeto** separa os arquivos.
3. Marque as folhas. Atalhos:
   - **Buscar** filtra por número ou nome;
   - **Conjunto** mostra e marca as folhas de um conjunto salvo no modelo;
   - **Marcar** / **Desmarcar** agem sobre as folhas visíveis.
4. Em **Nome do arquivo**, monte o padrão. Campos entre chaves viram o valor do parâmetro. Use a lista e **Inserir** para escolher um campo. A coluna **Nome do arquivo** mostra o resultado.
5. Em **Destino**, escolha a pasta. **Criar subpastas PDF e DWG** separa os formatos.
6. Escolha **PDF**, **DWG** ou os dois e ajuste as opções.
7. Clique em **Exportar**. No final aparece o resumo e o botão **Abrir pasta**.

## Perfis

No topo do painel da direita, **Perfil** guarda todas as opções (padrão de nome, pasta, subpastas, PDF, cor, DWG) com um nome, por exemplo "Entrega PCI - PDF e DWG". Escolher o perfil na lista aplica as opções. Perfis da equipe aparecem com "(rede)" quando `PastaPerfisRede` está configurada.

## Montar o nome

**Montar** abre o montador: escolha os campos à esquerda, intercale separadores (" - ", "_", espaço, ponto ou qualquer texto), reordene e veja a prévia com uma folha de exemplo.

## Campos do nome

| Campo | Valor |
|---|---|
| `{Numero da folha}` | Número da folha |
| `{Nome da folha}` | Nome da folha |
| `{Revisao}` | Revisão atual da folha |
| `{Projeto}` | Nome do arquivo do projeto de origem |
| `{Data}`, `{Hora}`, `{Usuario}` | Data (aaaa-mm-dd), hora (hhmm) e usuário do Windows no momento da exportação. Também valem no caminho da pasta |
| `{Data da revisao}` | Data da revisão atual |
| `{Nome do projeto}`, `{Numero do projeto}`, `{Cliente}` | Informações do projeto |
| `{<qualquer parâmetro da folha>}` | Pelo nome exato no modelo, por exemplo `{CA_Disciplina}` |

Caracteres proibidos no Windows (`\ / : * ? " < > |`) viram `_`. Nomes repetidos ganham `(2)`, `(3)`.

## Opções

| Opção | Efeito |
|---|---|
| Juntar em um único PDF por projeto | Um PDF com as folhas de cada projeto (a API do Revit não junta projetos diferentes num só PDF) |
| Separar o PDF combinado por | Um PDF para cada valor do parâmetro escolhido (ex.: CA_Disciplina); folhas sem valor vão para "Sem grupo" |
| Ordenar por | Ordem da fila e das páginas do PDF combinado (ordem natural: A-2 antes de A-10) |
| Cor | Colorido, tons de cinza ou preto e branco |
| Ocultar limites de recorte... | Oculta limites de recorte, planos de referência, caixas de escopo e tags de vista sem referência |
| Configuração (DWG) | Uma das configurações de exportação DWG salvas no modelo |
| Vistas mescladas | Um DWG por folha, sem arquivos de referência separados para cada vista |

O tamanho do papel do PDF segue o tamanho de cada folha.

Durante a leitura e a exportação aparece a tela de carregamento do Syncro com a etapa ("Exportando 3 de 20") e o arquivo atual.

Enquanto exporta, o Syncro responde sozinho aos diálogos conhecidos do Revit que parariam o lote (por exemplo, folha com vista em modo temporário de ocultar/isolar: o Syncro desliga o modo temporário e exporta a vista como ela está documentada) e descarta avisos. Diálogos que ele não conhece continuam aparecendo e ficam registrados no log de uso. A fila de resultado informa quantos foram respondidos.

## Resultado

No fim abre a fila com um item por arquivo e a **Situação** (Gerado, ou Falha e o motivo). **Só falhas** filtra a lista, **Repetir falhas** exporta de novo só o que falhou (com as mesmas opções), **Salvar relatório** grava a fila em .xlsx e duplo clique abre o arquivo.

## Limitações conhecidas (v0.2.0)

- Sem perfis salvos de exportação (só o último padrão e a última pasta são lembrados).
- Sem DWF, IFC, NWC e imagem.

Referência de funcionamento: fluxo do ProSheets (DiRoots). Implementação própria com a Revit API.
