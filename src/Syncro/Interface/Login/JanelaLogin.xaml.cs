using System;
using System.Threading.Tasks;
using System.Windows;
using Syncro.Nucleo.Usuarios;

namespace Syncro.Interface.Login
{
    /// <summary>
    /// Tela de login e criação de conta. Só cuida da tela; as regras ficam em <see cref="ServicoAutenticacao"/>.
    /// Ao entrar com sucesso, <see cref="Usuario"/> fica preenchido e a janela fecha com DialogResult = true.
    /// </summary>
    public partial class JanelaLogin
    {
        private static readonly TimeSpan TempoMinimoCarregando = TimeSpan.FromMilliseconds(900);
        private readonly ServicoAutenticacao _servico;

        /// <summary>Cria a tela.</summary>
        /// <param name="servico">Regras de login.</param>
        /// <param name="modoProvisorio">Base de e-mails ainda não configurada (aceita o domínio da Cadari).</param>
        /// <param name="ultimoEmail">E-mail para já vir preenchido.</param>
        public JanelaLogin(ServicoAutenticacao servico, bool modoProvisorio, string ultimoEmail)
        {
            InitializeComponent();
            _servico = servico;
            EmailEntrar.Text = ultimoEmail ?? "";
            RotuloSenha.Text = $"Senha (mínimo {ServicoAutenticacao.TamanhoMinimoSenha} caracteres)";
            if (modoProvisorio)
                AvisoBase.Text = $"Por enquanto qualquer e-mail {BaseEmailsCadari.DominioCadari} pode criar conta. A base de e-mails do TI entra depois.";
            Loaded += (s, e) => (string.IsNullOrEmpty(EmailEntrar.Text) ? (UIElement)EmailEntrar : SenhaEntrar).Focus();
        }

        /// <summary>Conta que entrou.</summary>
        public Usuario Usuario { get; private set; }

        /// <summary>Se a pessoa quer continuar conectada neste computador.</summary>
        public bool Manter => ManterConectado.IsChecked == true;

        private async void Entrar_Click(object sender, RoutedEventArgs e)
        {
            var email = EmailEntrar.Text;
            var senha = SenhaEntrar.Password;
            var r = await Processar("Entrando", () => _servico.Entrar(email, senha));
            if (r.Ok) Concluir(r.Usuario);
            else Erro(ErroEntrar, r.Mensagem, PainelEntrar);
        }

        private async void Criar_Click(object sender, RoutedEventArgs e)
        {
            var nome = NomeCriar.Text;
            var email = EmailCriar.Text;
            var senha = SenhaCriar.Password;
            var confirmar = ConfirmarCriar.Password;
            var r = await Processar("Criando conta", () => _servico.CriarConta(nome, email, senha, confirmar));
            if (r.Ok) Concluir(r.Usuario);
            else Erro(ErroCriar, r.Mensagem, PainelCriar);
        }

        /// <summary>Mostra o carregamento enquanto a regra roda fora da thread da tela.</summary>
        private async Task<ResultadoAutenticacao> Processar(string texto, Func<ResultadoAutenticacao> acao)
        {
            TextoCarregando.Text = texto.ToUpperInvariant();
            PainelEntrar.Visibility = PainelCriar.Visibility = Visibility.Collapsed;
            PainelCarregando.Visibility = Visibility.Visible;
            try
            {
                var minimo = Task.Delay(TempoMinimoCarregando);
                var tarefa = Task.Run(acao);
                await Task.WhenAll(minimo, tarefa);
                return tarefa.Result;
            }
            catch (Exception ex)
            {
                return ResultadoAutenticacao.Falha("Não foi possível acessar as contas: " + ex.Message);
            }
            finally
            {
                PainelCarregando.Visibility = Visibility.Collapsed;
            }
        }

        private void Concluir(Usuario usuario)
        {
            Usuario = usuario;
            DialogResult = true;
        }

        private static void Erro(System.Windows.Controls.TextBlock alvo, string mensagem, UIElement painel)
        {
            painel.Visibility = Visibility.Visible;
            alvo.Text = mensagem;
            alvo.Visibility = Visibility.Visible;
        }

        private void IrParaCriar_Click(object sender, RoutedEventArgs e)
        {
            PainelEntrar.Visibility = Visibility.Collapsed;
            PainelCriar.Visibility = Visibility.Visible;
            ErroCriar.Visibility = Visibility.Collapsed;
            if (string.IsNullOrEmpty(EmailCriar.Text)) EmailCriar.Text = EmailEntrar.Text;
            BotaoEntrar.IsDefault = false;
            BotaoCriar.IsDefault = true;
            NomeCriar.Focus();
        }

        private void IrParaEntrar_Click(object sender, RoutedEventArgs e)
        {
            PainelCriar.Visibility = Visibility.Collapsed;
            PainelEntrar.Visibility = Visibility.Visible;
            ErroEntrar.Visibility = Visibility.Collapsed;
            BotaoCriar.IsDefault = false;
            BotaoEntrar.IsDefault = true;
            if (!string.IsNullOrEmpty(EmailCriar.Text)) EmailEntrar.Text = EmailCriar.Text;
            SenhaEntrar.Focus();
        }
    }
}
