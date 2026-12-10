using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using Autodesk.Revit.DB;
using Syncro.Nucleo.Planilhas;
using Syncro.Interface.Tema;
using Syncro.Revit;

namespace Syncro.Interface.Folhas
{
    /// <summary>Tabela do Excel: lê uma aba de planilha e desenha a tabela numa vista de desenho.</summary>
    public partial class TabelaExcelJanela
    {
        private const int LinhasPrevia = 200;
        private readonly Document _doc;

        /// <summary>Vista gerada (para abrir depois de fechar a janela).</summary>
        public ViewDrafting VistaGerada { get; private set; }

        /// <summary>Cria a tela.</summary>
        public TabelaExcelJanela(Document doc)
        {
            InitializeComponent();
            _doc = doc;
            var tipos = TabelaDesenho.TiposTexto(doc);
            ComboTexto.ItemsSource = tipos;
            ComboTextoCabecalho.ItemsSource = tipos;
            ComboTexto.SelectedIndex = tipos.Count > 0 ? 0 : -1;
            ComboTextoCabecalho.SelectedIndex = ComboTexto.SelectedIndex;
            CarregarVinculos();
        }

        private void Escolher_Click(object sender, RoutedEventArgs e)
        {
            var caminho = Dialogos.AbrirPlanilha();
            if (caminho == null) return;
            try
            {
                ComboAba.ItemsSource = PlanilhaXlsx.Ler(caminho);
                ComboAba.SelectedIndex = 0;
                Arquivo.Text = caminho;
                Arquivo.ToolTip = caminho;
            }
            catch (Exception ex)
            {
                Avisar("Não foi possível ler a planilha: " + ex.Message);
            }
        }

        private void Aba_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (!(ComboAba.SelectedItem is AbaPlanilha aba)) return;
            NomeVista.Text = $"Tabela - {Path.GetFileNameWithoutExtension(Arquivo.Text)} - {aba.Nome}";
            var tabela = new DataTable();
            var colunas = aba.Linhas.Count == 0 ? 0 : aba.Linhas.Max(l => l.Count);
            for (var c = 0; c < colunas; c++) tabela.Columns.Add(PlanilhaXlsx.Coluna(c));
            foreach (var l in aba.Linhas.Take(LinhasPrevia))
                tabela.Rows.Add(Enumerable.Range(0, colunas).Select(c => (object)(c < l.Count ? l[c] : "")).ToArray());
            Previa.ItemsSource = tabela.DefaultView;
            Status.Text = $"{aba.Linhas.Count} linha(s), {colunas} coluna(s)." + (aba.Linhas.Count > LinhasPrevia ? $" Prévia mostra as {LinhasPrevia} primeiras." : "");
        }

        private void Gerar_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!(ComboAba.SelectedItem is AbaPlanilha aba)) { Avisar("Escolha a planilha e a aba."); return; }
                if (!(ComboTexto.SelectedItem is TextNoteType texto)) { Avisar("O projeto não tem tipos de texto."); return; }
                var nome = (NomeVista.Text ?? "").Trim();
                if (nome.Length == 0) { Avisar("Informe o nome da vista."); return; }

                try
                {
                    using (var t = new TransacaoSyncro(_doc, "Syncro: Tabela do Excel"))
                    {
                        t.Start();
                        VistaGerada = TabelaDesenho.Gerar(_doc, aba.Linhas, new OpcoesTabela
                        {
                            NomeVista = nome,
                            TipoTexto = texto.Id,
                            TipoTextoCabecalho = (ComboTextoCabecalho.SelectedItem as TextNoteType)?.Id,
                            PrimeiraLinhaCabecalho = Cabecalho.IsChecked == true,
                            Arquivo = Arquivo.Text,
                            Aba = aba.Nome,
                            Automatico = Automatico.IsChecked == true,
                        });
                        t.Commit();
                    }
                    new Autodesk.Revit.UI.UIDocument(_doc).RequestViewChange(VistaGerada);
                Status.Text = $"Vista \"{nome}\" gerada, vinculada à planilha e aberta no Revit.";
                    CarregarVinculos();
                }
                catch (Exception ex)
                {
                    Avisar("Não foi possível gerar a tabela: " + ex.Message);
                }
            });
        }

        // ================================================================= tabelas vinculadas

        /// <summary>Linha da aba Tabelas vinculadas.</summary>
        public sealed class ItemVinculo : ModeloNotificavel
        {
            private bool _marcado;
            private bool _automatico;
            private string _situacao;

            /// <summary>Vista de desenho.</summary>
            public ViewDrafting VistaRevit { get; set; }

            /// <summary>Vínculo lido da vista.</summary>
            public VinculoTabela Vinculo { get; set; }

            /// <summary>Nome da vista.</summary>
            public string Vista => VistaRevit.Name;

            /// <summary>Aba da planilha.</summary>
            public string Aba => Vinculo.Aba;

            /// <summary>Caminho da planilha.</summary>
            public string Arquivo => Vinculo.Arquivo;

            /// <summary>Situação (atualizada, planilha mudou, arquivo não encontrado ou resultado da última ação).</summary>
            public string Situacao { get => _situacao; set => Definir(ref _situacao, value); }

            /// <summary>Marcado.</summary>
            public bool Marcado { get => _marcado; set => Definir(ref _marcado, value); }

            /// <summary>Atualizar sozinho ao abrir o projeto (gravado na hora em que muda).</summary>
            public bool Automatico
            {
                get => _automatico;
                set
                {
                    if (!Definir(ref _automatico, value)) return;
                    MudouAutomatico?.Invoke(this);
                }
            }

            /// <summary>Avisado quando a opção Automático muda.</summary>
            public Action<ItemVinculo> MudouAutomatico { get; set; }

            /// <summary>Define o automático sem disparar a gravação.</summary>
            public void IniciarAutomatico(bool valor) => _automatico = valor;
        }

        private List<ItemVinculo> _vinculos = new List<ItemVinculo>();

        private void CarregarVinculos()
        {
            _vinculos = VinculoTabela.Todas(_doc).Select(x =>
            {
                var item = new ItemVinculo { VistaRevit = x.vista, Vinculo = x.vinculo, Situacao = x.vinculo.Situacao };
                item.IniciarAutomatico(x.vinculo.Automatico);
                item.MudouAutomatico = GravarAutomatico;
                return item;
            }).ToList();
            GradeVinculos.ItemsSource = _vinculos;
        }

        private void GravarAutomatico(ItemVinculo item)
        {
            NoRevit(() =>
            {
                using (var t = new TransacaoSyncro(_doc, "Syncro: Tabela do Excel automática"))
                {
                    t.Start();
                    item.Vinculo.Automatico = item.Automatico;
                    item.Vinculo.Gravar(item.VistaRevit);
                    t.Commit();
                }
            });
        }

        private List<ItemVinculo> Marcados()
        {
            var m = _vinculos.Where(v => v.Marcado).ToList();
            if (m.Count == 0) Avisar("Marque as tabelas na lista.");
            return m;
        }

        private void Executar(string nome, List<ItemVinculo> itens, Func<ItemVinculo, string> acao)
        {
            var ok = 0;
            using (var t = new TransacaoSyncro(_doc, "Syncro: " + nome))
            {
                t.Start();
                foreach (var item in itens)
                {
                    try { item.Situacao = acao(item); ok++; }
                    catch (Exception ex) { item.Situacao = "Erro: " + ex.Message; }
                }
                t.Commit();
            }
            var situacoes = itens.ToDictionary(i => i.VistaRevit.Id, i => i.Situacao);
            CarregarVinculos();
            foreach (var v in _vinculos.Where(v => situacoes.ContainsKey(v.VistaRevit.Id))) { v.Situacao = situacoes[v.VistaRevit.Id]; v.Marcado = true; }
            Status.Text = $"{ok} de {itens.Count} tabela(s) processada(s).";
        }

        private void AtualizarDados_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var itens = Marcados();
                if (itens.Count == 0) return;
                Executar("Atualizar tabelas do Excel", itens, i =>
                    TabelaDesenho.AtualizarDados(_doc, i.VistaRevit, i.Vinculo) == "dados" ? "Dados atualizados" : "Recriada (mudou o tamanho)");
            });
        }

        private void Recriar_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var itens = Marcados();
                if (itens.Count == 0) return;
                if (!Mensagem.Confirmar(this, "Recriar tabelas", "Recriar apaga e desenha de novo: ajustes feitos à mão nessas vistas se perdem. Continuar?", "Recriar")) return;
                Executar("Recriar tabelas do Excel", itens, i => { TabelaDesenho.Recriar(_doc, i.VistaRevit, i.Vinculo); return "Recriada"; });
            });
        }

        private void TrocarArquivo_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var itens = Marcados();
                if (itens.Count == 0) return;
                var novo = Dialogos.AbrirPlanilha("Nova planilha para as tabelas marcadas");
                if (novo == null) return;
                Executar("Trocar planilha das tabelas", itens, i =>
                {
                    i.Vinculo.Arquivo = novo;
                    i.Vinculo.DataArquivo = 0;
                    return TabelaDesenho.AtualizarDados(_doc, i.VistaRevit, i.Vinculo) == "dados" ? "Arquivo trocado" : "Arquivo trocado e recriada";
                });
            });
        }

        private void Desvincular_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var itens = Marcados();
                if (itens.Count == 0) return;
                Executar("Desvincular tabelas do Excel", itens, i => { VinculoTabela.Remover(i.VistaRevit); return "Desvinculada"; });
            });
        }

        private void AbrirVista_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var item = (GradeVinculos.SelectedItem as ItemVinculo) ?? _vinculos.FirstOrDefault(v => v.Marcado);
                if (item == null) { Avisar("Selecione uma tabela na lista."); return; }
                VistaGerada = item.VistaRevit;
                new Autodesk.Revit.UI.UIDocument(_doc).RequestViewChange(item.VistaRevit);
                Status.Text = $"Vista \"{item.Vista}\" aberta no Revit.";
            });
        }
    }
}
