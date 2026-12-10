using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface.Parametros;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>Parâmetros de projeto e compartilhados: listar, remover, adicionar e criar pela planilha.</summary>
    [Transaction(TransactionMode.Manual)]
    public class GerenciarParametrosComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "gerenciar-parametros",
            Nome = "Gerenciar parâmetros",
            Versao = "0.5.0",
            Autor = "Henrique Viana",
            Descricao = "Gerencia os parâmetros do projeto ou da família numa grade só: cria, edita, duplica e apaga, com filtros, importação e exportação pelo Excel e pelo arquivo de compartilhados, e leva parâmetros para famílias do projeto ou arquivos .rfa.",
            Painel = "Dados",
            VersoesRevit = "2022-2026",
            Icone = "parametros",
        };

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var doc = dados.Application.ActiveUIDocument?.Document;
            if (doc == null)
            {
                Mensagem.Mostrar(null, "Abra um projeto ou família", "Esta ferramenta trabalha no documento ativo (projeto ou família).");
                return ResultadoComando.Cancelado("Sem documento");
            }
            if (JaAberta()) return ResultadoComando.Cancelado("Janela já aberta");
            var janela = new GerenciarParametrosJanela(doc);
            return AbrirSemTravar(janela, doc, dados.Application.MainWindowHandle, () =>
                ResultadoComando.Sucesso($"{janela.Alteracoes} alteração(ões)"));
        }
    }
}
