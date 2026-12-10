using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Planilhas;
using Syncro.Revit;

namespace Syncro.Interface.Parametros
{
    /// <summary>Planilha de dados: exporta elementos e parâmetros para Excel e importa as alterações de volta.</summary>
    public partial class PlanilhaDadosJanela
    {
        private readonly UIDocument _uidoc;
        private readonly Document _doc;
        private List<ItemMarcavel<long>> _categorias = new List<ItemMarcavel<long>>();
        private List<ItemMarcavel<InfoParametro>> _parametros = new List<ItemMarcavel<InfoParametro>>();
        private IList<AlteracaoPlanilha> _alteracoes = new List<AlteracaoPlanilha>();
        private bool _carregando;

        /// <summary>Resumo do que foi feito (para o log).</summary>
        public string Resumo { get; private set; }

        /// <summary>Cria a tela.</summary>
        public PlanilhaDadosJanela(UIDocument uidoc)
        {
            InitializeComponent();
            _uidoc = uidoc;
            _doc = uidoc.Document;
            (uidoc.Selection.GetElementIds().Count > 0 ? EscopoSelecao : EscopoVista).IsChecked = true;
        }

        private ElementId Vista => EscopoVista.IsChecked == true ? _doc.ActiveView.Id : null;

        private bool Selecao => EscopoSelecao.IsChecked == true;

        /// <summary>Elementos do escopo (seleção, vista ou projeto), só instâncias de categorias de modelo.</summary>
        private IList<Element> ElementosDoEscopo()
        {
            if (!Selecao) return null;
            return _uidoc.Selection.GetElementIds().Select(_doc.GetElement)
                .Where(e => e != null && e.Category != null && !(e is ElementType)).ToList();
        }

        private void Escopo_Checked(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!IsInitialized) return;
                _carregando = true;
                var selecionados = ElementosDoEscopo();
                _categorias = selecionados == null
                    ? Categorias.ComElementos(_doc, Vista).Select(c => new ItemMarcavel<long>(c.Id, $"{c.Nome} ({c.Quantidade})")).ToList()
                    : selecionados.GroupBy(x => IdsRevit.Valor(x.Category.Id))
                        .Select(g => new ItemMarcavel<long>(g.Key, $"{g.First().Category.Name} ({g.Count()})", true))
                        .OrderBy(c => c.Texto, StringComparer.CurrentCulture).ToList();
                ListaCategorias.ItemsSource = _categorias;
                _carregando = false;
                AtualizarParametros();
            });
        }

        private void Categoria_Changed(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!_carregando && IsInitialized) AtualizarParametros();
            });
        }

        private IList<Element> Elementos()
        {
            var marcadas = new HashSet<long>(_categorias.Where(c => c.Marcado).Select(c => c.Valor));
            var selecionados = ElementosDoEscopo();
            return selecionados == null
                ? Categorias.Elementos(_doc, marcadas, Vista)
                : selecionados.Where(e => marcadas.Contains(IdsRevit.Valor(e.Category.Id))).ToList();
        }

        private void PorTipo_Changed(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!IsInitialized) return;
                if (PorTipo.IsChecked == true) IncluirTipo.IsChecked = true; // força listar parâmetros de tipo
                IncluirTipo.IsEnabled = PorTipo.IsChecked != true;
                AtualizarParametros();
            });
        }

        private void AtualizarParametros()
        {
            var marcados = new HashSet<string>(_parametros.Where(p => p.Marcado).Select(p => p.Valor.Rotulo));
            var elementos = Elementos();
            _parametros = Categorias.Parametros(_doc, elementos, IncluirTipo.IsChecked == true)
                .Where(p => PorTipo.IsChecked != true || p.DeTipo)
                .Select(p => new ItemMarcavel<InfoParametro>(p, p.Rotulo, marcados.Contains(p.Rotulo), p.SomenteLeitura ? "Somente leitura" : "Editável"))
                .ToList();
            FiltrarParametros();
            Status.Text = $"{elementos.Count} elemento(s) nas categorias marcadas.";
        }

        private void FiltrarParametros()
        {
            var f = FiltroParametros.Text ?? "";
            GradeParametros.ItemsSource = _parametros.Where(p => f.Length == 0 || p.Texto.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
        }

        private void FiltroParametros_TextChanged(object sender, TextChangedEventArgs e) => FiltrarParametros();

        private void MarcarParametros_Click(object sender, RoutedEventArgs e)
        {
            foreach (ItemMarcavel<InfoParametro> p in GradeParametros.ItemsSource) p.Marcado = true;
        }

        private void DesmarcarParametros_Click(object sender, RoutedEventArgs e)
        {
            foreach (ItemMarcavel<InfoParametro> p in GradeParametros.ItemsSource) p.Marcado = false;
        }

        private void Exportar_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var elementos = Elementos();
                var parametros = _parametros.Where(p => p.Marcado).Select(p => p.Valor).ToList();
                if (elementos.Count == 0) { Avisar("Marque ao menos uma categoria."); return; }
                if (parametros.Count == 0) { Avisar("Marque ao menos um parâmetro."); return; }

                var caminho = Dialogos.SalvarPlanilha($"Dados - {_doc.Title}");
                if (caminho == null) return;
                try
                {
                    var porTipo = PorTipo.IsChecked == true;
                    var n = PlanilhaDados.Exportar(_doc, elementos, parametros, caminho, porTipo);
                    Resumo = $"Exportados {n} {(porTipo ? "tipo(s)" : "elemento(s)")}, {parametros.Count} parâmetro(s)";
                    Status.Text = $"{Resumo}. Arquivo: {caminho}";
                    if (Mensagem.Confirmar(this, "Planilha gerada", $"{Resumo}.\nAbrir a planilha agora?", "Abrir", "Fechar"))
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(caminho) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    Avisar("Não foi possível salvar a planilha. Ela está aberta no Excel?\n\n" + ex.Message);
                }
            });
        }

        private void Escolher_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var caminho = Dialogos.AbrirPlanilha();
                if (caminho == null) return;
                var avisos = new List<string>();
                try
                {
                    _alteracoes = PlanilhaDados.Comparar(_doc, PlanilhaXlsx.Ler(caminho), avisos);
                }
                catch (Exception ex)
                {
                    Avisar("Não foi possível ler a planilha: " + ex.Message);
                    return;
                }
                ArquivoImportado.Text = caminho;
                GradeAlteracoes.ItemsSource = _alteracoes;
                BotaoAplicar.IsEnabled = _alteracoes.Count > 0;
                Status.Text = $"{_alteracoes.Count} alteração(ões) encontrada(s)." + (avisos.Count > 0 ? $" {avisos.Count} linha(s) ignorada(s)." : "");
                if (avisos.Count > 0) Mensagem.Mostrar(this, "Linhas ignoradas", string.Join("\n", avisos.Take(30)));
            });
        }

        private void Aplicar_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (_alteracoes.Count == 0) return;
                if (!Mensagem.Confirmar(this, "Aplicar alterações", $"Gravar {_alteracoes.Count} valor(es) no modelo? Dá para desfazer com Ctrl+Z no Revit.", "Aplicar")) return;
                int ok;
                List<string> falhas;
                using (var t = new TransacaoSyncro(_doc, "Syncro: Importar planilha de dados"))
                {
                    t.Start();
                    (ok, falhas) = PlanilhaDados.Aplicar(_alteracoes);
                    t.Commit();
                }
                Resumo = $"Importados {ok} valor(es), {falhas.Count} falha(s)";
                Status.Text = Resumo + ".";
                _alteracoes = new List<AlteracaoPlanilha>();
                GradeAlteracoes.ItemsSource = null;
                BotaoAplicar.IsEnabled = false;
                if (falhas.Count > 0) Mensagem.Mostrar(this, "Alguns valores não foram aceitos", string.Join("\n", falhas.Take(30)));
            });
        }
    }
}
