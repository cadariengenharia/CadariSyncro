using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface.Folhas;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>Transforma uma aba de planilha do Excel em tabela numa vista de desenho.</summary>
    [Transaction(TransactionMode.Manual)]
    public class TabelaExcelComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "tabela-excel",
            Nome = "Tabela do Excel",
            Versao = "0.2.0",
            Autor = "Henrique Viana",
            Descricao = "Desenha uma aba de planilha do Excel como tabela numa vista de desenho vinculada à planilha: atualiza só os dados, recria ou atualiza sozinho ao abrir o projeto.",
            Painel = "Documentação",
            VersoesRevit = "2022-2026",
            Icone = "tabela",
        };

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var uidoc = dados.Application.ActiveUIDocument;
            if (uidoc == null || uidoc.Document.IsFamilyDocument)
            {
                Mensagem.Mostrar(null, "Abra um projeto", "Esta ferramenta trabalha em projetos (não em famílias).");
                return ResultadoComando.Cancelado("Sem projeto");
            }
            if (JaAberta()) return ResultadoComando.Cancelado("Janela já aberta");
            var janela = new TabelaExcelJanela(uidoc.Document);
            return AbrirSemTravar(janela, uidoc.Document, dados.Application.MainWindowHandle, () =>
                janela.VistaGerada == null ? ResultadoComando.Cancelado("Nenhuma tabela gerada")
                    : ResultadoComando.Sucesso($"Tabela gerada ou atualizada: {(janela.VistaGerada.IsValidObject ? janela.VistaGerada.Name : "")}"));
        }
    }
}
