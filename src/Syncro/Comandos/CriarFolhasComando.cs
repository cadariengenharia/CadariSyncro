using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface.Folhas;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>Cria folhas em lote e duplica folhas com as vistas.</summary>
    [Transaction(TransactionMode.Manual)]
    public class CriarFolhasComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "criar-folhas",
            Nome = "Criar folhas",
            Versao = "0.2.0",
            Autor = "Henrique Viana",
            Descricao = "Cria folhas em lote, edita folhas existentes (inclusive pelo Excel), converte marcadores em folhas, atribui revisões e duplica folhas com as vistas.",
            Painel = "Documentação",
            VersoesRevit = "2022-2026",
            Icone = "folhas",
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
            var janela = new CriarFolhasJanela(doc);
            return AbrirSemTravar(janela, doc, dados.Application.MainWindowHandle, () =>
                janela.Criadas > 0 ? ResultadoComando.Sucesso($"{janela.Criadas} folha(s) criada(s) ou alterada(s)") : ResultadoComando.Cancelado("Nada alterado"));
        }
    }
}
