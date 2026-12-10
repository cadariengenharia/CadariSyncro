using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface.Hierarquia;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>
    /// Preenche a hierarquia BIM (Ordem, Classificação, Especificação, Detalhe) na família aberta, a partir da
    /// planilha CA_Ordem-Hieraquica-BIM.xlsx. Substitui a rotina Dynamo PREENCHER HIERARQUIA BIM.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class PreencherHierarquiaComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "preencher-hierarquia",
            Nome = "Preencher hierarquia",
            Versao = "0.1.0",
            Autor = "Henrique Viana",
            Descricao = "Escolhe Ordem, Classificação, Especificação e Detalhe da hierarquia BIM numa janela só e grava na família os parâmetros CA_ e os da especificação, como fórmula.",
            Aba = "Sy-BIM",
            Painel = "Família",
            VersoesRevit = "2022-2026",
            Icone = "hierarquia",
        };

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var uidoc = dados.Application.ActiveUIDocument;
            if (uidoc == null || !uidoc.Document.IsFamilyDocument)
            {
                Mensagem.Mostrar(null, "Abra uma família", "O Preencher hierarquia trabalha no editor de famílias: abra a família (Editar família) e clique no botão de novo.");
                return ResultadoComando.Cancelado("Fora do editor de famílias");
            }
            if (JaAberta()) return ResultadoComando.Cancelado("Janela já aberta");

            var janela = new PreencherHierarquiaJanela(uidoc.Document);
            return AbrirSemTravar(janela, uidoc.Document, dados.Application.MainWindowHandle, () =>
                janela.Preenchimentos > 0
                    ? ResultadoComando.Sucesso($"{janela.Preenchimentos} preenchimento(s), {janela.Criados} parâmetro(s) criado(s)")
                    : ResultadoComando.Cancelado("Fechou sem preencher"));
        }
    }
}
