# 0001. Arquitetura: núcleo próprio em C#, com ferramentas em C#, Python e Dynamo

**Data:** 2026-11-09
**Situação:** aceita

## Contexto

O Syncro vai ser o plugin geral da Cadari no Revit. Ele precisa juntar, num lugar só:

- ferramentas novas em C# (mais robustas, com janelas WPF);
- scripts Python já existentes e futuros (o papel que hoje é do pyRevit e do RevitPythonShell);
- rotinas Dynamo desenvolvidas ao longo dos anos;
- programas externos (Lista de Material, Vizzo e outros);
- integração com o RevitMCP.

Requisitos que pesam na decisão:

1. **Log de toda execução** (quem, quando, qual ferramenta, versão, deu certo ou não), no formato que a Cadari definir, com destino centralizado combinado com o TI.
2. **Adicionar automações com facilidade**, sem mexer no núcleo a cada ferramenta nova.
3. **Sobreviver a longo prazo**, com manutenção por poucas pessoas.
4. Revit 2022 a 2026 (2022 a 2024 rodam em .NET Framework 4.8; 2025 e 2026 em .NET 8).

Opções avaliadas:

| Opção | A favor | Contra |
|---|---|---|
| A. Extensão do pyRevit | Aba, botões, Python e Dynamo prontos; telemetria nativa | Depende de um produto de terceiros instalado e atualizado em cada máquina; telemetria no formato do pyRevit; janelas complexas em Python são frágeis; C# fica de fora ou vira gambiarra |
| B. Add-in próprio em C# | Controle total da aba, do log, da instalação e das janelas | Precisa construir o executor de Python e de Dynamo |
| C. Começar no pyRevit e migrar depois | Entrega rápida | Duas migrações (ferramentas e log); a dívida cresce justamente na fase em que mais ferramentas entram |

## Decisão

**Opção B: o Syncro é um add-in próprio em C#, que hospeda ferramentas de vários tipos.**

O núcleo (aba, catálogo, log, configuração) é C#. Cada ferramenta declara seu **tipo** no manifesto (ver decisão 0002):

| Tipo | Como roda | Quando entra |
|---|---|---|
| `csharp` | Classe `IExternalCommand` dentro do Syncro, herdando de `ComandoSyncro` | Fase 1 (já existe) |
| `python` | Script `.py` executado por um motor IronPython embutido no Syncro (o mesmo princípio do RevitPythonShell), com `doc`, `uidoc` e `app` disponíveis. Inclui um console interativo, que substitui o RevitPythonShell | Fase 3 |
| `dynamo` | Arquivo `.dyn` executado pelo Dynamo do próprio Revit, em modo automático | Fase 3 |
| `externo` | Programa fora do Revit aberto pelo lançador do Syncro | Fase 4 |

Assim, C# e Python convivem: o que precisa ser robusto vai em C#; o que é rápido de escrever ou já existe em Python entra como script, **sem depender do pyRevit instalado**. Em todos os tipos a execução passa pelo mesmo invólucro de log.

O pyRevit pode continuar instalado nas máquinas durante a transição. Scripts dele podem ser trazidos para o Syncro como ferramentas `python` com pouca ou nenhuma alteração.

### Compilação para várias versões do Revit

Um único projeto `.csproj` compila para dois alvos:

| Alvo | Referência da API | Versões do Revit atendidas |
|---|---|---|
| `net48` | Revit 2022 | 2022, 2023, 2024 |
| `net8.0-windows` | Revit 2025 | 2025, 2026 |

O núcleo sem Revit (`Syncro.Nucleo`) é `netstandard2.0` e roda nos dois.

## Consequências

- A primeira entrega já tem log no formato da Cadari, sem depender de terceiros.
- O executor de Python e o de Dynamo são trabalho próprio (Fase 3). Até lá, scripts Python continuam no pyRevit.
- Toda mudança de API entre versões do Revit precisa ser compilada e testada nos dois alvos.
- A instalação é do próprio Syncro (`scripts\instalar.bat` agora; instalador e atualização automática na Fase 6).
