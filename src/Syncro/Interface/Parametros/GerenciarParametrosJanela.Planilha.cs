using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Syncro.Interface.Tema;
using Syncro.Revit;

namespace Syncro.Interface.Parametros
{
    /// <summary>Importar e exportar: Excel e arquivo de parâmetros compartilhados.</summary>
    public partial class GerenciarParametrosJanela
    {
        /// <summary>Para exportar: as marcadas; sem marcadas, todas as visíveis.</summary>
        private List<LinhaParametro> AlvosExportacao()
        {
            var marcadas = _linhas.Where(l => l.Marcado).ToList();
            return marcadas.Count > 0 ? marcadas : Visiveis.ToList();
        }

        private void ExportarExcel_Click(object sender, RoutedEventArgs e)
        {
            var linhas = AlvosExportacao().Where(l => !l.Apagar).ToList();
            if (linhas.Count == 0) { Avisar("Nada para exportar."); return; }
            var caminho = Dialogos.SalvarPlanilha($"Parametros - {_doc.Title}");
            if (caminho == null) return;
            try
            {
                PlanilhaParametros.Exportar(caminho, linhas, _familia);
                Status.Text = $"{linhas.Count} parâmetro(s) exportados para {caminho}. Edite e use Importar do Excel para trazer de volta.";
            }
            catch (Exception ex) { Avisar("Não foi possível salvar a planilha: " + ex.Message); }
        }

        private void ImportarExcel_Click(object sender, RoutedEventArgs e)
        {
            var caminho = Dialogos.AbrirPlanilha("Importar parâmetros do Excel");
            if (caminho == null) return;
            GradeParametros.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);
            var avisos = new List<string>();
            List<LinhaParametro> novas;
            int alteradas;
            try { novas = PlanilhaParametros.Importar(caminho, _linhas.ToList(), _familia, avisos, out alteradas); }
            catch (Exception ex) { Avisar("Não foi possível ler a planilha: " + ex.Message); return; }

            NoTopo(novas);
            AtualizarContagem();
            var resumo = $"Do Excel: {novas.Count} parâmetro(s) novo(s) e {alteradas} alterado(s), pendentes até Aplicar.";
            Status.Text = resumo;
            if (avisos.Count > 0)
                Mensagem.Mostrar(this, "Importação do Excel", resumo + $"\n\n{avisos.Count} aviso(s):\n" + string.Join("\n", avisos.Take(40)) + (avisos.Count > 40 ? $"\n... e mais {avisos.Count - 40}" : ""));
        }

        private void ExportarCompartilhados_Click(object sender, RoutedEventArgs e)
        {
            var linhas = AlvosExportacao().Where(l => !l.Apagar && !l.Interno).ToList();
            if (linhas.Count == 0) { Avisar("Marque os parâmetros que vão para o arquivo de compartilhados (parâmetros internos do Revit não entram)."); return; }
            var d = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Exportar para arquivo de parâmetros compartilhados",
                Filter = "Parâmetros compartilhados (*.txt)|*.txt",
                FileName = Nucleo.PadraoNome.LimparNomeArquivo("Parametros - " + _doc.Title) + ".txt",
                OverwritePrompt = false,
            };
            if (d.ShowDialog() != true) return;
            var grupo = Mensagem.PerguntarTexto(this, "Grupo no arquivo",
                $"Grupo do arquivo que vai receber os {linhas.Count} parâmetro(s). Se o arquivo já existir, os parâmetros são acrescentados (os que já estão lá são pulados).",
                "Syncro");
            if (grupo == null) return;

            NoRevit(() =>
            {
                var (gravados, avisos) = PlanilhaParametros.ExportarCompartilhados(_doc.Application, d.FileName, grupo, linhas);
                AtualizarArquivo();
                var semGuid = linhas.Count(l => string.IsNullOrEmpty(l.Guid));
                var texto = $"{gravados} parâmetro(s) gravado(s) em {d.FileName}, grupo {grupo}."
                            + (semGuid > 0 ? $" {semGuid} não eram compartilhados e ganharam GUID novo no arquivo (no modelo continuam como estão)." : "");
                Status.Text = texto;
                Mensagem.Mostrar(this, "Exportar parâmetros compartilhados", texto + (avisos.Count > 0 ? "\n\n" + string.Join("\n", avisos.Take(40)) : ""));
            });
        }
    }
}
