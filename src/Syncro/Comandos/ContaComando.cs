using System.Windows;
using System.Windows.Controls;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Comandos
{
    /// <summary>Mostra quem está conectado, permite trocar o tema e sair da conta.</summary>
    [Transaction(TransactionMode.Manual)]
    public class ContaComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "conta",
            Nome = "Conta",
            Versao = "0.2.0",
            Autor = "Henrique Viana",
            Descricao = "Entrar, ver quem está conectado, trocar o tema das janelas ou sair da conta do Syncro.",
            Painel = "Syncro",
            VersoesRevit = "2022-2026",
            Icone = "conta",
        };

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var sessao = SessaoSyncro.Atual;
            var janela = new JanelaSyncro { Title = "Conta", Width = 400, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize };
            janela.ComDono(dados.Application.MainWindowHandle);

            var p = new StackPanel { Margin = new Thickness(24) };
            var nome = Texto(sessao.Nome, "TextoTitulo");
            p.Children.Add(nome);
            p.Children.Add(Texto(sessao.Email, "TextoSubtitulo"));
            var sigla = Texto("Sigla: " + (sessao.Sigla ?? ""), "TextoMeta", new Thickness(0, 4, 0, 0));
            p.Children.Add(sigla);
            var editar = new Button { Content = "Editar nome completo", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0),
                ToolTip = "Nome usado no CA_Autor da Família; a sigla (iniciais) vai para o log do Syncro" };
            editar.Click += (s, e) =>
            {
                var novo = Mensagem.PerguntarTexto(janela, "Nome completo", "Nome completo, como deve aparecer no CA_Autor da Família. A sigla é gerada pelas iniciais (ex.: HVLO).", sessao.Nome);
                if (novo == null) return;
                SessaoSyncro.AtualizarNome(novo);
                nome.Text = SessaoSyncro.Atual.Nome;
                sigla.Text = "Sigla: " + SessaoSyncro.Atual.Sigla;
            };
            p.Children.Add(editar);
            p.Children.Add(new Separator());
            p.Children.Add(Texto("TEMA DAS JANELAS", "TextoSecao"));

            var trilho = new Border();
            trilho.SetResourceReference(FrameworkElement.StyleProperty, "TrilhoSegmentado");
            var opcoes = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var t in new[] { TemaSyncro.Claro, TemaSyncro.Escuro, TemaSyncro.Azul })
            {
                var r = new RadioButton { Content = t.ToString(), GroupName = "tema", IsChecked = GerenciadorTema.Atual == t };
                r.SetResourceReference(FrameworkElement.StyleProperty, "Segmento");
                var tema = t;
                r.Checked += (s, e) => GerenciadorTema.Aplicar(tema);
                opcoes.Children.Add(r);
            }
            trilho.Child = opcoes;
            p.Children.Add(trilho);
            p.Children.Add(Texto($"Syncro {Contexto.VersaoSyncro} · Revit {Contexto.VersaoRevit}", "TextoMeta", new Thickness(0, 20, 0, 0)));

            var sair = false;
            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
            var bSair = new Button { Content = "Sair da conta", Margin = new Thickness(0, 0, 8, 0) };
            bSair.Click += (s, e) => { sair = true; janela.Close(); };
            var bFechar = new Button { Content = "Fechar", IsDefault = true };
            bFechar.SetResourceReference(FrameworkElement.StyleProperty, "BotaoPrimario");
            bFechar.Click += (s, e) => janela.Close();
            botoes.Children.Add(bSair);
            botoes.Children.Add(bFechar);
            p.Children.Add(botoes);

            janela.Content = p;
            janela.ShowDialog();

            if (sair)
            {
                SessaoSyncro.Sair();
                return ResultadoComando.Sucesso("Saiu da conta");
            }
            return ResultadoComando.Sucesso();
        }

        private static TextBlock Texto(string texto, string estilo, Thickness? margem = null)
        {
            var t = new TextBlock { Text = texto };
            t.SetResourceReference(FrameworkElement.StyleProperty, estilo);
            if (margem.HasValue) t.Margin = margem.Value;
            return t;
        }
    }
}
