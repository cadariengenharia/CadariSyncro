using System;
using Autodesk.Revit.UI;
using Syncro.Infra;

namespace Syncro
{
    /// <summary>
    /// Ponto de entrada do Syncro no Revit: prepara o contexto (versões, configuração, log)
    /// e monta a aba com todas as ferramentas encontradas no catálogo.
    /// </summary>
    public class App : IExternalApplication
    {
        /// <summary>Chamado pelo Revit ao abrir.</summary>
        public Result OnStartup(UIControlledApplication aplicacao)
        {
            try
            {
                Contexto.Inicializar(aplicacao.ControlledApplication.VersionNumber);
                var ferramentas = CatalogoFerramentas.Descobrir();
                MontadorAba.Montar(aplicacao, ferramentas);
                aplicacao.ControlledApplication.DocumentOpened += AtualizacaoTabelas.AoAbrir;
                aplicacao.ControlledApplication.DocumentClosing += AoFecharDocumento;
                ExecutorRevit.Inicializar();
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Syncro", "O Syncro não conseguiu montar a aba.\n\n" + ex.Message);
                return Result.Failed;
            }
        }

        /// <summary>Fecha as janelas do Syncro que trabalham no projeto que está fechando.</summary>
        private static void AoFecharDocumento(object sender, Autodesk.Revit.DB.Events.DocumentClosingEventArgs e)
        {
            try { Interface.Tema.JanelaSyncro.FecharDoDocumento(e.Document); }
            catch { /* nunca impede o Revit de fechar o projeto */ }
        }

        /// <summary>Chamado pelo Revit ao fechar.</summary>
        public Result OnShutdown(UIControlledApplication aplicacao)
        {
            aplicacao.ControlledApplication.DocumentOpened -= AtualizacaoTabelas.AoAbrir;
            aplicacao.ControlledApplication.DocumentClosing -= AoFecharDocumento;
            return Result.Succeeded;
        }
    }
}
