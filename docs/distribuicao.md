# Distribuição

Como o Syncro chega às máquinas e como se publica uma versão nova. Decisão em [0006](../design/decisoes/0006-distribuicao-carregador.md).

## Ideia

Cada máquina tem instalado só o **carregador** (`Syncro.Carregador.dll`), uma vez, pelo TI. Ao abrir o Revit, ele lê a versão publicada no servidor, copia para `%LocalAppData%\Cadari\Syncro\versoes\<versão>\` (se ainda não tiver) e carrega a cópia local. Publicar uma versão nova não exige mexer em máquina nenhuma: todos recebem na próxima abertura do Revit.

- Cada versão tem a sua pasta local, então publicar com o Revit aberto não trava nada.
- Sem rede, o carregador usa a última versão já copiada.
- O computador guarda as 3 versões mais novas.

## Pasta de publicação (servidor)

Fora da Biblioteca, numa pasta definida com o TI. Permissão: **leitura** para quem usa o Revit, **escrita** só para quem publica (desenvolvimento/TI). Quem pode escrever ali consegue rodar código no Revit de todos.

```
<publicação>\
├─ versoes\
│  ├─ atual.json              {"Versao": "0.14.0", ...}  gravado por último
│  ├─ 0.13.0\net48\           Revit 2022, 2023, 2024
│  ├─ 0.13.0\net8.0-windows\  Revit 2025, 2026
│  └─ 0.14.0\...
├─ instalador\                Instalar Syncro.bat, Desinstalar Syncro.bat, carregador (net48 e net8) e carregador.json
├─ config\config.padrao.json  opcional: caminhos da empresa (PlanilhaHierarquiaBim, PastaLogCentral...)
├─ dados\equipe.dat           lista da equipe cifrada
└─ rotinas\                   catálogo das rotinas Dynamo das abas Sy-* (decisão 0007)
   ├─ rotinas.json
   ├─ BIM\  HID\  PCI\         arquivos .dyn
   └─ icones\                 .png dos botões (opcional)
```

O `config.padrao.json` usa os mesmos campos do `config.json` ([configuracao.md](configuracao.md)) e só completa o que a pessoa não definiu.

## Publicar uma versão

1. Subir `<Version>` em `src\Syncro\Syncro.csproj` e escrever o CHANGELOG.
2. `scripts\publicar.bat "<publicação>"` (ou defina a variável `SYNCRO_PUBLICACAO`). Compila, copia os dois alvos para `versoes\<versão>`, atualiza o `instalador` e, por último, o `atual.json`.
3. Versão já publicada não é sobrescrita (use `--substituir` como segundo argumento só se ninguém a baixou).

Voltar para a versão anterior: `dotnet run --project src\Syncro.Publicador -- voltar --publicacao "<publicação>" --versao 0.13.0`.
Ver o que está publicado: `... -- situacao --publicacao "<publicação>"`.

## Instalar numa máquina (TI)

Com o Revit fechado, rodar `<publicação>\instalador\Instalar Syncro.bat` na conta da pessoa. Não precisa de administrador. Instala o carregador em todas as versões do Revit encontradas (2022 a 2026). `Desinstalar Syncro.bat` remove o carregador e as cópias locais.

Na primeira abertura, o Revit pergunta se confia no add-in (não assinado): escolher **Carregar sempre**. A pergunta é só sobre o carregador; versões novas do Syncro não perguntam de novo. Assinatura digital elimina a pergunta (Fase 2 do plano).

## Lista da equipe cifrada

Nome completo e sigla de cada pessoa (CA_Autor da Família e log de uso) sem deixar a lista aberta.

| Fonte (só TI) | Conteúdo |
|---|---|
| `Z:\Desenvolvimento\Dados\Chamados\entrada\nomes_equipe.csv` | Quem está ativo (sincronizado com o FlowUp). Entra e sai gente por ele |
| `Z:\Desenvolvimento\Dados\Chamados\entrada\nomes_completos_syncro.csv` | `Email;Nome completo;Sigla;Disciplina` (sigla vazia = iniciais). O `nomes_equipe.csv` é regravado pela sincronização só com Id, Name e Email, por isso o nome completo e a disciplina ficam neste complemento |

**Disciplina** (decisão 0007) decide quais abas Sy-* a pessoa vê: `BIM`, `HID`, `PCI`, `MEC` ou `ADI`; mais de uma separadas por barra (`MEC/BIM`). HID também vê a Sy-PCI. Sem disciplina: só as abas Syncro e Personalização. Quem estiver com o Revit aberto recebe as abas novas no próximo login.

Sempre que uma das duas mudar: `scripts\publicar-equipe.bat "<publicação>"`. Gera `dados\equipe.dat` só com quem está no `nomes_equipe.csv` **e** tem nome completo. Quem não entrar usa o nome da conta do Syncro (a ferramenta pede para confirmar na primeira vez).

Como é cifrado: cada pessoa é uma linha separada, cifrada (AES) com chave derivada do próprio e-mail (PBKDF2). O Syncro de cada máquina abre só a linha de quem está conectado; o arquivo não tem nome nem e-mail em claro. Limite: quem tem o arquivo e sabe um e-mail abre aquela linha. É proteção contra leitura casual e cópia da lista, não segredo forte.

## Catálogo de rotinas Dynamo

`rotinas\rotinas.json` lista as rotinas das abas Sy-* (por enquanto vazio: em estruturação). Exemplo:

```json
{ "Rotinas": [
  { "Id": "pci-links", "Nome": "Links+", "Disciplina": "PCI", "Painel": "Geral",
    "Arquivo": "PCI\\VINCULAR VÁRIAS LINKS DE UMA VEZ_script.dyn",
    "Descricao": "Vincula vários links de uma vez.", "Autor": "Heverton Cardoso", "VersoesRevit": "2022-2026" },
  { "Id": "pci-exibir", "Nome": "Exibir PCI", "Disciplina": "PCI", "Painel": "Setor de Hidráulica", "Pilha": "visibilidade",
    "Arquivo": "PCI\\EXIBE CATEGORIAS PCI_script.dyn", "Icone": "icones\\exibir_pci.png" }
] }
```

| Campo | Obrigatório | Observação |
|---|---|---|
| `Id` | Sim | Minúsculas, números e hífen. **Nunca muda**: é a chave do log e do atalho de teclado |
| `Nome` | Sim | Texto do botão |
| `Disciplina` | Sim | `BIM`, `HID`, `PCI`, `MEC` ou `ADI` (escolhe a aba) |
| `Painel` | Sim | Painel dentro da aba (mudar o painel também perde o atalho) |
| `Arquivo` | Sim | `.dyn`, relativo à pasta `rotinas` |
| `Pilha` | Não | Rotinas do mesmo painel com a mesma pilha ficam empilhadas (2 ou 3) |
| `Descricao`, `Autor`, `Versao` | Não | Dica do botão e log |
| `VersoesRevit` | Não | Ex.: `2025-2026` para rotinas salvas no Dynamo 3.x. Vazio: todas |
| `Icone` | Não | `.png`, relativo à pasta `rotinas` |

Itens inválidos ficam de fora (o motivo aparece na Personalização de Rotinas). Mudanças valem ao reabrir o Revit. Os pacotes de cada rotina não entram no catálogo: o Syncro lê do próprio `.dyn` e instala os que faltam.

## Desenvolvimento

`scripts\instalar.bat` continua instalando direto (sem carregador), para testar o build local. Os dois usam o mesmo `Syncro.addin` e o mesmo AddInId: instalar um substitui o outro.
