using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Exportacao;
using Syncro.Nucleo.Planilhas;

namespace Syncro.Interface
{
    /// <summary>
    /// Fila da exportação: um item por arquivo, com Situação (Gerado ou Falha e o motivo).
    /// Permite repetir só as falhas, salvar o relatório em .xlsx e abrir a pasta.
    /// </summary>
    public sealed class ResultadoExportacaoJanela : JanelaSyncro
    {
        private readonly List<ItemResultado> _itens;
        private readonly string _pasta;
        private readonly Func<IList<ItemResultado>, ResultadoExportacao> _repetir;
        private readonly DataGrid _grade = new DataGrid { IsReadOnly = true };
        private readonly CheckBox _soFalhas = new CheckBox { Content = "Só falhas", VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _resumo = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _botaoRepetir = new Button { Content = "Repetir falhas", Margin = new Thickness(0, 0, 8, 0) };

        private int _dialogos;

        /// <summary>Total de arquivos gerados (inclui os que deram certo ao repetir).</summary>
        public int Gerados => _itens.Count(i => i.Ok);

        /// <summary>Total de falhas que restaram.</summary>
        public int Falhas => _itens.Count(i => !i.Ok);

        /// <summary>Cria a tela.</summary>
        /// <param name="resultado">Resultado da exportação.</param>
        /// <param name="pasta">Pasta de destino (para Abrir pasta).</param>
        /// <param name="repetir">Exporta de novo os itens informados e devolve o novo resultado.</param>
        public ResultadoExportacaoJanela(ResultadoExportacao resultado, string pasta, Func<IList<ItemResultado>, ResultadoExportacao> repetir)
        {
            Title = "Resultado da exportação";
            Width = 1000;
            Height = 600;
            MinWidth = 760;
            MinHeight = 420;
            _itens = resultado.Itens.ToList();
            _dialogos = resultado.DialogosRespondidos?.Count ?? 0;
            _pasta = pasta;
            _repetir = repetir;

            _grade.Columns.Add(Coluna("PROJETO", "Projeto", 1.2));
            _grade.Columns.Add(Coluna("FOLHA", "Folha", 1.2));
            _grade.Columns.Add(Coluna("FORMATO", "Formato", 0.7));
            _grade.Columns.Add(Coluna("SITUAÇÃO", "Situacao", 2));
            _grade.Columns.Add(Coluna("ARQUIVO", "Arquivo", 3));
            _grade.MouseDoubleClick += (s, e) => AbrirSelecionado();
            _soFalhas.Checked += (s, e) => Atualizar();
            _soFalhas.Unchecked += (s, e) => Atualizar();
            _botaoRepetir.Click += (s, e) => Repetir();

            Content = Montar();
            if (_itens.Any(i => !i.Ok)) _soFalhas.IsChecked = true;
            Atualizar();
        }

        private static DataGridTextColumn Coluna(string titulo, string campo, double peso) =>
            new DataGridTextColumn { Header = titulo, Binding = new Binding(campo), Width = new DataGridLength(peso, DataGridLengthUnitType.Star) };

        private UIElement Montar()
        {
            var raiz = new DockPanel();

            var rodape = new Border { Padding = new Thickness(20, 12, 20, 12), BorderThickness = new Thickness(0, 1, 0, 0) };
            rodape.SetResourceReference(Border.BackgroundProperty, "Surface");
            rodape.SetResourceReference(Border.BorderBrushProperty, "Line");
            DockPanel.SetDock(rodape, Dock.Bottom);
            var linha = new DockPanel();
            var botoes = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(botoes, Dock.Right);
            var relatorio = new Button { Content = "Salvar relatório", Margin = new Thickness(0, 0, 8, 0) };
            relatorio.Click += (s, e) => SalvarRelatorio();
            var abrir = new Button { Content = "Abrir pasta", Margin = new Thickness(0, 0, 8, 0) };
            abrir.Click += (s, e) => AbrirPasta(_pasta);
            var fechar = new Button { Content = "Fechar", IsCancel = true, IsDefault = true };
            fechar.SetResourceReference(StyleProperty, "BotaoPrimario");
            fechar.Click += (s, e) => Close();
            botoes.Children.Add(_botaoRepetir);
            botoes.Children.Add(relatorio);
            botoes.Children.Add(abrir);
            botoes.Children.Add(fechar);
            linha.Children.Add(botoes);
            _resumo.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            linha.Children.Add(_resumo);
            rodape.Child = linha;
            raiz.Children.Add(rodape);

            var corpo = new DockPanel { Margin = new Thickness(20, 16, 20, 16) };
            var topo = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(topo, Dock.Top);
            DockPanel.SetDock(_soFalhas, Dock.Right);
            topo.Children.Add(_soFalhas);
            var dica = new TextBlock { Text = "Duplo clique abre o arquivo. Falhas comuns: arquivo aberto em outro programa, pasta sem permissão, folha vazia.", VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            dica.SetResourceReference(StyleProperty, "TextoMeta");
            topo.Children.Add(dica);
            corpo.Children.Add(topo);
            corpo.Children.Add(_grade);
            raiz.Children.Add(corpo);
            return raiz;
        }

        private void Atualizar()
        {
            _grade.ItemsSource = _soFalhas.IsChecked == true ? _itens.Where(i => !i.Ok).ToList() : _itens.ToList();
            var falhas = Falhas;
            _resumo.Text = $"{Gerados} arquivo(s) gerado(s), {falhas} falha(s)."
                + (_dialogos > 0 ? $" {_dialogos} aviso(s) do Revit respondido(s) automaticamente (detalhe no log)." : "");
            _botaoRepetir.IsEnabled = falhas > 0;
        }

        private void Repetir()
        {
            var falhas = _itens.Where(i => !i.Ok).ToList();
            if (falhas.Count == 0) return;
            ResultadoExportacao novo;
            try { novo = _repetir(falhas); }
            catch (Exception ex) { Avisar("Não foi possível repetir: " + ex.Message); return; }
            _dialogos += novo.DialogosRespondidos?.Count ?? 0;

            // Troca cada item que falhou pelo resultado novo do mesmo arquivo.
            var porArquivo = novo.Itens.GroupBy(i => i.Arquivo, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);
            for (var k = 0; k < _itens.Count; k++)
                if (!_itens[k].Ok && porArquivo.TryGetValue(_itens[k].Arquivo, out var r)) _itens[k] = r;
            Atualizar();
        }

        private void SalvarRelatorio()
        {
            var caminho = Dialogos.SalvarPlanilha("Relatorio de exportacao " + DateTime.Now.ToString("yyyy-MM-dd HHmm"));
            if (caminho == null) return;
            try
            {
                var r = new ResultadoExportacao();
                foreach (var i in _itens) r.Itens.Add(i);
                PlanilhaXlsx.Escrever(caminho, new[] { VariaveisExportacao.Relatorio(r) });
                _resumo.Text += " Relatório salvo.";
            }
            catch (Exception ex)
            {
                Avisar("Não foi possível salvar o relatório: " + ex.Message);
            }
        }

        private void AbrirSelecionado()
        {
            if (!(_grade.SelectedItem is ItemResultado i)) return;
            if (i.Ok && File.Exists(i.Arquivo)) Process.Start(new ProcessStartInfo(i.Arquivo) { UseShellExecute = true });
            else AbrirPasta(Path.GetDirectoryName(i.Arquivo));
        }

        private static void AbrirPasta(string pasta)
        {
            if (!string.IsNullOrEmpty(pasta) && Directory.Exists(pasta))
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + pasta + "\"") { UseShellExecute = true });
        }
    }
}
