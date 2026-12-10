using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shell;

namespace Syncro.Interface.Tema
{
    /// <summary>Dicionário de estilos (Estilos.xaml).</summary>
    public partial class Estilos : ResourceDictionary
    {
        /// <summary>Carrega os estilos.</summary>
        public Estilos() { InitializeComponent(); }
    }

    /// <summary>Comandos da barra de título.</summary>
    public static class ComandosJanela
    {
        /// <summary>Troca o tema (parâmetro: Claro, Escuro ou Azul).</summary>
        public static readonly RoutedUICommand Tema = new RoutedUICommand("Tema", "Tema", typeof(ComandosJanela));

        /// <summary>Maximiza ou restaura.</summary>
        public static readonly RoutedUICommand AlternarMaximizar = new RoutedUICommand("Maximizar", "AlternarMaximizar", typeof(ComandosJanela));
    }

    /// <summary>Nome do tema atual, observável, para destacar a bolinha certa na barra de título.</summary>
    public sealed class EstadoTema : INotifyPropertyChanged
    {
        /// <summary>Instância única.</summary>
        public static EstadoTema Instancia { get; } = new EstadoTema();

        private EstadoTema() { GerenciadorTema.Mudou += _ => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Nome))); }

        /// <summary>Nome do tema atual.</summary>
        public string Nome => GerenciadorTema.Atual.ToString();

        /// <inheritdoc />
        public event PropertyChangedEventHandler PropertyChanged;
    }

    /// <summary>Verdadeiro quando os dois valores são iguais (como texto).</summary>
    public sealed class IgualConversor : IMultiValueConverter
    {
        /// <summary>Instância única.</summary>
        public static IgualConversor Instancia { get; } = new IgualConversor();

        /// <inheritdoc />
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
            values.Length == 2 && string.Equals(values[0]?.ToString(), values[1]?.ToString(), StringComparison.OrdinalIgnoreCase);

        /// <inheritdoc />
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    /// <summary>Inverte um bool (ex.: PodeEditar → IsReadOnly).</summary>
    public sealed class InverterConversor : IValueConverter
    {
        /// <summary>Instância única.</summary>
        public static InverterConversor Instancia { get; } = new InverterConversor();

        /// <inheritdoc />
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => !(value is bool b && b);

        /// <inheritdoc />
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => !(value is bool b && b);
    }

    /// <summary>Converte bool em Visibility (verdadeiro = visível; parâmetro "inverter" inverte).</summary>
    public sealed class VisivelConversor : IValueConverter
    {
        /// <summary>Instância única.</summary>
        public static VisivelConversor Instancia { get; } = new VisivelConversor();

        /// <inheritdoc />
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var v = value is bool b && b;
            if ((parameter as string) == "inverter") v = !v;
            return v ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <inheritdoc />
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    /// <summary>
    /// Base de toda janela do Syncro: barra de título própria e minimalista (símbolo, título,
    /// bolinhas de tema, minimizar, maximizar, fechar), tema aplicado e dono = janela do Revit.
    /// </summary>
    public class JanelaSyncro : Window
    {
        /// <summary>Prepara estilo, tema e comandos.</summary>
        public JanelaSyncro()
        {
            GerenciadorTema.Registrar(this);
            Style = (Style)FindResource("EstiloJanela");
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            UseLayoutRounding = true;

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 44,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false,
            });

            CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (s, e) => Close()));
            CommandBindings.Add(new CommandBinding(SystemCommands.MinimizeWindowCommand, (s, e) => SystemCommands.MinimizeWindow(this)));
            CommandBindings.Add(new CommandBinding(ComandosJanela.AlternarMaximizar, (s, e) =>
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized));
            CommandBindings.Add(new CommandBinding(ComandosJanela.Tema, (s, e) =>
                GerenciadorTema.Aplicar(Paleta.Ler(e.Parameter as string))));

            KeyDown += (s, e) => { if (e.Key == Key.Escape && FecharComEsc) Close(); };
        }

        /// <summary>Alguma janela do Syncro acabou de aparecer (fecha o carregamento que estava esperando por ela).</summary>
        public static event Action Mostrada;

        /// <inheritdoc />
        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);
            try { Mostrada?.Invoke(); } catch { /* só visual */ }
        }

        /// <summary>
        /// Carregamento do Syncro enquanto <paramref name="trabalho"/> roda: aparece só se passar de meio segundo
        /// e some quando o trabalho termina ou quando outra janela do Syncro (pergunta, mensagem) aparece.
        /// </summary>
        public static void ComCarregamento(string texto, IntPtr dono, Action trabalho)
        {
            var tela = Carregamento.TelaCarregamento.MostrarSeDemorar(texto, dono);
            void Fechar() => tela.Dispose();
            Mostrada += Fechar;
            try { trabalho(); }
            finally
            {
                Mostrada -= Fechar;
                tela.Dispose();
            }
        }

        /// <summary>Alça da janela (para centralizar o carregamento nela).</summary>
        public IntPtr Alca => new WindowInteropHelper(this).Handle;

        /// <summary>Fecha a janela com Esc (padrão: sim).</summary>
        public bool FecharComEsc { get; set; } = true;

        /// <summary>Define a janela do Revit como dona (fica na frente dela e centraliza nela).</summary>
        public JanelaSyncro ComDono(IntPtr janelaRevit)
        {
            if (janelaRevit != IntPtr.Zero) new WindowInteropHelper(this) { Owner = janelaRevit };
            return this;
        }

        /// <summary>Mostra uma mensagem simples no tema do Syncro.</summary>
        public void Avisar(string mensagem, string titulo = "Syncro") => Mensagem.Mostrar(this, titulo, mensagem);

        // ------------------------------------------------------------------ sem travar o Revit

        private static readonly List<JanelaSyncro> Abertas = new List<JanelaSyncro>();

        /// <summary>Documento em que a janela trabalha (para fechar quando o projeto fecha).</summary>
        public Autodesk.Revit.DB.Document Documento { get; set; }

        /// <summary>Id da ferramenta (uma janela por ferramenta).</summary>
        public string Ferramenta { get; set; }

        /// <summary>A janela está fechando porque o projeto dela está fechando (não perguntar nada).</summary>
        public bool FechandoComDocumento { get; private set; }

        /// <summary>A janela está aberta sem travar o Revit.</summary>
        public bool SemTravar { get; private set; }

        /// <summary>
        /// Executa uma ação que usa a API do Revit. Em janela modal (ou já dentro de um comando/evento),
        /// roda na hora; em janela sem travar, vai para a fila do Revit e roda assim que ele estiver livre.
        /// Pode atualizar a tela e abrir mensagens: roda na mesma thread das janelas.
        /// </summary>
        protected void NoRevit(Action acao)
        {
            void Protegida()
            {
                var problema = ProblemaDocumento();
                if (problema != null)
                {
                    Mensagem.Mostrar(this, "Projeto diferente", problema);
                    return;
                }
                try { ComCarregamento("Processando", Alca, acao); }
                catch (Exception ex) { Mensagem.Mostrar(this, "Não foi possível concluir", ex.Message); }
            }
            if (!SemTravar) Protegida();
            else Infra.ExecutorRevit.Executar(Protegida);
        }

        /// <summary>
        /// A ação na fila só roda no projeto da janela, e com ele ativo no Revit (padrão: sim).
        /// Desligar em ferramentas que trabalham em vários projetos abertos (ex.: Exportar folhas).
        /// </summary>
        public bool ExigeDocumentoAtivo { get; set; } = true;

        /// <summary>
        /// Confere, antes de usar a API, se o projeto da janela ainda está aberto e (se exigido) ativo.
        /// Entre o clique e a execução da fila a pessoa pode ter trocado de projeto ou fechado o projeto;
        /// sem essa conferência a alteração cairia no projeto errado. Devolve o motivo, ou nulo se pode seguir.
        /// </summary>
        public string ProblemaDocumento()
        {
            var doc = Documento;
            if (doc == null || !SemTravar) return null;
            if (!doc.IsValidObject) return "O projeto desta janela foi fechado. Feche a janela e abra a ferramenta de novo.";
            if (!ExigeDocumentoAtivo) return null;
            Autodesk.Revit.DB.Document ativo = null;
            try { ativo = Infra.ExecutorRevit.App?.ActiveUIDocument?.Document; }
            catch { /* sem documento ativo */ }
            if (ativo == null || ativo.Equals(doc)) return null;
            return $"Esta janela trabalha em \"{doc.Title}\", mas o projeto ativo no Revit é \"{ativo.Title}\". Volte para \"{doc.Title}\" e tente de novo.";
        }

        /// <summary>Mostra a janela sem travar o Revit e registra como aberta.</summary>
        public void MostrarSemTravar()
        {
            SemTravar = true;
            lock (Abertas) Abertas.Add(this);
            Closed += (s, e) => { lock (Abertas) Abertas.Remove(this); };
            Show();
        }

        /// <summary>Janela já aberta da ferramenta, se houver (traz para a frente).</summary>
        public static JanelaSyncro AtivarExistente(string ferramenta)
        {
            JanelaSyncro j;
            lock (Abertas) j = Abertas.FirstOrDefault(x => x.Ferramenta == ferramenta);
            if (j == null) return null;
            if (j.WindowState == WindowState.Minimized) j.WindowState = WindowState.Normal;
            j.Activate();
            return j;
        }

        /// <summary>Fecha as janelas sem travar que trabalham no documento (chamado quando o projeto fecha).</summary>
        public static void FecharDoDocumento(Autodesk.Revit.DB.Document doc)
        {
            List<JanelaSyncro> lista;
            lock (Abertas) lista = Abertas.Where(j => j.Documento != null && j.Documento.IsValidObject && j.Documento.Equals(doc)).ToList();
            foreach (var j in lista)
            {
                j.FechandoComDocumento = true;
                j.Close();
            }
        }
    }
}
