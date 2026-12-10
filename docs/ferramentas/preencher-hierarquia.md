# Preencher hierarquia

Aba **Sy-BIM**, painel **Família**. Grava a hierarquia BIM da Cadari (Ordem, Classificação, Especificação e Detalhe) na família aberta, junto com os parâmetros da especificação. Substitui a rotina Dynamo `PREENCHER HIERARQUIA BIM.dyn`.

| Entra | Sai |
|---|---|
| Família aberta no editor de famílias | Parâmetros `CA_` criados na família (tipo ou instância, pelo manual de revisão MEC) |
| Planilha `CA_Ordem-Hieraquica-BIM.xlsx` | Valores gravados como fórmula |
| Arquivo de parâmetros compartilhados configurado no Revit | Número OmniClass da família, pelo DECO |
| Conta do Syncro (nome completo) | `CA_Autor da Família` |

## Passo a passo

1. No Revit, abra a família (**Editar família**) e clique em **Preencher hierarquia** na aba Syncro.
2. Na primeira vez, clique em **Escolher planilha** e selecione `CA_Ordem-Hieraquica-BIM.xlsx` (hoje em `Z:\Biblioteca\Revit\03-Biblioteca\04-MEC\00-PLANILHAS`). O Syncro guarda a escolha.
3. Escolha **Ordem**, **Classificação**, **Especificação** e **Detalhe**. Cada lista mostra só o que combina com a anterior e escolhe sozinha quando só há uma opção. Se a família já tem hierarquia, a janela abre com ela selecionada.
   - A rolagem do mouse sobre a lista troca o item; digitar as primeiras letras busca sem considerar acento.
4. Confira:
   - **Valores na família**: o valor atual de cada parâmetro e o novo. Linhas destacadas são as que vão mudar.
   - **Parâmetros**: os parâmetros marcados para a especificação na aba de padronização. Desmarque os que não quiser criar.
5. Clique em **Preencher família** (ou Ctrl+Enter). A coluna **Situação** mostra o que aconteceu com cada parâmetro. Tudo fica num só Desfazer: "Syncro: Preencher hierarquia".

A janela não trava o Revit: dá para conferir a família e preencher de novo com outra escolha.

## O que é gravado

| Parâmetro | Valor | Grupo |
|---|---|---|
| `CA_Código`, `CA_Ordem`, `CA_Classificação`, `CA_Especificação`, `CA_Detalhe`, `CA_Tag`, `CA_Unid.`, `CA_Dígito` | colunas de mesmo nome da planilha | Dados |
| `CA_Data de Revisão` | data do dia (dd/mm/aaaa) | Dados |
| `CA_Quantitativo` | 1 para `unid.`, `pç.` e `conj.`; nas outras unidades (m, kg, m²) fica como está | Dados |
| `CA_Descrição` | criado, sem valor | Dados |
| `CA_Autor da Família` | nome completo de quem está no Syncro | Dados |
| Número OmniClass (parâmetro da família) | pelo `CA_Código` do DECO (tabela abaixo) | Família |
| Parâmetros da especificação | criados sem valor | conforme a tabela de grupos (`FormulasHierarquia.Grupos`); quem não está lá vai para Construção |

- Os valores entram como **fórmula** (como na rotina Dynamo): texto entre aspas, número como está.
- **Ventilador axial**: escolher "VENTILADOR DE INSUFLAMENTO AXIAL" ou "VENTILADOR DE EXAUSTÃO AXIAL" prepara a família para os dois. O parâmetro Sim/Não `CA_Exaustor` é criado e os valores que mudam (código, detalhe, tag, dígito) viram `if(CA_Exaustor, exaustão, insuflamento)`.
- **Gabinete**: "GABINETE DE INSUFLAMENTO" e "GABINETE DE EXAUSTÃO" funcionam igual ao ventilador axial (manual MEC R01, seção 6.4).
- Parâmetro que já existe na família não é recriado; só recebe a fórmula.

### Instância ou tipo

Padrão do manual de revisão MEC (R01, seção 6.3), aplicado ao criar e também aos parâmetros do DECO que já existem:

| Parâmetro | Fica |
|---|---|
| `CA_Autor da Família` e `CA_Empresa` | sempre instância |
| Hierarquia DECO (`CA_Código` a `CA_Descrição`, inclusive `CA_Data de Revisão` e `CA_Quantitativo`) | tipo |
| Hierarquia DECO quando o item tem par por `CA_Exaustor` (ventilador axial, gabinete) | instância, junto com o `CA_Exaustor` (fórmula de tipo não pode usar parâmetro de instância) |
| Parâmetros da especificação | nascem de tipo; os que já existem ficam como estão |

A coluna **Inst./Tipo** da prévia mostra como cada parâmetro vai ficar e a troca, quando houver (ex.: "Instância → Tipo"). Se o Revit recusar a troca (por exemplo, porque outra fórmula de tipo usa o parâmetro), a Situação avisa e o parâmetro continua como estava.

### Autor da família

`CA_Autor da Família` recebe o nome completo da conta do Syncro (ou da lista da equipe, se `ArquivoEquipe` estiver configurado). Na primeira vez a ferramenta pede para conferir o nome; ele fica salvo na conta e pode ser trocado em **Conta > Editar nome completo**. A sigla (iniciais, ex.: Henrique Viana Lima de Oliveira = HVLO) vai para o log de uso.

### OmniClass

A planilha DECO não tem coluna de OmniClass. O Syncro liga cada `CA_Código` ao item mais próximo da Tabela 23 que vem com o Revit (`OmniClassTaxonomy.txt`), em `Syncro.Nucleo/Hierarquia/OmniClassDeco.cs`. Códigos novos caem na regra por prefixo. Se a planilha ganhar uma coluna `OmniClass` (e, opcional, `OmniClass Título`), ela vale mais que a tabela.

| DECO | OmniClass |
|---|---|
| Torre de resfriamento | 23.75.10.37.11 Mechanical-Draft Cooling Towers |
| Chiller | 23.75.10.24.21.21 Packaged Water Chillers |
| Bombas de água gelada e condensada | 23.65.55.11 Supply Pumps and Compressors |
| Fancoil e evaporadoras hidrônicas | 23.75.70.17.27 Fan Coil Units |
| Unidades condensadoras (VRF, mini-VRF, multi-split, split) | 23.75.10.24.21.11 Refrigerant Condensing Units |
| Unidades evaporadoras de expansão direta | 23.75.10.24.21.27.27 Split System Air Conditioning Units |
| Motoventiladores (MVP, MVI, MVE) | 23.75.35.17.27 Centrifugal Fans |
| Gabinetes | 23.75.35.17.11 Fans for Air Ductwork |
| Ventiladores axiais | 23.75.35.17.24 Axial Fans |
| Exaustor de banheiro | 23.75.35.21.21 Power Ventilators |
| Cortina de ar | 23.75.35.17.21 Air Curtains |
| Dutos metálicos / flexível / PVC e MPU | 23.75.70.14.31 / 23.75.70.14.24 / 23.75.70.14 |
| Conexões de duto e junta flexível | 23.75.70.14.14 Couplings for Air Ductwork |
| Rede frigorígena (tubos, refnet, header, isolamento) | 23.75.10.24.21.31 Cooling/Freeze Plant Accessories |
| Válvulas | 23.65.55.14.x (bloqueio, controle, retenção, purga) |
| Filtros | 23.75.50.17.11 Air Filters |
| Grelhas e difusores | 23.75.70.21.27.11 Diffusers, Registers, and Grilles |
| Venezianas | 23.75.70.21.27.17 Intake and Relief Ventilators |
| Registros e damper gravitacional | 23.75.70.11.14.14 Dampers for Air Ductwork |
| Regulador de vazão | 23.75.70.21.24.11 Constant Volume Air Terminal Units |
| Damper corta-fogo | 23.75.70.11.14.17 Fire Shutters for Air Ductwork |

## Planilha

O Syncro procura as abas pelo cabeçalho, não pelo nome:

- **Hierarquia**: a aba com as colunas `CA_Ordem`, `CA_Classificação`, `CA_Especificação` e `CA_Detalhe` (e `CA_Código`, `CA_Tag`, `CA_Unid.`, `CA_Dígito`). Linhas sem um dos quatro níveis são ignoradas, com aviso.
- **Parâmetros**: a aba cuja primeira coluna se chama `NAME`. Cada coluna seguinte é uma especificação; um X marca o parâmetro. A coluna `DATA` (tipo) só aparece na tela.

A planilha pode estar aberta no Excel. O Syncro relê quando o arquivo muda ou com **Recarregar**.

## Mensagens comuns

| Situação | O que fazer |
|---|---|
| Não está no arquivo de compartilhados | O parâmetro não existe no arquivo de parâmetros compartilhados configurado no Revit (Gerenciar > Parâmetros compartilhados). Use o arquivo da Cadari ou crie pelo **Gerenciar parâmetros**. |
| O parâmetro não é Texto e o valor não é número | O parâmetro já existe na família com outro tipo. Corrija o tipo e preencha de novo. |
| Fórmula recusada | O Revit não aceitou a fórmula (ex.: parâmetro de tipo com fórmula que usa um de instância). A mensagem do Revit vem junto. |

## Diferenças em relação à rotina Dynamo

- Uma janela só, em vez de quatro em sequência; dá para voltar e trocar qualquer nível.
- Lê as abas originais da planilha (não depende da aba auxiliar `CA_DADOS`).
- Mostra o que já está na família e o que vai mudar antes de gravar, e o resultado de cada parâmetro depois.
- Escolha dos parâmetros da especificação que serão criados.
- No caso do ventilador, o `CA_Quantitativo` passa a usar a unidade (a rotina olhava a coluna da tag por engano) e o `CA_Exaustor` é criado junto.
- A tabela de grupos tem os nomes conferidos com a planilha (`CA_Dimensões` e `CA_Características Elétricas do equipamento` estavam escritos diferente e iam para Construção).

## Limitações

- Só no editor de famílias.
- Motoventiladores (MVP, MVI, MVE) ainda não têm par: o manual R01 deixa a regra de pressurização em aberto (seção 11).
