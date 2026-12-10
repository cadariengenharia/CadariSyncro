using System.Diagnostics;
using System.IO;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Nucleo.Configuracao;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>Abre a pasta do log de uso local no Explorer.</summary>
    [Transaction(TransactionMode.Manual)]
    public class AbrirLogComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "abrir-log",
            Nome = "Log de uso",
            Versao = "0.1.0",
            Autor = "Henrique Viana",
            Descricao = "Abre a pasta com o registro de uso das ferramentas do Syncro nesta máquina.",
            Painel = "Syncro",
            VersoesRevit = "2022-2026",
            Icone = "log",
        };

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var pasta = ConfiguracaoSyncro.PastaLogLocal;
            Directory.CreateDirectory(pasta);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + pasta + "\"") { UseShellExecute = true });
            return ResultadoComando.Sucesso();
        }
    }
}
