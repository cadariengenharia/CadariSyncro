using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Syncro.Interface.Carregamento
{
    /// <summary>
    /// O "S" do Syncro girando, como em "Syncro · Identidade visual/Carregamento/Syncro Loading.html":
    /// arco azul em cima, arco dourado embaixo, cada um girando no próprio centro com
    /// aceleração suave (1,7 s girando + 0,2 s parado), no efeito "Simples" do HTML.
    /// A cor do arco de cima vem do tema (recurso "Marca").
    /// </summary>
    public sealed class MarcaCarregando : Viewbox
    {
        private const double Giro = 1.7, Pausa = 0.2, Ciclo = Giro + Pausa, Atraso = 0.045;
        private static readonly double[] Opacidades = { 0.38, 0.26, 0.17, 0.11, 0.06, 0.03 };

        private const string ArcoCima =
            "M56.6915 31.1909C56.4789 26.7006 55.0287 22.3566 52.5013 18.6391C49.9738 14.9217 46.4676 11.9755 42.3702 10.1264C38.2729 8.27733 33.744 7.59732 29.2842 8.16157C24.8245 8.72583 20.6077 10.5124 17.0999 13.3237C13.5922 16.135 10.9302 19.8615 9.40828 24.0914C7.88635 28.3212 7.56376 32.8895 8.47617 37.2912C9.38858 41.6929 11.5004 45.7566 14.5783 49.0329C17.6561 52.3093 21.5801 54.6707 25.9162 55.8561";

        private const string ArcoBaixo =
            "M48.879 0L52.209 2.273L55.229 4.942L57.895 7.967L60.163 11.299L61.999 14.888L63.375 18.677L64.268 22.608L64.666 26.62L64.561 30.65L63.956 34.636L62.86 38.515L61.29 42.228L59.27 45.717L56.832 48.927L54.013 51.809L50.858 54.318L47.415 56.415L43.738 58.068L39.884 59.25L35.912 59.944L31.886 60.138L27.866 59.83L23.916 59.024L20.097 57.733L16.469 55.977L13.086 53.784L10.003 51.186L7.267 48.225L4.921 44.947L3.001 41.403L1.536 37.647L0.55 33.738L0.058 29.737L0.068 25.706L0.579 21.707L1.583 17.803L16.74 22.728L16.256 24.581L15.99 26.479L15.948 28.394L16.13 30.302L16.532 32.175L17.15 33.988L17.976 35.717L18.997 37.338L20.2 38.829L21.569 40.17L23.085 41.341L24.727 42.328L26.473 43.117L28.299 43.697L30.18 44.06L32.091 44.202L34.005 44.119L35.897 43.814L37.74 43.291L39.509 42.556L41.181 41.62L42.732 40.496L44.142 39.198L45.39 37.745L46.461 36.156L47.339 34.453L48.013 32.66L48.473 30.8L48.713 28.899L48.73 26.983L48.523 25.078L48.096 23.211L47.454 21.406L46.605 19.688L45.563 18.08L44.34 16.605L48.879 0Z";

        private readonly List<(RotateTransform cima, RotateTransform baixo, int atraso)> _pecas =
            new List<(RotateTransform, RotateTransform, int)>();
        private DateTime _inicio;
        private bool _animando;

        /// <summary>
        /// Efeito "gradativo" do HTML (cópias que seguem atrás). Desligado: a Cadari escolheu o efeito simples.
        /// </summary>
        public static bool Gradativo { get; set; } = false;

        /// <summary>Monta o desenho.</summary>
        public MarcaCarregando()
        {
            Stretch = Stretch.Uniform;
            var tela = new Canvas { Width = 76, Height = 124, ClipToBounds = false };
            var geoCima = Geometry.Parse(ArcoCima);
            var geoBaixo = Geometry.Parse(ArcoBaixo);
            geoCima.Freeze();
            geoBaixo.Freeze();

            // Efeito simples (padrão Cadari): só o S. Com Gradativo, cópias atrasadas ficam por baixo.
            for (var k = Gradativo ? Opacidades.Length : 0; k >= 0; k--)
            {
                var opacidade = k == 0 ? 1.0 : Opacidades[k - 1];
                var rCima = new RotateTransform(0, 47.70 - 10, 108.92 - 72);
                var rBaixo = new RotateTransform(0, 46.87 - 10, 157.83 - 72);

                var cima = new Path { Data = geoCima, StrokeThickness = 15.9375, Opacity = opacidade };
                cima.SetResourceReference(Shape.StrokeProperty, "Marca");
                cima.RenderTransform = Grupo(15.36 - 10, 76.58 - 72, rCima);

                var baixo = new Path { Data = geoBaixo, Fill = new SolidColorBrush(Color.FromRgb(0xBC, 0xA9, 0x85)), Opacity = opacidade };
                baixo.RenderTransform = Grupo(14.53 - 10, 130.03 - 72, rBaixo);

                tela.Children.Add(cima);
                tela.Children.Add(baixo);
                _pecas.Add((rCima, rBaixo, k));
            }

            Child = tela;
            Loaded += (s, e) => Iniciar();
            Unloaded += (s, e) => Parar();
            IsVisibleChanged += (s, e) => { if (IsVisible) Iniciar(); else Parar(); };
        }

        private static Transform Grupo(double dx, double dy, RotateTransform giro)
        {
            var g = new TransformGroup();
            g.Children.Add(new TranslateTransform(dx, dy));
            g.Children.Add(giro);
            return g;
        }

        private void Iniciar()
        {
            if (_animando || !IsVisible) return;
            _animando = true;
            _inicio = DateTime.UtcNow;
            CompositionTarget.Rendering += Quadro;
        }

        private void Parar()
        {
            if (!_animando) return;
            _animando = false;
            CompositionTarget.Rendering -= Quadro;
        }

        private void Quadro(object sender, EventArgs e)
        {
            var segundos = (DateTime.UtcNow - _inicio).TotalSeconds;
            foreach (var (cima, baixo, atraso) in _pecas)
            {
                var a = Angulo(segundos - atraso * Atraso);
                cima.Angle = a;
                baixo.Angle = a;
            }
        }

        /// <summary>Ângulo no instante: seno suave entrando e saindo, depois pausa.</summary>
        private static double Angulo(double t)
        {
            t = ((t % Ciclo) + Ciclo) % Ciclo;
            var x = Math.Min(t / Giro, 1);
            return 360 * (-(Math.Cos(Math.PI * x) - 1) / 2);
        }
    }
}
