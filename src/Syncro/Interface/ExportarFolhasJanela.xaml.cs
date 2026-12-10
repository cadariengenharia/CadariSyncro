using System.Linq;
using System.Windows;
using WinForms = System.Windows.Forms;

namespace Syncro.Interface
{
    /// <summary>Tela Exportar folhas. Só coleta as escolhas; quem exporta é o comando.</summary>
    public partial class ExportarFolhasJanela
    {
        private readonly ExportarFolhasModelo _modelo;

        /// <summary>Cria a tela ligada ao modelo.</summary>
        public ExportarFolhasJanela(ExportarFolhasModelo modelo)
        {
            InitializeComponent();
            _modelo = modelo;
            DataContext = modelo;
            ColunaProjeto.Visibility = modelo.VariosProjetos ? Visibility.Visible : Visibility.Collapsed;
            ComboCampos.SelectedIndex = 0;
            AreaPerfis.Content = new BarraPerfis("exportar-folhas", modelo.ParaPerfil, p =>
            {
                modelo.AplicarPerfil(p);
                DataContext = null; // religa a tela com os valores do perfil
                DataContext = modelo;
            });
        }

        private void Montar_Click(object sender, RoutedEventArgs e)
        {
            var exemplo = _modelo.Visiveis.FirstOrDefault()?.Dados.Campos ?? _modelo.Todas.FirstOrDefault()?.Dados.Campos;
            var padrao = Folhas.MontadorNomeJanela.Abrir(this, _modelo.Padrao, _modelo.Campos, exemplo);
            if (padrao != null) _modelo.Padrao = padrao;
        }

        private void Marcar_Click(object sender, RoutedEventArgs e) => _modelo.MarcarVisiveis(true);

        private void Desmarcar_Click(object sender, RoutedEventArgs e) => _modelo.MarcarVisiveis(false);

        private void InserirCampo_Click(object sender, RoutedEventArgs e) =>
            _modelo.InserirCampo(ComboCampos.SelectedItem as string);

        private void Procurar_Click(object sender, RoutedEventArgs e)
        {
            var pasta = Dialogos.EscolherPasta("Pasta onde os arquivos serão salvos", _modelo.Pasta);
            if (pasta != null) _modelo.Pasta = pasta;
        }

        /// <summary>Faz a exportação (definido pelo comando). Roda no contexto do Revit.</summary>
        public System.Action<Nucleo.Exportacao.OpcoesExportacao> AoExportar { get; set; }

        private void Exportar_Click(object sender, RoutedEventArgs e)
        {
            var problema = _modelo.Validar();
            if (problema != null)
            {
                Avisar(problema);
                return;
            }
            var opcoes = _modelo.ParaOpcoes();
            NoRevit(() => AoExportar?.Invoke(opcoes));
        }
    }

    /// <summary>Diálogos de arquivo e pasta do Windows.</summary>
    public static class Dialogos
    {
        /// <summary>Escolher pasta; nulo se cancelar.</summary>
        public static string EscolherPasta(string descricao, string inicial)
        {
            using (var d = new WinForms.FolderBrowserDialog { Description = descricao, SelectedPath = inicial ?? "", ShowNewFolderButton = true })
                return d.ShowDialog() == WinForms.DialogResult.OK ? d.SelectedPath : null;
        }

        /// <summary>Abrir planilha .xlsx; nulo se cancelar.</summary>
        public static string AbrirPlanilha(string titulo = "Abrir planilha")
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = titulo, Filter = "Planilha do Excel (*.xlsx)|*.xlsx" };
            return d.ShowDialog() == true ? d.FileName : null;
        }

        /// <summary>Salvar planilha .xlsx; nulo se cancelar.</summary>
        public static string SalvarPlanilha(string nomeSugerido, string titulo = "Salvar planilha")
        {
            var d = new Microsoft.Win32.SaveFileDialog
            {
                Title = titulo,
                Filter = "Planilha do Excel (*.xlsx)|*.xlsx",
                FileName = Syncro.Nucleo.PadraoNome.LimparNomeArquivo(nomeSugerido) + ".xlsx",
            };
            return d.ShowDialog() == true ? d.FileName : null;
        }
    }
}
