using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Syncro.Infra;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Configuracao;

namespace Syncro.Interface
{
    /// <summary>
    /// Barra de perfis reutilizável: lista de perfis da ferramenta (locais e da rede), Salvar e Excluir.
    /// Escolher um perfil na lista aplica as configurações na tela.
    /// </summary>
    public sealed class BarraPerfis : StackPanel
    {
        private readonly string _ferramenta;
        private readonly Func<Dictionary<string, string>> _coletar;
        private readonly Action<Perfil> _aplicar;
        private readonly RepositorioPerfis _repositorio;
        private readonly ComboBox _lista = new ComboBox { MaxDropDownHeight = 360 };
        private bool _carregando;

        /// <summary>Cria a barra.</summary>
        /// <param name="ferramenta">Id da ferramenta (pasta dos perfis).</param>
        /// <param name="coletar">Lê as configurações atuais da tela.</param>
        /// <param name="aplicar">Aplica um perfil na tela.</param>
        public BarraPerfis(string ferramenta, Func<Dictionary<string, string>> coletar, Action<Perfil> aplicar)
        {
            _ferramenta = ferramenta;
            _coletar = coletar;
            _aplicar = aplicar;
            _repositorio = new RepositorioPerfis(ConfiguracaoSyncro.PastaPerfis, Contexto.Configuracao.PastaPerfisRede);

            var titulo = new TextBlock { Text = "PERFIL" };
            titulo.SetResourceReference(StyleProperty, "TextoSecao");
            Children.Add(titulo);

            var linha = new DockPanel();
            var excluir = new Button { Content = "Excluir", Margin = new Thickness(6, 0, 0, 0), ToolTip = "Exclui o perfil escolhido (perfis da rede não são excluídos daqui)" };
            var salvar = new Button { Content = "Salvar", Margin = new Thickness(6, 0, 0, 0), ToolTip = "Salva as configurações atuais com um nome" };
            DockPanel.SetDock(excluir, Dock.Right);
            DockPanel.SetDock(salvar, Dock.Right);
            linha.Children.Add(excluir);
            linha.Children.Add(salvar);
            linha.Children.Add(_lista);
            Children.Add(linha);

            salvar.Click += (s, e) => Salvar();
            excluir.Click += (s, e) => Excluir();
            _lista.SelectionChanged += (s, e) =>
            {
                if (_carregando || !(_lista.SelectedItem is Perfil p)) return;
                _aplicar(p);
            };
            Carregar(null);
        }

        private void Carregar(string selecionar)
        {
            _carregando = true;
            var perfis = _repositorio.Listar(_ferramenta);
            _lista.ItemsSource = perfis;
            _lista.SelectedItem = perfis.FirstOrDefault(p => p.Nome == selecionar);
            _lista.ToolTip = perfis.Count == 0 ? "Nenhum perfil salvo ainda" : "Escolha um perfil para aplicar as configurações";
            _carregando = false;
        }

        private void Salvar()
        {
            var dono = Window.GetWindow(this);
            var atual = (_lista.SelectedItem as Perfil)?.Nome ?? "";
            var nome = Mensagem.PerguntarTexto(dono, "Salvar perfil", "Nome do perfil (ex.: Entrega PCI - PDF e DWG). Mesmo nome substitui o perfil.", atual);
            if (nome == null) return;
            try
            {
                _repositorio.Salvar(new Perfil
                {
                    Nome = nome,
                    Ferramenta = _ferramenta,
                    Autor = SessaoSyncro.Atual?.Email ?? Environment.UserName,
                    Valores = _coletar(),
                });
                Carregar(nome);
            }
            catch (Exception ex)
            {
                Mensagem.Mostrar(dono, "Não foi possível salvar", ex.Message);
            }
        }

        private void Excluir()
        {
            var dono = Window.GetWindow(this);
            if (!(_lista.SelectedItem is Perfil p)) { Mensagem.Mostrar(dono, "Perfis", "Escolha o perfil na lista."); return; }
            if (p.DaRede) { Mensagem.Mostrar(dono, "Perfil da rede", "Perfis da pasta da rede só podem ser apagados na própria pasta."); return; }
            if (!Mensagem.Confirmar(dono, "Excluir perfil", $"Excluir o perfil \"{p.Nome}\"?", "Excluir")) return;
            _repositorio.Excluir(_ferramenta, p.Nome);
            Carregar(null);
        }
    }
}
