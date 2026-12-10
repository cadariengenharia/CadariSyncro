using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Syncro.Interface.Tema;
using Syncro.Nucleo;
using Syncro.Nucleo.Configuracao;

namespace Syncro.Interface.Folhas
{
    /// <summary>
    /// Montador visual de nome (padrão com campos entre chaves): escolhe campos, intercala separadores,
    /// reordena e vê a prévia com os valores de um exemplo. Usado em Exportar folhas, Gerenciar vistas e Editar valores.
    /// </summary>
    public sealed class MontadorNomeJanela : JanelaSyncro
    {
        private readonly ObservableCollection<ParteNome> _partes;
        private readonly IList<string> _campos;
        private readonly IDictionary<string, string> _exemplo;
        private readonly DataGrid _gradeCampos;
        private readonly DataGrid _gradePartes;
        private readonly TextBox _filtro = new TextBox { Tag = "Buscar campo" };
        private readonly TextBox _separador = new TextBox { Text = " - ", Tag = "Texto ou separador" };
        private readonly TextBlock _padrao = new TextBlock { TextWrapping = TextWrapping.Wrap };
        private readonly TextBlock _previa = new TextBlock { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
        private string _resultado;

        private MontadorNomeJanela(string padrao, IList<string> campos, IDictionary<string, string> exemplo)
        {
            Title = "Montar nome";
            Width = 860;
            Height = 640;
            MinWidth = 720;
            MinHeight = 600;
            _campos = campos ?? new List<string>();
            _exemplo = exemplo;
            _partes = new ObservableCollection<ParteNome>(ParteNome.Dividir(padrao));
            _partes.CollectionChanged += (s, e) => Atualizar();

            _gradeCampos = Grade("CAMPOS DISPONÍVEIS");
            _gradeCampos.ItemsSource = _campos;
            _gradeCampos.MouseDoubleClick += (s, e) => AdicionarCampo();
            _gradePartes = Grade("PARTES DO NOME");
            _gradePartes.ItemsSource = _partes;
            _filtro.TextChanged += (s, e) =>
                _gradeCampos.ItemsSource = _campos.Where(c => c.IndexOf(_filtro.Text ?? "", StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();

            Content = Montar();
            Atualizar();
        }

        /// <summary>Abre o montador. Devolve o padrão montado ou nulo se cancelar.</summary>
        /// <param name="dono">Janela que abriu.</param>
        /// <param name="padrao">Padrão atual (ex.: "{Numero da folha} - {Nome da folha}").</param>
        /// <param name="campos">Campos disponíveis.</param>
        /// <param name="exemplo">Valores de um elemento de exemplo, para a prévia (pode ser nulo).</param>
        public static string Abrir(Window dono, string padrao, IList<string> campos, IDictionary<string, string> exemplo)
        {
            var j = new MontadorNomeJanela(padrao, campos, exemplo);
            if (dono != null) j.Owner = dono;
            j.ShowDialog();
            return j._resultado;
        }

        private static DataGrid Grade(string titulo)
        {
            var g = new DataGrid { IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single, HeadersVisibility = DataGridHeadersVisibility.Column };
            g.Columns.Add(new DataGridTextColumn { Header = titulo, Binding = new System.Windows.Data.Binding("."), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            return g;
        }

        private UIElement Montar()
        {
            var raiz = new DockPanel { Margin = new Thickness(20, 16, 20, 16) };

            // Rodapé: padrão, prévia, botões.
            var rodape = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            DockPanel.SetDock(rodape, Dock.Bottom);
            rodape.Children.Add(Rotulo("PADRÃO"));
            _padrao.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            rodape.Children.Add(_padrao);
            rodape.Children.Add(Rotulo("PRÉVIA", new Thickness(0, 10, 0, 4)));
            rodape.Children.Add(_previa);
            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var cancelar = new Button { Content = "Cancelar", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
            cancelar.Click += (s, e) => Close();
            var usar = new Button { Content = "Usar este nome", IsDefault = true };
            usar.SetResourceReference(StyleProperty, "BotaoPrimario");
            usar.Click += (s, e) => { _resultado = ParteNome.Juntar(_partes); Close(); };
            botoes.Children.Add(cancelar);
            botoes.Children.Add(usar);
            rodape.Children.Add(botoes);
            raiz.Children.Add(rodape);

            var meio = new Grid();
            meio.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            meio.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            meio.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Campos.
            var esquerda = new DockPanel();
            DockPanel.SetDock(_filtro, Dock.Top);
            _filtro.Margin = new Thickness(0, 0, 0, 8);
            esquerda.Children.Add(_filtro);
            esquerda.Children.Add(_gradeCampos);
            meio.Children.Add(esquerda);

            // Ações no meio.
            var acoes = new StackPanel { Margin = new Thickness(12, 0, 12, 0) };
            Grid.SetColumn(acoes, 1);
            acoes.Children.Add(Botao("Adicionar campo", AdicionarCampo, primario: true));
            acoes.Children.Add(Rotulo("TEXTO", new Thickness(0, 18, 0, 4)));
            acoes.Children.Add(_separador);
            acoes.Children.Add(Botao("Adicionar texto", () => AdicionarTexto(_separador.Text)));
            var rapidos = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            foreach (var t in new[] { " - ", "_", " ", "." })
            {
                var b = new Button { Content = t == " " ? "espaço" : t.Trim().Length == 0 ? t : t, MinWidth = 34, Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(8, 0, 8, 0), ToolTip = "Adiciona \"" + t + "\"" };
                var texto = t;
                b.Click += (s, e) => AdicionarTexto(texto);
                rapidos.Children.Add(b);
            }
            acoes.Children.Add(rapidos);
            acoes.Children.Add(Rotulo("ORDEM", new Thickness(0, 18, 0, 4)));
            acoes.Children.Add(Botao("Subir", () => Mover(-1)));
            acoes.Children.Add(Botao("Descer", () => Mover(1)));
            acoes.Children.Add(Botao("Remover", Remover));
            acoes.Children.Add(Botao("Limpar tudo", () => _partes.Clear()));
            meio.Children.Add(acoes);

            // Partes.
            Grid.SetColumn(_gradePartes, 2);
            meio.Children.Add(_gradePartes);

            raiz.Children.Add(meio);
            return raiz;
        }

        private static TextBlock Rotulo(string texto, Thickness? margem = null)
        {
            var t = new TextBlock { Text = texto };
            t.SetResourceReference(StyleProperty, "TextoSecao");
            if (margem.HasValue) t.Margin = margem.Value;
            return t;
        }

        private static Button Botao(string texto, Action acao, bool primario = false)
        {
            var b = new Button { Content = texto, Margin = new Thickness(0, 6, 0, 0) };
            if (primario) b.SetResourceReference(StyleProperty, "BotaoPrimario");
            b.Click += (s, e) => acao();
            return b;
        }

        private int PosicaoInsercao => _gradePartes.SelectedIndex >= 0 ? _gradePartes.SelectedIndex + 1 : _partes.Count;

        private void AdicionarCampo()
        {
            if (!(_gradeCampos.SelectedItem is string campo)) { Avisar("Escolha um campo na lista da esquerda."); return; }
            var pos = PosicaoInsercao;
            _partes.Insert(pos, new ParteNome { EhCampo = true, Valor = campo });
            _gradePartes.SelectedIndex = pos;
        }

        private void AdicionarTexto(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return;
            var pos = PosicaoInsercao;
            _partes.Insert(pos, new ParteNome { Valor = texto });
            _gradePartes.SelectedIndex = pos;
        }

        private void Mover(int delta)
        {
            var i = _gradePartes.SelectedIndex;
            var j = i + delta;
            if (i < 0 || j < 0 || j >= _partes.Count) return;
            _partes.Move(i, j);
            _gradePartes.SelectedIndex = j;
        }

        private void Remover()
        {
            var i = _gradePartes.SelectedIndex;
            if (i < 0) return;
            _partes.RemoveAt(i);
            if (_partes.Count > 0) _gradePartes.SelectedIndex = Math.Min(i, _partes.Count - 1);
        }

        private void Atualizar()
        {
            var padrao = ParteNome.Juntar(_partes);
            _padrao.Text = padrao.Length == 0 ? "(vazio)" : padrao;
            _previa.Text = _exemplo == null ? "(sem exemplo para a prévia)" : PadraoNome.Aplicar(padrao, new Dictionary<string, string>(_exemplo, StringComparer.OrdinalIgnoreCase));
        }
    }
}
