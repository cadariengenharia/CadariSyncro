using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface.Parametros;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>Edita em lote o valor de um parâmetro em vários elementos.</summary>
    [Transaction(TransactionMode.Manual)]
    public class EditarValoresComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "editar-valores",
            Nome = "Editar valores",
            Versao = "0.4.0",
            Autor = "Henrique Viana",
            Descricao = "Altera o valor de um parâmetro em vários elementos de uma vez (definir, substituir, prefixo, sufixo, combinar, numerar, limpar), com filtro pelo valor atual e seleção no Revit. No editor de família, altera o valor em vários tipos da família.",
            Painel = "Dados",
            VersoesRevit = "2022-2026",
            Icone = "valores",
        };

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var uidoc = dados.Application.ActiveUIDocument;
            if (uidoc == null)
            {
                Mensagem.Mostrar(null, "Abra um projeto", "Abra um projeto ou uma família para editar valores.");
                return ResultadoComando.Cancelado("Sem documento");
            }
            if (JaAberta()) return ResultadoComando.Cancelado("Janela já aberta");
            var janela = new EditarValoresJanela(uidoc);
            return AbrirSemTravar(janela, uidoc.Document, dados.Application.MainWindowHandle, () =>
                janela.Alterados > 0 || janela.Selecionados > 0
                    ? ResultadoComando.Sucesso($"{janela.Alterados} valor(es) alterado(s)" + (janela.Selecionados > 0 ? $", {janela.Selecionados} selecionado(s)" : ""))
                    : ResultadoComando.Cancelado("Nada alterado"));
        }
    }
}
