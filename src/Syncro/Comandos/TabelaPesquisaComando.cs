using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface.TabelaPesquisa;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>
    /// Adicionar Lookup Table (Id tabela-pesquisa, aba Sy-BIM): adiciona uma tabela de pesquisa (lookup table) CSV à família aberta: importa, cria os tipos, grava a chave
    /// e as fórmulas size_lookup. Substitui a rotina Dynamo ADD LOOKUP TABLE.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class TabelaPesquisaComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "tabela-pesquisa",
            Nome = "Adicionar Lookup Table",
            Versao = "0.1.0",
            Autor = "Henrique Viana",
            Descricao = "Carrega um CSV de tabela de pesquisa na família, cria os tipos, grava a chave em cada um e as fórmulas size_lookup nos parâmetros, com prévia antes de aplicar.",
            Aba = "Sy-BIM",
            Painel = "Família",
            VersoesRevit = "2022-2026",
            Icone = "tabela_pesquisa",
        };

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var uidoc = dados.Application.ActiveUIDocument;
            if (uidoc == null || !uidoc.Document.IsFamilyDocument)
            {
                Mensagem.Mostrar(null, "Abra uma família", "O Adicionar Lookup Table trabalha no editor de famílias: abra a família (Editar família) e clique no botão de novo.");
                return ResultadoComando.Cancelado("Fora do editor de famílias");
            }
            if (JaAberta()) return ResultadoComando.Cancelado("Janela já aberta");

            var janela = new TabelaPesquisaJanela(uidoc.Document);
            return AbrirSemTravar(janela, uidoc.Document, dados.Application.MainWindowHandle, () =>
                janela.Adicionadas > 0
                    ? ResultadoComando.Sucesso($"{janela.Adicionadas} tabela(s) adicionada(s)")
                    : ResultadoComando.Cancelado("Fechou sem adicionar"));
        }
    }
}
