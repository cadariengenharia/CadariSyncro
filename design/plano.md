# Plano do Syncro

Roteiro por fases. Cada fase só começa quando a anterior está em uso por alguém.

| Fase | Entrega | Situação |
|---|---|---|
| 0. Fundação | Padrão de repositório aprovado, decisões 0001 e 0002, inventário de ferramentas | Em andamento (falta o inventário) |
| 1. MVP | Aba Syncro, log local, login, 3 temas, Exportar folhas (vários projetos), ferramentas de parâmetros, vistas e folhas, instalação manual no grupo piloto | Em andamento (v0.2.0) |
| 2. Telemetria e painel | Log centralizado (pasta definida com o TI), painel de uso por ferramenta, usuário e taxa de erro; contas e base de e-mails na rede/TI (login definitivo); assinatura digital do add-in | A fazer |
| 3. Python e Dynamo | Motor IronPython embutido e console (substitui RevitPythonShell); executor de `.dyn` (feito: decisão 0007, abas Sy-* e Personalização); migração dos Dynamos mais usados | Em andamento |
| 4. Ferramentas externas | Lançador para Lista de Material, Vizzo e outras, com o mesmo log | A fazer |
| 5. RevitMCP | Integração do RevitMCP com a base estável | A fazer |
| 6. Distribuição | Instalador, atualização centralizada, versão única | A fazer |
| Futuro | Módulo VRF: `IUpdater` para auxiliar a modelagem de sistemas VRF, com base na engenharia reversa do VRV | Ideia |

## Inventário de ferramentas

Preencher em [inventario-ferramentas.md](inventario-ferramentas.md). É ele que define a ordem da Fase 3.
