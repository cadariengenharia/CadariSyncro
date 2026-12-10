using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Syncro.Interface.Tema;

namespace Syncro.Interface.Carregamento
{
    /// <summary>
    /// Tela de carregamento do Syncro: só o S girando, sem barra nem texto (pedido em 2026-12-10). Roda numa thread própria,
    /// então continua animada enquanto o Revit está ocupado exportando ou alterando o modelo.
    /// Uso: <c>using (var c = TelaCarregamento.Mostrar("Exportando", donoRevit)) { c.Texto = "PDF 3 de 20"; ... }</c>
    /// </summary>
    public sealed class TelaCarregamento : IDisposable
    {
        private readonly ManualResetEventSlim _pronta = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _cancelada = new ManualResetEventSlim(false);
        private Dispatcher _dispatcher;
        private Window _janela;

        private static TelaCarregamento _automatica; // a de MostrarSeDemorar em andamento (só uma tela por vez)

        private TelaCarregamento() { }

        /// <summary>Abre a tela. Se algo der errado ao abrir, devolve uma tela "muda" que não faz nada.</summary>
        public static TelaCarregamento Mostrar(string texto, IntPtr dono = default)
        {
            _automatica?.Dispose(); // a tela explícita da ferramenta substitui a automática
            var tela = new TelaCarregamento();
            try
            {
                var thread = new Thread(() => tela.Executar(texto, dono)) { IsBackground = true, Name = "Syncro.Carregamento" };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                tela._pronta.Wait(TimeSpan.FromSeconds(5));
            }
            catch
            {
                // Carregamento é só visual; nunca impede a ferramenta.
            }
            return tela;
        }

        /// <summary>
        /// Abre a tela só se o trabalho passar de <paramref name="atrasoMs"/> (ações rápidas não piscam).
        /// Não espera: devolve na hora. Usado ao abrir ferramentas e nas ações das janelas.
        /// </summary>
        public static TelaCarregamento MostrarSeDemorar(string texto, IntPtr dono = default, int atrasoMs = 500)
        {
            _automatica?.Dispose();
            var tela = new TelaCarregamento();
            _automatica = tela;
            try
            {
                var thread = new Thread(() =>
                {
                    if (tela._cancelada.Wait(atrasoMs)) return;
                    tela.Executar(texto, dono);
                }) { IsBackground = true, Name = "Syncro.Carregamento" };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
            }
            catch { /* só visual */ }
            return tela;
        }

        /// <summary>Etapa atual. Não aparece na tela (só o símbolo girando, pedido em 2026-12-10); fica para quem chama.</summary>
        public string Texto { set { } }

        /// <summary>Detalhe da etapa. Não aparece na tela; fica para quem chama.</summary>
        public string Detalhe { set { } }

        /// <summary>Fecha a tela.</summary>
        public void Dispose()
        {
            _cancelada.Set();
            var d = _dispatcher;
            if (d == null) return;
            _dispatcher = null;
            try
            {
                d.BeginInvoke(new Action(() =>
                {
                    _janela?.Close();
                    d.InvokeShutdown();
                }));
            }
            catch { /* já fechada */ }
        }

        private void Executar(Action acao)
        {
            var d = _dispatcher;
            if (d == null) return;
            try { d.BeginInvoke(acao); } catch { /* fechando */ }
        }

        private void Executar(string texto, IntPtr dono)
        {
            try
            {
                if (_cancelada.IsSet) return;
                _dispatcher = Dispatcher.CurrentDispatcher;
                _janela = Criar();
                if (dono != IntPtr.Zero) new WindowInteropHelper(_janela) { Owner = dono };
                _janela.Show();
            }
            finally
            {
                _pronta.Set();
            }
            if (_cancelada.IsSet) { Dispose(); }
            if (_dispatcher != null) Dispatcher.Run();
        }

        private Window Criar()
        {
            var janela = new Window
            {
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Width = 180,
                Height = 180,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Topmost = false,
            };
            GerenciadorTema.Registrar(janela);

            var cartao = new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), Margin = new Thickness(12) };
            cartao.SetResourceReference(Border.BackgroundProperty, "Canvas");
            cartao.SetResourceReference(Border.BorderBrushProperty, "Line");
            cartao.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Opacity = 0.18 };

            var pilha = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            pilha.Children.Add(new MarcaCarregando { Height = 92 });

            cartao.Child = pilha;
            janela.Content = cartao;
            return janela;
        }
    }
}
