using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace Syncro.Interface.Parametros
{
    /// <summary>
    /// Filtro no cabeçalho de uma coluna, no jeito do filtro do Excel: o cabeçalho mostra o título e uma seta;
    /// a seta abre uma lista com os valores da coluna para marcar o que aparece. Com filtro ativo, o cabeçalho
    /// fica destacado em dourado.
    /// </summary>
    public sealed class FiltroColuna
    {
        private readonly string _titulo;
        private readonly Func<IEnumerable<string>> _valores;
        private readonly Action _aoMudar;
        private readonly HashSet<string> _ocultos = new HashSet<string>(StringComparer.CurrentCulture);
        private readonly Border _fundo;
        private readonly Popup _popup;
        private readonly StackPanel _lista = new StackPanel();
        private CheckBox _todos;

        /// <summary>Cria o filtro.</summary>
        /// <param name="titulo">Texto do cabeçalho.</param>
        /// <param name="valores">Valores atuais da coluna (lidos ao abrir a lista).</param>
        /// <param name="aoMudar">Chamado quando o filtro muda (para refazer a lista visível).</param>
        public FiltroColuna(string titulo, Func<IEnumerable<string>> valores, Action aoMudar)
        {
            _titulo = titulo;
            _valores = valores;
            _aoMudar = aoMudar;

            var texto = new TextBlock { Text = titulo, VerticalAlignment = VerticalAlignment.Center };
            var seta = new ToggleButton
            {
                Content = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M0,0 L8,0 L4,5 Z"),
                    Width = 8,
                    Height = 5,
                    Stretch = Stretch.Fill,
                    VerticalAlignment = VerticalAlignment.Center,
                },
                Width = 22,
                Height = 20,
                Margin = new Thickness(6, 0, 0, 0),
                Padding = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Filtrar " + titulo.ToLower(),
                Focusable = false,
            };
            ((System.Windows.Shapes.Path)seta.Content).SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Muted");
            seta.Template = ModeloSeta();

            var linha = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(seta, Dock.Right);
            linha.Children.Add(seta);
            linha.Children.Add(texto);
            // O Popup fica dentro do cabeçalho para herdar as cores do tema (DynamicResource).
            var raiz = new Grid();
            raiz.Children.Add(linha);
            _fundo = new Border { Child = raiz, Padding = new Thickness(6, 3, 2, 3), CornerRadius = new CornerRadius(3), Background = Brushes.Transparent };

            _popup = new Popup
            {
                PlacementTarget = seta,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
                Child = MontarCaixa(),
            };
            raiz.Children.Add(_popup);
            seta.Checked += (s, e) => Abrir();
            _popup.Closed += (s, e) => seta.IsChecked = false;
            Cabecalho = _fundo;
        }

        /// <summary>Conteúdo para o Header da coluna.</summary>
        public FrameworkElement Cabecalho { get; }

        /// <summary>Há valores escondidos.</summary>
        public bool Ativo => _ocultos.Count > 0;

        /// <summary>O valor passa no filtro.</summary>
        public bool Aceita(string valor) => !_ocultos.Contains(valor ?? "");

        /// <summary>Tira o filtro.</summary>
        public void Limpar()
        {
            _ocultos.Clear();
            Destacar();
        }

        private UIElement MontarCaixa()
        {
            var caixa = new Border { BorderThickness = new Thickness(1), Padding = new Thickness(10), MinWidth = 220, MaxWidth = 360 };
            caixa.SetResourceReference(Border.BackgroundProperty, "Surface");
            caixa.SetResourceReference(Border.BorderBrushProperty, "LineStrong");
            caixa.SetResourceReference(TextElement.ForegroundProperty, "Ink");
            var painel = new DockPanel();
            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var limpar = new Button { Content = "Limpar filtro", Margin = new Thickness(0, 0, 6, 0) };
            limpar.Click += (s, e) => { _ocultos.Clear(); Fechar(true); };
            var ok = new Button { Content = "OK" };
            ok.SetResourceReference(FrameworkElement.StyleProperty, "BotaoPrimario");
            ok.Click += (s, e) =>
            {
                _ocultos.Clear();
                foreach (var c in _lista.Children.OfType<CheckBox>().Where(c => c.IsChecked != true)) _ocultos.Add((string)c.Tag);
                Fechar(true);
            };
            botoes.Children.Add(limpar);
            botoes.Children.Add(ok);
            DockPanel.SetDock(botoes, Dock.Bottom);
            painel.Children.Add(botoes);

            _todos = new CheckBox { Content = "(Selecionar tudo)", Margin = new Thickness(0, 0, 0, 6), IsThreeState = false };
            _todos.Click += (s, e) => { foreach (var c in _lista.Children.OfType<CheckBox>()) c.IsChecked = _todos.IsChecked == true; };
            DockPanel.SetDock(_todos, Dock.Top);
            painel.Children.Add(_todos);
            painel.Children.Add(new ScrollViewer { Content = _lista, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            caixa.Child = painel;
            return caixa;
        }

        private void Abrir()
        {
            _lista.Children.Clear();
            var valores = _valores().Select(v => v ?? "").Distinct().OrderBy(v => v, StringComparer.CurrentCulture).ToList();
            foreach (var v in valores)
            {
                var c = new CheckBox { Content = v.Length == 0 ? "(vazio)" : v, Tag = v, IsChecked = !_ocultos.Contains(v), Margin = new Thickness(0, 2, 0, 2) };
                c.Click += (s, e) => AjustarTodos();
                _lista.Children.Add(c);
            }
            AjustarTodos();
            _popup.IsOpen = true;
        }

        private void AjustarTodos()
        {
            var marcas = _lista.Children.OfType<CheckBox>().ToList();
            _todos.IsChecked = marcas.All(c => c.IsChecked == true);
        }

        private void Fechar(bool mudou)
        {
            _popup.IsOpen = false;
            Destacar();
            if (mudou) _aoMudar();
        }

        private void Destacar()
        {
            if (Ativo) _fundo.SetResourceReference(Border.BackgroundProperty, "LinhaNova");
            else _fundo.Background = Brushes.Transparent;
            _fundo.ToolTip = Ativo ? $"{_titulo}: filtro ativo ({_ocultos.Count} valor(es) escondido(s))" : null;
        }

        private static ControlTemplate ModeloSeta()
        {
            var t = new ControlTemplate(typeof(ToggleButton));
            var borda = new FrameworkElementFactory(typeof(Border));
            borda.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            borda.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            var conteudo = new FrameworkElementFactory(typeof(ContentPresenter));
            conteudo.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            conteudo.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            borda.AppendChild(conteudo);
            t.VisualTree = borda;
            return t;
        }
    }
}
