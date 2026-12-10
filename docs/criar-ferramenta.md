# Criar uma ferramenta nova (C#)

Uma ferramenta é uma classe. Não é preciso registrar em lugar nenhum: o Syncro encontra sozinho toda classe que herda de `ComandoSyncro`.

## 1. Criar o arquivo

`src/Syncro/Comandos/RenomearVistasComando.cs` (verbo + objeto + `Comando`):

```csharp
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>Renomeia vistas conforme o padrão Cadari.</summary>
    [Transaction(TransactionMode.Manual)]
    public class RenomearVistasComando : ComandoSyncro
    {
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "renomear-vistas",          // nunca mude depois de publicado: é a chave do log
            Nome = "Renomear vistas",
            Versao = "0.1.0",
            Autor = "Seu Nome",
            Descricao = "Renomeia as vistas selecionadas conforme o padrão Cadari.",
            Painel = "Documentação",
            VersoesRevit = "2022-2026",
            Icone = "renomear",              // Recursos/Icones/renomear_16.png e renomear_32.png
            ProcedimentoInterno = "",        // link do PI; vira a ajuda F1 do botão
        };

        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var doc = dados.Application.ActiveUIDocument.Document;
            if (JaAberta()) return ResultadoComando.Cancelado("Janela já aberta");
            var janela = new RenomearVistasJanela(doc);   // herda de JanelaSyncro
            return AbrirSemTravar(janela, doc, dados.Application.MainWindowHandle,
                () => ResultadoComando.Sucesso($"{janela.Alteracoes} vista(s) renomeada(s)"));
        }

        // Na janela, todo botão que lê ou altera o modelo usa NoRevit e TransacaoSyncro:
        // private void Renomear_Click(object sender, RoutedEventArgs e)
        // {
        //     NoRevit(() =>
        //     {
        //         using (var t = new TransacaoSyncro(_doc, "Syncro: Renomear vistas"))
        //         {
        //             t.Start();
        //             // ...
        //             t.Commit();
        //         }
        //     });
        // }
    }
}
```

## Janela em HTML (padrão para ferramentas novas)

Desde a v0.13.0 (decisão 0005), o conteúdo das janelas novas é uma página HTML. Exemplo completo: Preencher hierarquia.

1. Página em `src/Syncro/Web/ferramentas/<id>.html` e `<id>.js`. No `<head>`: `<link rel="stylesheet" href="/base/syncro.css">` e `<script src="/base/syncro.js"></script>`. Use as classes da base: `main.conteudo`, `.cartao`, `h2.topico` (título de seção), `label.campo`, `.seletor > select`, `.botao.primario`, `.botao`, `.botao.fantasma`, `table.tabela`, `.lista > .item`, `.alerta`, `.barra-acoes`. Cores só pelas variáveis do CSS (`var(--ink)`, `var(--primario)`...), nunca a cor direta: assim a página funciona nos três temas.
2. Na página, `Syncro.chamar("metodo", dados)` chama o C# e devolve uma Promise; `Syncro.el(...)` cria elementos (não use `innerHTML` com dados do modelo ou da planilha); `Syncro.aviso(texto, erro)` mostra um aviso.
3. Janela em `src/Syncro/Interface/<Assunto>/<Nome>Janela.cs`:

```csharp
public sealed class RenomearVistasJanela : JanelaHtml
{
    public RenomearVistasJanela(Document doc) : base("ferramentas/renomear-vistas.html")
    {
        Title = "Renomear vistas";
        Width = 900; Height = 700;
        RegistrarNoRevit("listar", _ => ColetorVistas.Listar(doc));            // usa a API do Revit
        RegistrarNoRevit("renomear", dados => Renomear(doc, JsonSimples.Textos(dados, "ids")));
        Registrar("previa", dados => PadraoNome.Aplicar(...));                  // só regra, sem API
    }
}
```

4. O comando abre com `AbrirSemTravar(janela, ...)`, igual às janelas WPF. O que os métodos devolvem (objetos, listas, dicionários) chega na página como JSON.
5. Arquivos novos em `Web/` entram sozinhos na DLL (`.html`, `.css`, `.js`, `.svg`, `.png`).

## 2. Regras

- Toda alteração no modelo dentro de `TransacaoSyncro` (descarta avisos em lote) com nome começando por `Syncro:` (aparece no Desfazer).
- Janela de ferramenta abre por `AbrirSemTravar` e toda chamada à API da janela fica dentro de `NoRevit(...)` (decisão 0004). Ferramenta sem janela pode continuar só no `Executar`.
- Leitura e escrita no modelo em `Revit/`; regras testáveis em `Syncro.Nucleo`; janelas em `Interface/`.
- Erro esperado: `return ResultadoComando.Erro("mensagem curta")` ou `TaskDialog`. Erro inesperado: deixe a exceção subir, o `ComandoSyncro` registra e mostra.
- Pessoa desistiu: `return ResultadoComando.Cancelado()`.
- Ícone: dois PNG, 16x16 e 32x32, fundo transparente, cores da marca (`#10475C` e `#BCA985`). Sem ícone, entra o símbolo do Syncro.

## 3. Documentar

- Página em `docs/ferramentas/<id>.md` (o que faz, passo a passo, limitações).
- Linha na tabela de funcionalidades do `README.md`.
- Linha no `design/inventario-ferramentas.md` com estado `no Syncro`.
- Entrada no `CHANGELOG.md`.

## Aba da ferramenta

Sem `Aba` no manifesto, o botão vai para a aba **Syncro**. Para uma aba de disciplina, use `Aba = "Sy-BIM"` (ou Sy-HID, Sy-PCI...): o botão só aparece para quem vê aquela aba (decisão [0007](../design/decisoes/0007-abas-por-disciplina-e-rotinas-dynamo.md)).

## Rotinas Dynamo

Não precisam de código: entram no catálogo `rotinas\rotinas.json` da publicação (formato em [distribuicao.md](distribuicao.md#catálogo-de-rotinas-dynamo)) e ganham botão na aba Sy-* da disciplina. Cada pessoa também pode pôr as suas na aba Personalização (**Personalização de Rotinas**).

Os botões de rotina usam as classes `RotinaSlotNNN` de `src\Syncro\Infra\Rotinas\SlotsRotina.cs` (300). Para mudar a quantidade: `powershell -ExecutionPolicy Bypass -File scripts\gerar-slots.ps1 -Quantidade 400`.

## Ferramentas em Python

Ainda não suportadas: entram na Fase 3 (decisão [0001](../design/decisoes/0001-arquitetura-nucleo-csharp.md)). Até lá, continuam no pyRevit.
