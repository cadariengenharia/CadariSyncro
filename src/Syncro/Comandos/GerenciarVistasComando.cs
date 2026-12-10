using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface.Folhas;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>Lista as vistas do projeto e faz operações em lote.</summary>
    [Transaction(TransactionMode.Manual)]
    public class GerenciarVistasComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "gerenciar-vistas",
            Nome = "Gerenciar vistas",
            Versao = "0.2.0",
            Autor = "Henrique Viana",
            Descricao = "Vistas e modelos de vista em lote: renomear, aplicar modelo, duplicar, excluir, transferir propriedades entre modelos e ajustar a faixa de vista de várias plantas.",
            Painel = "Documentação",
            VersoesRevit = "2022-2026",
            Icone = "vistas",
        };

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var doc = dados.Application.ActiveUIDocument?.Document;
            if (doc == null || doc.IsFamilyDocument)
            {
                Mensagem.Mostrar(null, "Abra um projeto", "Esta ferramenta trabalha em projetos (não em famílias).");
                return ResultadoComando.Cancelado("Sem projeto");
            }
            if (JaAberta()) return ResultadoComando.Cancelado("Janela já aberta");
            var janela = new GerenciarVistasJanela(doc);
            return AbrirSemTravar(janela, doc, dados.Application.MainWindowHandle, () =>
                janela.Alteracoes > 0 ? ResultadoComando.Sucesso($"{janela.Alteracoes} alteração(ões)") : ResultadoComando.Cancelado("Nada alterado"));
        }
    }
}
