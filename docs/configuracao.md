# Configuração

O Syncro lê `%AppData%\Cadari\Syncro\config.json` ao abrir o Revit. Se o arquivo não existir ou estiver com erro, valem os padrões. O repositório leva só o [config.example.json](../config.example.json).

| Campo | O que faz | Padrão |
|---|---|---|
| `PastaLogCentral` | Pasta onde o log também é gravado (Fase 2, definida com o TI). Vazio: só log local | vazio |
| `ArquivoEmailsCadari` | Arquivo texto com os e-mails cadastrados da Cadari, um por linha. Só esses e-mails criam conta. Vazio ou inexistente: modo provisório, vale qualquer e-mail `@cadariengenharia.com.br` | vazio |
| `ArquivoUsuarios` | Arquivo das contas do Syncro. Apontar para a rede para a conta valer em todas as máquinas | `%AppData%\Cadari\Syncro\usuarios.json` |
| `ArquivoEquipe` | Lista da equipe (nome completo e sigla: CA_Autor da Família e log). Vazio: a lista cifrada da publicação (`dados\equipe.dat`, ver [distribuicao.md](distribuicao.md)). Arquivo `.dat` = cifrado; outro = CSV com `Email`, `Nome completo` e `Sigla` (útil em desenvolvimento). Sem lista ou sem a pessoa nela: vale o nome da conta do Syncro | lista da publicação |
| `PastaPerfisRede` | Pasta da rede com perfis compartilhados pela equipe (só leitura no Syncro; para publicar um perfil, copie o .json de `perfis\<ferramenta>` para lá) | vazio |
| `PlanilhaRelacaoProjetos` | Planilha RELAÇÃO DE PROJETOS (.xlsm) do **Informações de projeto**. Vazio: `Z:\Publico\RELAÇÃO DE PROJETOS.xlsm` | vazio |
| `PastaRotinas` | Pasta do catálogo de rotinas Dynamo da equipe (com o `rotinas.json`). Vazio: a pasta `rotinas` da publicação | vazio |
| `MostrarSyBim` | Mostra a aba Sy-BIM mesmo sem ser da equipe BIM (ligado na **Personalização de Rotinas**) | `false` |
| `DisciplinasSalvas` | Disciplinas da última pessoa conectada (ex.: `MEC/BIM`), para montar as abas ao abrir o Revit sem ler a rede | vazio |
| `Tema` | Tema das janelas: `Claro` (Branco), `Escuro` (Preto) ou `Azul` | `Claro` |
| `PlanilhaHierarquiaBim` | Planilha da hierarquia BIM do **Preencher hierarquia** (hoje `Z:\Biblioteca\Revit\03-Biblioteca\04-MEC\00-PLANILHAS\CA_Ordem-Hieraquica-BIM.xlsx`). Vazio: a ferramenta pede na primeira vez | vazio |
| `UltimoEmail` | Último e-mail usado no login (só preenche a tela) | vazio |
| `PadraoNomeExportacao` | Último padrão de nome usado em **Exportar folhas** | `{Numero da folha} - {Nome da folha}` |
| `UltimaPastaExportacao` | Última pasta de destino usada em **Exportar folhas** | pasta do modelo |

`Tema`, `UltimoEmail`, `MostrarSyBim`, `DisciplinasSalvas`, `PlanilhaHierarquiaBim`, `PadraoNomeExportacao` e `UltimaPastaExportacao` são preenchidos sozinhos pelo Syncro.

Variável de ambiente (só para quem desenvolve): `SYNCRO_WEB` com o caminho de `src\Syncro\Web` faz as janelas HTML lerem as páginas do disco (ver [desenvolvimento.md](desenvolvimento.md)).

Outros arquivos na mesma pasta:

| Arquivo | Conteúdo |
|---|---|
| `sessao.json` | Sessão salva com "Manter conectado" (e-mail, nome, validade de 30 dias). Apagado em **Conta > Sair da conta** |
| `usuarios.json` | Contas (e-mail, nome, hash da senha). A senha nunca é gravada |
| `perfis\<ferramenta>\<nome>.json` | Perfis salvos pela pessoa |
| `rotinas-proprias.json` | Rotinas Dynamo da aba Personalização (nome, caminho do `.dyn`, ícone) |
| `rotinas-proprias\` | Cópias dos ícones escolhidos para as rotinas próprias |
| `logs\AAAA-MM_<usuario>.jsonl` | Log de uso |

Instalado pelo carregador, os campos vazios são completados pelo `config\config.padrao.json` da publicação.

Mudanças no `config.json` só valem depois de reabrir o Revit.
