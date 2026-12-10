# Inventário de ferramentas

Lista de tudo que pode entrar no Syncro. Define a ordem de migração (mais usadas primeiro).

Valores aceitos:
- **Tipo:** `csharp`, `python`, `dynamo`, `externo`
- **Onde roda:** `Revit` ou `fora`
- **Estado:** `em uso`, `quebrado`, `obsoleto`, `no Syncro`
- **Uso:** `diário`, `semanal`, `mensal`, `raro`

| Nome | Tipo | Onde roda | Versões do Revit | Autor | Estado | Uso | Observação |
|---|---|---|---|---|---|---|---|
| Exportar folhas (PDF/DWG) | csharp | Revit | 2022-2026 | Henrique Viana | no Syncro | | Inspirada no fluxo do ProSheets (DiRoots) |
| Criar folhas | csharp | Revit | 2022-2026 | Henrique Viana | no Syncro | | Referência: SheetGen (DiRoots) |
| Gerenciar vistas | csharp | Revit | 2022-2026 | Henrique Viana | no Syncro | | Referência: ViewManager (DiRoots) |
| Tabela do Excel | csharp | Revit | 2022-2026 | Henrique Viana | no Syncro | | Referência: TableGen (DiRoots) |
| Gerenciar parâmetros | csharp | Revit | 2022-2026 | Henrique Viana | no Syncro | | Referência: ParaManager (DiRoots). Projeto, família e vários .rfa |
| Editar valores | csharp | Revit | 2022-2026 | Henrique Viana | no Syncro | | Referência: OneParameter (DiRoots) |
| Planilha de dados | csharp | Revit | 2022-2026 | Henrique Viana | no Syncro | | Referência: SheetLink (DiRoots) |
| Preencher hierarquia | csharp | Revit | 2022-2026 | Henrique Viana | no Syncro | | Substitui a rotina Dynamo PREENCHER HIERARQUIA BIM (Z:\Biblioteca\Revit\03-DYNAMO E MACROS\DESENVOLVIMENTO BIM). Janela em HTML |
| Adicionar Lookup Table | csharp | Revit | 2022-2026 | Henrique Viana | no Syncro | | Substitui a rotina Dynamo ADD LOOKUP TABLE (Z:\Biblioteca\Revit\03-DYNAMO E MACROS\DESENVOLVIMENTO BIM). Janela em HTML |
| Personalização de Rotinas | csharp | Revit | 2022-2026 | Henrique Viana | no Syncro | | Rotinas Dynamo próprias na aba Personalização (decisão 0007). Janela em HTML |
| Informações de projeto | csharp | Revit | 2022-2026 | Henrique Viana | no Syncro | | Substitui a rotina Dynamo PREENCHER INFORMAÇÕES DE PROJETO (Z:\Biblioteca\Revit\03-DYNAMO E MACROS\MULTIDISCIPLINAR). Sem janela |
| Lista de Material | externo | fora | | | em uso | | GeradorListaMaterial |
| Vizzo | externo | fora | | | em uso | | CadariVizzo |
| Formatador Clash Detective | externo | fora | | | em uso | | FormatadorClashDetective |
| RevitMCP | csharp | Revit | 2025 | | em uso | | Fase 5 |
| | | | | | | | |
