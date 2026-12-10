using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Syncro.Interface.Tema;
using Syncro.Revit;

namespace Syncro.Interface.Parametros
{
    /// <summary>
    /// Importar parâmetros compartilhados: lista as definições do arquivo de compartilhados configurado, em ordem
    /// de grupo e depois de nome, com escolha do grupo ("Todos" ou um grupo do arquivo), busca pelo nome e opção de
    /// ocultar os não marcados. Os marcados viram linhas novas na grade do Gerenciar parâmetros.
    /// </summary>
    public sealed class ImportarCompartilhadosJanela : JanelaSyncro
    {
        private const string Todos = "Todos";

        /// <summary>Uma definição na lista.</summary>
        public sealed class Item : ModeloNotificavel
        {
            private bool _marcado;

            /// <summary>Definição do arquivo.</summary>
            public InfoDefinicaoCompartilhada Definicao { get; set; }

            /// <summary>Nome.</summary>
            public string Nome => Definicao.Nome;

            /// <summary>Grupo no arquivo.</summary>
            public string Grupo => Definicao.GrupoArquivo;

            /// <summary>Tipo de dado.</summary>
            public string Tipo => Definicao.TipoDado;

            /// <summary>Já está na grade (não pode importar de novo).</summary>
            public bool JaNaLista { get; set; }

            /// <summary>Pode marcar.</summary>
            public bool Disponivel => !JaNaLista;

            /// <summary>Dica da linha.</summary>
            public string Dica => JaNaLista ? "Já está na lista de parâmetros" : $"{Grupo} · {Tipo}";

            /// <summary>Marcado para importar.</summary>
            public bool Marcado { get => _marcado; set => Definir(ref _marcado, value && !JaNaLista); }
        }

        private readonly List<Item> _itens;
        private readonly ICollectionView _vista;
        private readonly ComboBox _grupo = new ComboBox { MaxDropDownHeight = 420 };
        private readonly TextBox _busca = new TextBox { Tag = "Procurar", Margin = new Thickness(0, 8, 0, 8) };
        private readonly CheckBox _ocultar = new CheckBox { Content = "Ocultar parâmetros não marcados", Margin = new Thickness(0, 0, 0, 8) };
        private readonly CheckBox _todos = new CheckBox { Margin = new Thickness(0), ToolTip = "Marcar ou desmarcar os visíveis" };
        private readonly TextBlock _contagem = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _importar = new Button { Content = "Importar", MinWidth = 110 };
        private List<InfoDefinicaoCompartilhada> _resultado;

        private ImportarCompartilhadosJanela(IList<InfoDefinicaoCompartilhada> definicoes, ISet<string> usados)
        {
            Title = "Importar parâmetros compartilhados";
            Width = 720;
            Height = 720;
            MinWidth = 520;
            MinHeight = 420;

            _itens = definicoes
                .OrderBy(d => d.GrupoArquivo, StringComparer.CurrentCulture).ThenBy(d => d.Nome, StringComparer.CurrentCulture)
                .Select(d => new Item { Definicao = d, JaNaLista = usados.Contains(d.Nome) }).ToList();
            foreach (var i in _itens) i.PropertyChanged += (s, e) => Contar();

            _grupo.ItemsSource = new[] { Todos }.Concat(_itens.Select(i => i.Grupo).Distinct().OrderBy(g => g, StringComparer.CurrentCulture)).ToList();
            _grupo.SelectedIndex = 0;
            _grupo.SelectionChanged += (s, e) => _vista.Refresh();
            _busca.TextChanged += (s, e) => _vista.Refresh();
            _ocultar.Click += (s, e) => _vista.Refresh();
            _todos.Click += (s, e) => { foreach (var i in _vista.Cast<Item>()) i.Marcado = _todos.IsChecked == true; };
            _importar.SetResourceReference(StyleProperty, "BotaoPrimario");
            _importar.Click += (s, e) => { _resultado = _itens.Where(i => i.Marcado).Select(i => i.Definicao).ToList(); Close(); };

            _vista = CollectionViewSource.GetDefaultView(_itens);
            _vista.Filter = o => Passa((Item)o);
            Content = Montar();
            Contar();
            Loaded += (s, e) => _busca.Focus();
        }

        /// <summary>Abre a lista e devolve as definições marcadas (nulo se cancelar).</summary>
        public static IList<InfoDefinicaoCompartilhada> Escolher(Window dono, IList<InfoDefinicaoCompartilhada> definicoes, ISet<string> usados)
        {
            var j = new ImportarCompartilhadosJanela(definicoes, usados);
            if (dono != null && dono.IsLoaded) j.Owner = dono;
            j.ShowDialog();
            return j._resultado;
        }

        private bool Passa(Item i)
        {
            if (_grupo.SelectedItem is string g && g != Todos && i.Grupo != g) return false;
            if (_ocultar.IsChecked == true && !i.Marcado) return false;
            var busca = _busca.Text ?? "";
            return busca.Length == 0 || i.Nome.IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private void Contar()
        {
            var marcados = _itens.Count(i => i.Marcado);
            _contagem.Text = $"Número total de parâmetros {_itens.Count} | selecionado {marcados}";
            _importar.IsEnabled = marcados > 0;
            if (_ocultar.IsChecked == true) _vista?.Refresh();
        }

        private UIElement Montar()
        {
            var raiz = new DockPanel { Margin = new Thickness(20, 12, 20, 16) };

            var topo = new StackPanel();
            topo.Children.Add(_grupo);
            topo.Children.Add(_busca);
            topo.Children.Add(_ocultar);
            DockPanel.SetDock(topo, Dock.Top);
            raiz.Children.Add(topo);

            var rodape = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            var botoes = new StackPanel { Orientation = Orientation.Horizontal };
            var cancelar = new Button { Content = "Cancelar", Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
            cancelar.Click += (s, e) => Close();
            botoes.Children.Add(cancelar);
            botoes.Children.Add(_importar);
            DockPanel.SetDock(botoes, Dock.Right);
            rodape.Children.Add(botoes);
            _contagem.SetResourceReference(StyleProperty, "TextoMeta");
            rodape.Children.Add(_contagem);
            DockPanel.SetDock(rodape, Dock.Bottom);
            raiz.Children.Add(rodape);

            var grade = new DataGrid { ItemsSource = _vista, RowHeight = 30, SelectionMode = DataGridSelectionMode.Extended };
            var marca = new FrameworkElementFactory(typeof(CheckBox));
            marca.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new Binding(nameof(Item.Marcado)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            marca.SetBinding(IsEnabledProperty, new Binding(nameof(Item.Disponivel)));
            marca.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            marca.SetValue(MarginProperty, new Thickness(0));
            grade.Columns.Add(new DataGridTemplateColumn
            {
                Header = _todos,
                Width = new DataGridLength(40),
                CanUserResize = false,
                CellTemplate = new DataTemplate { VisualTree = marca },
            });
            grade.Columns.Add(Texto("NOME DO PARÂMETRO", nameof(Item.Nome), 1.4));
            grade.Columns.Add(Texto("GRUPO DE PARÂMETROS", nameof(Item.Grupo), 1));
            grade.Columns.Add(Texto("TIPO", nameof(Item.Tipo), 0.7));
            var estilo = new Style(typeof(DataGridRow), (Style)FindResource(typeof(DataGridRow)));
            estilo.Setters.Add(new Setter(ToolTipProperty, new Binding(nameof(Item.Dica))));
            var gatilho = new DataTrigger { Binding = new Binding(nameof(Item.JaNaLista)), Value = true };
            gatilho.Setters.Add(new Setter(OpacityProperty, 0.5));
            estilo.Triggers.Add(gatilho);
            grade.RowStyle = estilo;
            // Clique na linha marca/desmarca (além da caixa).
            grade.MouseDoubleClick += (s, e) => { if (grade.SelectedItem is Item i) i.Marcado = !i.Marcado; };
            grade.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != System.Windows.Input.Key.Space) return;
                var sel = grade.SelectedItems.OfType<Item>().ToList();
                var marcar = sel.Any(i => !i.Marcado);
                foreach (var i in sel) i.Marcado = marcar;
                e.Handled = true;
            };
            raiz.Children.Add(grade);
            return raiz;
        }

        private static DataGridTextColumn Texto(string titulo, string campo, double peso) => new DataGridTextColumn
        {
            Header = titulo,
            Binding = new Binding(campo),
            IsReadOnly = true,
            Width = new DataGridLength(peso, DataGridLengthUnitType.Star),
        };
    }
}
