# 0004. Janelas que não travam o Revit e avisos suprimidos em lote

**Data:** 2026-11-12
**Situação:** aceita

## Contexto

Até a v0.11.0, toda janela de ferramenta do Syncro era modal: enquanto estava aberta, o Revit ficava bloqueado (não dava para navegar no modelo, selecionar ou trocar de vista). Operações em lote (criar 50 folhas, renomear 200 vistas, importar planilha) podiam abrir uma caixa de aviso do Revit por elemento.

A análise da estrutura do DiRoots.One (só metadados, ver `design/referencia-diroots.md`) mostrou o padrão usado por add-ins maduros: janelas modeless que gravam no modelo por `ExternalEvent`, e supressão de avisos nas transações em lote.

## Decisão

1. **ExecutorRevit** (`Infra/ExecutorRevit.cs`): um único `ExternalEvent` do Syncro, criado no `OnStartup`, com uma fila de ações. A API do Revit só pode ser usada dentro de um comando ou de um ExternalEvent; as janelas sem travar põem suas ações nessa fila.
2. **JanelaSyncro.NoRevit(acao)**: toda ação de janela que lê ou altera o modelo passa por aqui. Em janela modal (ou já dentro de um comando/evento) roda na hora; em janela sem travar, vai para a fila. As ações rodam na thread principal do Revit, a mesma das janelas WPF, então podem atualizar a tela e abrir mensagens.
3. **ComandoSyncro.AbrirSemTravar(janela, doc, dono, aoFechar)**: abre a janela sem travar, registra a ferramenta (uma janela por ferramenta: clicar de novo no botão traz a janela para a frente) e adia o log de uso para quando a janela fechar, com o resultado final e o tempo total de uso.
4. **Fechamento com o projeto**: no `DocumentClosing`, as janelas que trabalham naquele documento são fechadas.
5. **TransacaoSyncro** (`Revit/TransacaoSyncro.cs`): substitui `Transaction` em todo o Syncro. Liga um `IFailuresPreprocessor` que descarta avisos (warnings); erros continuam com o tratamento padrão do Revit.

Continuam modais: login, Conta, mensagens, Montador de nome, fila de resultado da exportação e Sobre.

## Consequências

- O Revit fica livre enquanto as ferramentas estão abertas: dá para conferir o modelo, selecionar elementos e voltar à janela.
- Toda ferramenta nova deve: abrir pela `AbrirSemTravar`, chamar a API só dentro de `NoRevit(...)` e usar `TransacaoSyncro`.
- Uma ação na fila só roda quando o Revit está livre (sem outro comando ativo); se o usuário estiver no meio de um comando do Revit, a ação espera.
- O log de uma ferramenta agora tem a duração do uso da janela, não só da abertura.
