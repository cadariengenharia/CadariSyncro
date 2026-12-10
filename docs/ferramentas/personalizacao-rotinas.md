# Personalização de Rotinas

Aba **Syncro**, painel **Personalização** (o último). Põe rotinas Dynamo que você usa na aba **Personalização** do Revit, com nome, ícone e atalho de teclado. Só você vê essas rotinas; o padrão da equipe não muda. Decisão [0007](../../design/decisoes/0007-abas-por-disciplina-e-rotinas-dynamo.md).

| Entra | Sai |
|---|---|
| Arquivo `.dyn` (fica onde está) | Botão na aba Personalização |
| Nome e ícone (opcional) | `%AppData%\Cadari\Syncro\rotinas-proprias.json` e a cópia do ícone |

## Passo a passo

1. Clique em **Personalização de Rotinas**.
2. Em **Adicionar rotina**, clique em **Escolher .dyn**. O nome do botão vem do arquivo; mude se quiser.
3. Opcional: **Escolher ícone** (PNG, JPG, BMP ou ICO). Sem ícone, vale o padrão das rotinas.
4. Clique em **Adicionar à aba Personalização**. O botão aparece na hora.
5. Para um atalho de teclado, clique em **Definir atalhos** e procure pelo nome do botão na tela do Revit.

Antes de adicionar, a tela mostra em qual versão do Dynamo a rotina foi salva e os pacotes que ela usa.

## Mudar ou tirar uma rotina

- Na tela: **Renomear**, **Ícone**, **Padrão** (volta ao ícone padrão), **Pasta** (mostra o `.dyn` no Explorer) e **Remover**.
- No Revit: **Ctrl+clique** no botão da aba Personalização abre uma janelinha com as mesmas opções.
- Remover não apaga o `.dyn`. O botão some na hora e sai da aba de vez ao reabrir o Revit (o Revit não deixa apagar botão com ele aberto).

## Aba Sy-BIM

Quem não é da equipe BIM pode ligar a aba em **Abas > Mostrar a aba Sy-BIM**. Ela aparece na hora. Ao desligar, some quando o Revit for reaberto. Quem já é da equipe BIM (lista da equipe) vê a opção marcada e travada.

## Ao rodar uma rotina

1. O Syncro confere se o `.dyn` existe e em que versão do Dynamo foi salvo. Rotina do Dynamo 3.x não roda no Revit 2022 a 2024 (Dynamo 2.x): aparece uma mensagem.
2. Confere os pacotes. Os que faltam são baixados do repositório oficial do Dynamo, na versão feita para o Dynamo do Revit aberto, e instalados em `%AppData%\Dynamo\Dynamo Revit\<versão>\packages`.
3. Abre o Dynamo sem mostrar a tela dele e roda a rotina. Rotinas com janelas (Data-Shapes) mostram as janelas normalmente.

A primeira rotina da sessão demora mais (o Dynamo está iniciando). As próximas são rápidas.

## Limitações

- Não use **Ctrl** no atalho de teclado de uma rotina da Personalização: Ctrl+clique abre a edição.
- Se o arquivo `.dyn` mudar de lugar, o botão avisa que não o encontrou. Remova e adicione de novo.
- Pacote instalado com o Dynamo já aberto na sessão só é visto depois de reabrir o Revit (o Syncro avisa).
- O `.dyn` não guarda o caminho de arquivos externos (imagens, planilhas), então o Syncro não confere se eles existem.
- Uma rotina que já é padrão da equipe (mesmo arquivo) não pode ser adicionada de novo na Personalização.
