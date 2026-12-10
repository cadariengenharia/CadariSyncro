using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Syncro.Interface.Tema
{
    /// <summary>Caixas de mensagem e confirmação no tema do Syncro (substituem o MessageBox do Windows).</summary>
    public static class Mensagem
    {
        /// <summary>Mostra uma mensagem com botão OK.</summary>
        public static void Mostrar(Window dono, string titulo, string texto) => Abrir(dono, titulo, texto, "OK", null);

        /// <summary>Pergunta e devolve verdadeiro se a pessoa confirmar.</summary>
        public static bool Confirmar(Window dono, string titulo, string texto, string textoSim = "Confirmar", string textoNao = "Cancelar") =>
            Abrir(dono, titulo, texto, textoSim, textoNao);

        /// <summary>Pede um texto curto (ex.: nome do perfil). Nulo se cancelar.</summary>
        public static string PerguntarTexto(Window dono, string titulo, string texto, string inicial = "")
        {
            var janela = new JanelaSyncro { Title = "Syncro", Width = 440, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize };
            if (dono != null && dono.IsLoaded) janela.Owner = dono;
            var painel = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
            var t = new TextBlock { Text = titulo, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
            t.SetResourceReference(FrameworkElement.StyleProperty, "TextoTitulo");
            var corpo = new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
            corpo.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            var campo = new TextBox { Text = inicial ?? "" };
            painel.Children.Add(t);
            painel.Children.Add(corpo);
            painel.Children.Add(campo);

            string resultado = null;
            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
            var cancelar = new Button { Content = "Cancelar", Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
            cancelar.Click += (s, e) => janela.Close();
            var ok = new Button { Content = "OK", IsDefault = true };
            ok.SetResourceReference(FrameworkElement.StyleProperty, "BotaoPrimario");
            ok.Click += (s, e) => { resultado = campo.Text?.Trim(); janela.Close(); };
            botoes.Children.Add(cancelar);
            botoes.Children.Add(ok);
            painel.Children.Add(botoes);
            janela.Content = painel;
            janela.Loaded += (s, e) => { campo.Focus(); campo.SelectAll(); };
            janela.ShowDialog();
            return string.IsNullOrWhiteSpace(resultado) ? null : resultado;
        }

        /// <summary>
        /// Lista com caixas de marcar e busca, para escolher vários itens (ex.: famílias do projeto).
        /// Devolve os índices marcados, ou nulo se cancelar.
        /// </summary>
        public static IList<int> EscolherItens(Window dono, string titulo, string texto, IList<string> itens, bool todosMarcados = false, ISet<int> marcados = null)
        {
            var janela = new JanelaSyncro { Title = "Syncro", Width = 560, Height = 620, MinHeight = 360 };
            if (dono != null && dono.IsLoaded) janela.Owner = dono;
            else janela.WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var marcas = itens.Select((t, i) => new CheckBox { Content = t, IsChecked = todosMarcados || (marcados != null && marcados.Contains(i)), Tag = i, Margin = new Thickness(0, 2, 0, 2) }).ToList();
            var lista = new StackPanel();
            foreach (var m in marcas) lista.Children.Add(m);

            var raiz = new DockPanel { Margin = new Thickness(24, 20, 24, 20) };
            var t1 = new TextBlock { Text = titulo, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
            t1.SetResourceReference(FrameworkElement.StyleProperty, "TextoTitulo");
            var corpo = new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
            corpo.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            var busca = new TextBox { Tag = "Buscar", Margin = new Thickness(0, 0, 0, 8) };
            busca.TextChanged += (s, e) =>
            {
                var f = busca.Text ?? "";
                foreach (var m in marcas)
                    m.Visibility = f.Length == 0 || ((string)m.Content).IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0
                        ? Visibility.Visible : Visibility.Collapsed;
            };

            var contagem = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            contagem.SetResourceReference(FrameworkElement.StyleProperty, "TextoMeta");
            void Contar() => contagem.Text = $"{marcas.Count(m => m.IsChecked == true)} de {marcas.Count} marcado(s)";
            foreach (var m in marcas) { m.Checked += (s, e) => Contar(); m.Unchecked += (s, e) => Contar(); }
            Contar();

            var acoes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            var todos = new Button { Content = "Marcar visíveis", Margin = new Thickness(0, 0, 6, 0) };
            todos.Click += (s, e) => { foreach (var m in marcas.Where(x => x.Visibility == Visibility.Visible)) m.IsChecked = true; };
            var nenhum = new Button { Content = "Desmarcar visíveis" };
            nenhum.Click += (s, e) => { foreach (var m in marcas.Where(x => x.Visibility == Visibility.Visible)) m.IsChecked = false; };
            acoes.Children.Add(todos);
            acoes.Children.Add(nenhum);

            IList<int> resultado = null;
            var botoes = new DockPanel { Margin = new Thickness(0, 16, 0, 0) };
            var direita = new StackPanel { Orientation = Orientation.Horizontal };
            var cancelar = new Button { Content = "Cancelar", Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
            cancelar.Click += (s, e) => janela.Close();
            var ok = new Button { Content = "Continuar", IsDefault = true };
            ok.SetResourceReference(FrameworkElement.StyleProperty, "BotaoPrimario");
            ok.Click += (s, e) => { resultado = marcas.Where(m => m.IsChecked == true).Select(m => (int)m.Tag).ToList(); janela.Close(); };
            direita.Children.Add(cancelar);
            direita.Children.Add(ok);
            DockPanel.SetDock(direita, Dock.Right);
            botoes.Children.Add(direita);
            botoes.Children.Add(contagem);

            DockPanel.SetDock(t1, Dock.Top);
            DockPanel.SetDock(corpo, Dock.Top);
            DockPanel.SetDock(busca, Dock.Top);
            DockPanel.SetDock(acoes, Dock.Top);
            DockPanel.SetDock(botoes, Dock.Bottom);
            raiz.Children.Add(t1);
            raiz.Children.Add(corpo);
            raiz.Children.Add(busca);
            raiz.Children.Add(acoes);
            raiz.Children.Add(botoes);
            raiz.Children.Add(new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            janela.Content = raiz;
            janela.Loaded += (s, e) => busca.Focus();
            janela.ShowDialog();
            return resultado;
        }

        private static bool Abrir(Window dono, string titulo, string texto, string sim, string nao)
        {
            var janela = new JanelaSyncro
            {
                Title = "Syncro",
                Width = 440,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
            };
            if (dono != null && dono.IsLoaded) janela.Owner = dono;
            else janela.WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var painel = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
            var t = new TextBlock { Text = titulo, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
            t.SetResourceReference(FrameworkElement.StyleProperty, "TextoTitulo");
            var corpo = new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap };
            corpo.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            painel.Children.Add(t);
            painel.Children.Add(corpo);

            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
            var resultado = false;
            if (nao != null)
            {
                var b = new Button { Content = nao, Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
                b.Click += (s, e) => janela.Close();
                botoes.Children.Add(b);
            }
            var ok = new Button { Content = sim, IsDefault = true };
            ok.SetResourceReference(FrameworkElement.StyleProperty, "BotaoPrimario");
            ok.Click += (s, e) => { resultado = true; janela.Close(); };
            botoes.Children.Add(ok);
            painel.Children.Add(botoes);

            janela.Content = painel;
            janela.ShowDialog();
            return resultado;
        }
    }
}
