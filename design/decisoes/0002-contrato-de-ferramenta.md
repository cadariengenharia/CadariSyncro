# 0002. Contrato de ferramenta

**Data:** 2026-11-09
**Situação:** aceita

## Contexto

Adicionar automação nova tem que ser fácil e não pode quebrar o log. Toda ferramenta precisa ser descrita do mesmo jeito, para aparecer na aba, no log e no painel de uso.

## Decisão

Toda ferramenta do Syncro tem um **manifesto** com estes campos:

| Campo | Obrigatório | Exemplo |
|---|---|---|
| `Id` | Sim | `exportar-folhas` (minúsculas, sem acento, com hífen; nunca muda depois de publicado, porque é a chave do log) |
| `Nome` | Sim | `Exportar folhas` (texto do botão) |
| `Versao` | Sim | `1.0.0` |
| `Autor` | Sim | `Henrique Viana` |
| `Descricao` | Sim | Uma frase, aparece no tooltip |
| `Painel` | Sim | `Documentação` (painel da aba Syncro) |
| `Tipo` | Sim | `csharp`, `python`, `dynamo` ou `externo` (ver 0001) |
| `VersoesRevit` | Sim | `2022-2026` |
| `ProcedimentoInterno` | Não | Link ou caminho do Procedimento Interno |
| `Icone` | Não | Nome do ícone em `src/Syncro/Recursos/Icones` |

Toda execução passa por um **invólucro comum** (`ComandoSyncro` para C#; o executor de Python e de Dynamo vai usar o mesmo serviço de log). O invólucro registra:

| Campo do log | Conteúdo |
|---|---|
| `DataHora` | Início da execução (UTC, ISO 8601) |
| `DuracaoMs` | Tempo de execução |
| `Usuario`, `Maquina` | Usuário do Windows e nome do computador |
| `VersaoRevit`, `VersaoSyncro` | Versões em uso |
| `FerramentaId`, `FerramentaVersao` | Do manifesto |
| `Documento` | Nome do arquivo do Revit (sem o caminho) |
| `Resultado` | `Sucesso`, `Cancelado` ou `Erro` |
| `Mensagem`, `Detalhe` | Resumo do que aconteceu e, em erro, a pilha da exceção |
| `UsuarioSyncro` | E-mail da conta do Syncro conectada (desde a v0.2.0, decisão 0003) |

O log é uma linha JSON por execução (`.jsonl`), um arquivo por usuário por mês. Fica sempre em `%AppData%\Cadari\Syncro\logs` e, se `PastaLogCentral` estiver configurada, também na pasta central (Fase 2).

## Consequências

- Ferramenta nova em C# = uma classe herdando de `ComandoSyncro` + um manifesto. Nada mais muda no núcleo.
- O painel da Fase 2 lê os `.jsonl` diretamente, sem banco de dados.
- O caminho do arquivo do Revit não vai para o log, só o nome, para não expor estrutura de pastas de cliente. O tratamento dos dados de usuário ainda precisa ser alinhado com o TI (Fase 2).
