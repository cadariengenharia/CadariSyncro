using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface.Rotinas;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>
    /// Personalização de Rotinas (decisão 0007): a pessoa põe as rotinas Dynamo que usa na aba Personalização,
    /// com nome e ícone próprios, liga a aba Sy-BIM e define atalhos de teclado.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class PersonalizacaoRotinasComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "personalizacao-rotinas",
            Nome = "Personalização de Rotinas",
            Versao = "0.1.0",
            Autor = "Henrique Viana",
            Descricao = "Adiciona rotinas Dynamo suas à aba Personalização (com nome, ícone e atalho de teclado) e liga a aba Sy-BIM.",
            Painel = "Personalização",
            VersoesRevit = "2022-2026",
            Icone = "rotina",
        };

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            if (JaAberta()) return ResultadoComando.Cancelado("Janela já aberta");
            var janela = new PersonalizacaoRotinasJanela();
            return AbrirSemTravar(janela, null, dados.Application.MainWindowHandle, () =>
                janela.Adicionadas + janela.Alteracoes > 0
                    ? ResultadoComando.Sucesso($"{janela.Adicionadas} rotina(s) adicionada(s), {janela.Alteracoes} alteração(ões)")
                    : ResultadoComando.Cancelado("Fechou sem alterar"));
        }
    }
}
