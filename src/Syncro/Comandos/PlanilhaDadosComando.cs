using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface.Parametros;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>Exporta parâmetros dos elementos para Excel e importa as alterações de volta.</summary>
    [Transaction(TransactionMode.Manual)]
    public class PlanilhaDadosComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "planilha-dados",
            Nome = "Planilha de dados",
            Versao = "0.2.0",
            Autor = "Henrique Viana",
            Descricao = "Leva parâmetros dos elementos para uma planilha do Excel (uma aba por categoria) e traz de volta o que foi editado.",
            Painel = "Dados",
            VersoesRevit = "2022-2026",
            Icone = "planilha",
        };

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var uidoc = dados.Application.ActiveUIDocument;
            var doc = uidoc?.Document;
            if (doc == null || doc.IsFamilyDocument)
            {
                Mensagem.Mostrar(null, "Abra um projeto", "Esta ferramenta trabalha em projetos (não em famílias).");
                return ResultadoComando.Cancelado("Sem projeto");
            }
            if (JaAberta()) return ResultadoComando.Cancelado("Janela já aberta");
            var janela = new PlanilhaDadosJanela(uidoc);
            return AbrirSemTravar(janela, doc, dados.Application.MainWindowHandle, () =>
                janela.Resumo == null ? ResultadoComando.Cancelado("Nada feito") : ResultadoComando.Sucesso(janela.Resumo));
        }
    }
}
