# Informações de projeto

Aba **Syncro**, painel **Documentação**. Preenche as Informações do projeto, os carimbos e as folhas a partir da planilha RELAÇÃO DE PROJETOS. Clicou, preencheu: sem janela nenhuma. Substitui a rotina Dynamo `MULTIDISCIPLINAR\PREENCHER INFORMAÇÕES DE PROJETO.dyn`.

| Entra | Sai |
|---|---|
| Número do projeto (Informações do projeto), ex.: `1486` | Informações do projeto preenchidas |
| CA_Disciplina (Informações do projeto) | Responsável técnico, CA_CREA/CA_CAU nos carimbos |
| Planilha RELAÇÃO DE PROJETOS, aba de mesmo nome | Logo do cliente (CA_Imagem), Aprovado por e Verificado por das folhas |

## Como usar

Clique em **Informações de projeto**. Pronto: não pergunta nada e não abre janela. Tudo é um único Desfazer (Ctrl+Z).

- A planilha é sempre `Z:\Publico\RELAÇÃO DE PROJETOS.xlsm` (o campo `PlanilhaRelacaoProjetos` do config.json troca, se um dia mudar de lugar).
- O projeto é achado pelo **Número do projeto** (Informações do projeto, só o número, sem `CA-`); o responsável, pela **CA_Disciplina**.
- Se algo impedir (sem número do projeto, projeto fora da planilha, planilha sem acesso), nada é alterado e o motivo fica no **Log de uso**, assim como a lista do que foi preenchido.
- Como em todas as ferramentas, sem conta conectada aparece a tela de login.

## O que é preenchido

A linha do projeto é a que tem `CA-` + Número do projeto na coluna B (linhas 8 a 2000). Todos os textos vão em maiúsculas.

| Parâmetro | Vem de |
|---|---|
| Nome do projeto | Coluna D |
| Nome do cliente | Coluna F |
| CA_Estado (e o parâmetro global CA_Estado, se existir) | Coluna AL |
| Endereço do projeto | `AM, AK - AL` (endereço, cidade - UF) |
| CA_Nº da RRT/ART | Coluna AJ (ART) nas disciplinas com ART; coluna AH (RRT) nas outras |
| CA_Cliente | Coluna BO (proprietário) |
| CA_CNPJ / CPF - Proprietário | Coluna BP |
| CA_Tensão | 127 V ou 220 V pela UF |
| CA_Responsável Técnico e CA_CAU/CREA | Responsável pela disciplina (abaixo) |
| CA_Imagem | Imagem do tipo de carimbo do logo do cliente |
| Aprovado por e Verificado por (todas as folhas) | Nome do responsável |

**Disciplinas com ART**: CA_Disciplina com CLIMATIZAÇÃO, PRESSURIZAÇÃO, SANITÁRIO, HIDRÁULICO, ESGOTO, DRENAGEM ou HIDROSSANITÁRIO. Nelas, o responsável é a engenheira mecânica (CREA) e os carimbos CA_Formato ficam com **CA_CREA** marcado e **CA_CAU** desmarcado. Nas outras, vale o responsável com CAU, RRT e o contrário nos carimbos. Os nomes e registros estão em `RegrasInformacoesProjeto` (Syncro.Nucleo).

**Logo**: para as incorporadoras cadastradas (Riva, Patrimar, Direcional/Abytá, Vale, Novolar, Emccamp, MRV, Mac Minas, Grupo Laguna), o Syncro procura entre os tipos de carimbo que não são da família CA_Formato um tipo com o nome da incorporadora; sem nenhum, usa a posição da incorporadora na lista desses tipos em ordem de nome (como a rotina fazia). O CA_Imagem desse tipo vai para as Informações do projeto.

## Diferenças em relação à rotina Dynamo

- Valor vazio na planilha não apaga o que já está no modelo.
- UF desconhecida não grava 0 V na tensão.
- O logo é procurado primeiro pelo nome do tipo de carimbo; a posição na lista é só a segunda opção.
- Lê a planilha direto (sem openpyxl nem Excel instalado) e não depende do idioma do Revit (Aprovado por/Approved By).
- Se o código aparecer mais de uma vez na planilha, vale a última linha, como antes.
