using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Nucleo.Configuracao;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>Mostra a versão do Syncro, as ferramentas carregadas e onde ficam log e configuração.</summary>
    [Transaction(TransactionMode.Manual)]
    public class SobreComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "sobre",
            Nome = "Sobre",
            Versao = "0.1.0",
            Autor = "Henrique Viana",
            Descricao = "Versão do Syncro, ferramentas instaladas e onde ficam o log e a configuração.",
            Painel = "Syncro",
            VersoesRevit = "2022-2026",
            Icone = "syncro",
        };

        /// <summary>Repositório do código do Syncro.</summary>
        public const string Repositorio = "https://github.com/cadariengenharia/CadariSyncro";

        /// <summary>O Sobre é um diálogo do Revit: a tela de carregamento ficaria por cima dele.</summary>
        protected override bool MostraCarregamento => false;

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var ferramentas = CatalogoFerramentas.Descobrir()
                .OrderBy(f => f.Manifesto.Painel).ThenBy(f => f.Manifesto.Nome)
                .Select(f => $"{f.Manifesto.Painel} · {f.Manifesto.Nome} {f.Manifesto.Versao}");

            var dialogo = new TaskDialog("Syncro")
            {
                MainInstruction = $"Syncro {Contexto.VersaoSyncro}",
                MainContent = "Plugin de automações da Cadari Engenharia.\n\n"
                              + $"Revit {Contexto.VersaoRevit}\n"
                              + $"Log: {ConfiguracaoSyncro.PastaLogLocal}\n"
                              + $"Configuração: {ConfiguracaoSyncro.CaminhoArquivo}\n"
                              + $"Código: {Repositorio}",
                ExpandedContent = "Ferramentas carregadas:\n" + string.Join("\n", ferramentas),
                FooterText = "Uso interno da Cadari Engenharia.",
                CommonButtons = TaskDialogCommonButtons.Close,
            };
            dialogo.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Abrir o repositório no GitHub", Repositorio);
            if (dialogo.Show() == TaskDialogResult.CommandLink1)
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Repositorio) { UseShellExecute = true }); }
                catch { /* sem navegador padrão */ }
            }
            return ResultadoComando.Sucesso();
        }
    }
}
