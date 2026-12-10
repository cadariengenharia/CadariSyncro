using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Autodesk.Revit.DB;
using Syncro.Interface.Carregamento;
using Syncro.Interface.Tema;
using Syncro.Revit;
using Vis = System.Windows.Visibility;

namespace Syncro.Interface.Parametros
{
    /// <summary>
    /// Gerenciar parâmetros, em projeto e em família, numa grade só (no jeito do ParaManager): os parâmetros
    /// existentes e os novos ficam na mesma lista; tudo é editado na grade (nome, origem, tipo, grupo,
    /// instância/tipo, valor, fórmula, categorias) e só vai para o modelo em Aplicar. Linhas novas aparecem no topo,
    /// destacadas; alteradas e a apagar também ganham cor. Cabeçalhos com filtro no estilo do Excel.
    /// </summary>
    public partial class GerenciarParametrosJanela
    {
        private readonly Document _doc;
        private readonly bool _familia;
        private readonly ObservableCollection<LinhaParametro> _linhas = new ObservableCollection<LinhaParametro>();
        private readonly ICollectionView _vista;
        private readonly List<(FiltroColuna filtro, Func<LinhaParametro, string> valor)> _filtros = new List<(FiltroColuna, Func<LinhaParametro, string>)>();

        /// <summary>Quantas alterações foram aplicadas (para o log).</summary>
        public int Alteracoes { get; private set; }

        /// <summary>Grupos (Agrupar sob) para a lista da grade.</summary>
        public IList<string> Grupos { get; }

        /// <summary>Instância ou Tipo.</summary>
        public IList<string> Vinculos { get; } = LinhaParametro.RotulosVinculo;

        /// <summary>Cria a tela para o documento (projeto ou família). Chamar no contexto da API.</summary>
        public GerenciarParametrosJanela(Document doc)
        {
            CatalogoParametros.Garantir();
            Grupos = CatalogoParametros.RotulosGrupos;
            InitializeComponent();
            _doc = doc;
            _familia = doc.IsFamilyDocument;

            _vista = CollectionViewSource.GetDefaultView(_linhas);
            _vista.Filter = o => Passa((LinhaParametro)o);
            GradeParametros.ItemsSource = _vista;

            CriarFiltro(ColunaOrigem, "ORIGEM", l => l.OrigemTexto);
            CriarFiltro(ColunaDisciplina, "DISCIPLINA", l => l.Disciplina);
            CriarFiltro(ColunaTipo, "TIPO DE PARÂMETRO", l => l.TipoDado);
            CriarFiltro(ColunaGrupo, "AGRUPAR SOB", l => l.Grupo);
            CriarFiltro(ColunaVinculo, "INSTÂNCIA/TIPO", l => l.VinculoTexto);

            ConfigurarModo();
            AtualizarArquivo();
            Carregar();
            Closing += AoFechar;
        }

        // ================================================================= modo e leitura

        private void ConfigurarModo()
        {
            if (_familia)
            {
                var categoria = _doc.OwnerFamily?.FamilyCategory?.Name;
                Contexto.Text = "FAMÍLIA · " + _doc.Title.ToUpperInvariant() + (categoria != null ? " · " + categoria.ToUpperInvariant() : "");
                ColunaCategorias.Visibility = Vis.Collapsed;
                ColunaVariar.Visibility = Vis.Collapsed;
                MenuCategorias.Visibility = Vis.Collapsed;
                MenuFamiliasProjeto.Visibility = Vis.Collapsed;
                MenuArquivosRfa.Visibility = Vis.Collapsed;
            }
            else
            {
                Contexto.Text = "PROJETO · " + _doc.Title.ToUpperInvariant();
                ColunaValor.Visibility = Vis.Collapsed;
                ColunaFormula.Visibility = Vis.Collapsed;
                MenuTornarCompartilhado.Visibility = Vis.Collapsed;
                MenuTornarDaFamilia.Visibility = Vis.Collapsed;
            }
        }

        private void AtualizarArquivo()
        {
            var app = _doc.Application;
            ArquivoCompartilhado.Text = CriacaoParametros.TemArquivoCompartilhado(app)
                ? "Arquivo de compartilhados: " + app.SharedParametersFilename
                : "Nenhum arquivo de compartilhados configurado. Escolha um ou crie um novo (para importar parâmetros compartilhados).";
            ArquivoCompartilhado.ToolTip = app.SharedParametersFilename;
            if (!_editorAlterado) CarregarEditor(); // não descarta edições pendentes do editor
        }

        /// <summary>Lê os parâmetros do modelo e descarta o que não foi aplicado.</summary>
        private void Carregar(IEnumerable<LinhaParametro> manterNoTopo = null)
        {
            foreach (var l in _linhas) l.PropertyChanged -= Linha_Mudou;
            _linhas.Clear();
            foreach (var l in manterNoTopo ?? Enumerable.Empty<LinhaParametro>()) Somar(l, noTopo: false);
            foreach (var l in GestaoParametros.Ler(_doc)) Somar(l, noTopo: false);
            AtualizarContagem();
        }

        private void Somar(LinhaParametro l, bool noTopo)
        {
            l.PropertyChanged += Linha_Mudou;
            if (noTopo) _linhas.Insert(0, l);
            else _linhas.Add(l);
        }

        private void Linha_Mudou(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(LinhaParametro.Estado) || e.PropertyName == nameof(LinhaParametro.Marcado)) AtualizarContagem();
        }

        private void AtualizarContagem()
        {
            var criar = _linhas.Count(l => l.Estado == EstadoParametro.Novo);
            var modificar = _linhas.Count(l => l.Estado == EstadoParametro.Modificado);
            var apagar = _linhas.Count(l => l.Estado == EstadoParametro.Apagar);
            var existentes = _linhas.Count(l => !l.Novo);
            var marcados = _linhas.Count(l => l.Marcado);
            Contagem.Text = $"Número total de parâmetros {_linhas.Count} | criar {criar} | modificar {modificar} | apagar {apagar} | existentes {existentes}"
                            + (marcados > 0 ? $" | marcados {marcados}" : "");
            BotaoAplicar.IsEnabled = criar + modificar + apagar > 0;
        }

        private bool Pendente => _linhas.Any(l => l.Estado != EstadoParametro.Existente);

        private void AoFechar(object sender, CancelEventArgs e)
        {
            if (!Pendente || FechandoComDocumento || !_doc.IsValidObject) return;
            if (!Mensagem.Confirmar(this, "Alterações não aplicadas", "Há parâmetros novos, alterados ou marcados para apagar que ainda não foram aplicados. Fechar e descartar?", "Fechar sem aplicar"))
                e.Cancel = true;
        }

        // ================================================================= filtros

        private void CriarFiltro(DataGridColumn coluna, string titulo, Func<LinhaParametro, string> valor)
        {
            var f = new FiltroColuna(titulo, () => _linhas.Select(valor), () => _vista.Refresh());
            coluna.Header = f.Cabecalho;
            _filtros.Add((f, valor));
        }

        private bool Passa(LinhaParametro l)
        {
            if (MostrarExistentes != null && MostrarExistentes.IsChecked != true && l.Estado == EstadoParametro.Existente) return false;
            var busca = Busca?.Text ?? "";
            if (busca.Length > 0 && l.Nome.IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) < 0
                && (l.Categorias ?? "").IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) < 0) return false;
            return _filtros.All(f => f.filtro.Aceita(f.valor(l)));
        }

        private void Filtro_Mudou(object sender, RoutedEventArgs e) => _vista.Refresh();

        private void Busca_TextChanged(object sender, TextChangedEventArgs e) => _vista?.Refresh();

        private IEnumerable<LinhaParametro> Visiveis => _vista.Cast<LinhaParametro>();

        private void MarcarTodos_Click(object sender, RoutedEventArgs e)
        {
            var marcar = MarcarTodos.IsChecked == true;
            foreach (var l in Visiveis) l.Marcado = marcar;
        }

        // ================================================================= grade: seleção e botão direito

        private void Grade_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Botão direito numa linha fora da seleção: seleciona só ela (como no Excel). Dentro da seleção: mantém.
            var linha = Ancestral<DataGridRow>(e.OriginalSource as DependencyObject);
            if (linha == null || linha.IsSelected) return;
            GradeParametros.SelectedItems.Clear();
            linha.IsSelected = true;
        }

        private void Grade_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Delete && (e.OriginalSource is DataGridCell || e.OriginalSource is DataGridRow || e.OriginalSource is DataGrid))
            {
                ApagarLinhas(Selecionadas());
                e.Handled = true;
            }
        }

        private static T Ancestral<T>(DependencyObject o) where T : DependencyObject
        {
            while (o != null && !(o is T)) o = o is Visual || o is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o);
            return o as T;
        }

        private List<LinhaParametro> Selecionadas()
        {
            GradeParametros.CommitEdit(DataGridEditingUnit.Row, true);
            return GradeParametros.SelectedItems.OfType<LinhaParametro>().ToList();
        }

        /// <summary>Ações em lote: as marcadas; sem nenhuma marcada, as selecionadas.</summary>
        private List<LinhaParametro> AlvosLote()
        {
            GradeParametros.CommitEdit(DataGridEditingUnit.Row, true);
            var marcadas = _linhas.Where(l => l.Marcado).ToList();
            return marcadas.Count > 0 ? marcadas : Selecionadas();
        }

        private void AbrirMenuBotao_Click(object sender, RoutedEventArgs e)
        {
            var b = (Button)sender;
            b.ContextMenu.PlacementTarget = b;
            b.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            b.ContextMenu.IsOpen = true;
        }

        // ================================================================= adicionar, duplicar, apagar

        private IEnumerable<string> NomesUsados => _linhas.Select(l => l.Nome);

        private void Adicionar_Click(object sender, RoutedEventArgs e)
        {
            var l = GestaoParametros.LinhaNova(_familia, GestaoParametros.NomeNovo(NomesUsados));
            NoTopo(new[] { l });
            Status.Text = $"{l.Nome} adicionado no topo. Ajuste os campos e clique Aplicar.";
        }

        /// <summary>Põe as linhas no topo da lista (sem ordenação de coluna) e mostra a primeira.</summary>
        private void NoTopo(IList<LinhaParametro> novas)
        {
            if (novas.Count == 0) return;
            _vista.SortDescriptions.Clear();
            foreach (var c in GradeParametros.Columns) c.SortDirection = null;
            for (var i = novas.Count - 1; i >= 0; i--) Somar(novas[i], noTopo: true);
            if (MostrarExistentes.IsChecked != true || !Passa(novas[0])) { Busca.Text = ""; foreach (var f in _filtros) f.filtro.Limpar(); _vista.Refresh(); }
            AtualizarContagem();
            GradeParametros.SelectedItems.Clear();
            foreach (var n in novas) GradeParametros.SelectedItems.Add(n);
            GradeParametros.ScrollIntoView(novas[0]);
        }

        private void Duplicar(IList<LinhaParametro> alvo)
        {
            if (alvo.Count == 0) { Avisar("Marque ou selecione os parâmetros que quer duplicar."); return; }
            var usados = NomesUsados.ToList();
            var copias = new List<LinhaParametro>();
            foreach (var l in alvo)
            {
                var c = l.Duplicar(GestaoParametros.NomeCopia(l.Nome, usados));
                usados.Add(c.Nome);
                copias.Add(c);
            }
            NoTopo(copias);
            Status.Text = _familia
                ? $"{copias.Count} cópia(s) no topo, como parâmetros da família (mesmo se o original é compartilhado). Clique Aplicar."
                : $"{copias.Count} cópia(s) no topo. No projeto todo parâmetro é compartilhado: a cópia ganha um GUID novo. Clique Aplicar.";
        }

        private void ApagarLinhas(IList<LinhaParametro> alvo)
        {
            if (alvo.Count == 0) { Avisar("Marque ou selecione os parâmetros que quer apagar."); return; }
            var internos = alvo.Count(l => !l.PodeApagar);
            var existentes = alvo.Where(l => l.PodeApagar && !l.Novo).ToList();
            var desmarcar = existentes.Count > 0 && existentes.All(l => l.Apagar); // segundo clique tira a marca
            foreach (var l in alvo.Where(l => l.Novo).ToList())
            {
                l.PropertyChanged -= Linha_Mudou;
                _linhas.Remove(l);
            }
            foreach (var l in existentes) l.Apagar = !desmarcar;
            AtualizarContagem();
            Status.Text = (desmarcar ? $"{existentes.Count} parâmetro(s) não serão mais apagados." : $"{existentes.Count} parâmetro(s) marcados para apagar ao Aplicar.")
                          + (internos > 0 ? $" {internos} interno(s) do Revit não podem ser apagados." : "");
        }

        private void Descartar(IList<LinhaParametro> alvo)
        {
            foreach (var l in alvo.Where(l => l.Novo).ToList())
            {
                l.PropertyChanged -= Linha_Mudou;
                _linhas.Remove(l);
            }
            foreach (var l in alvo.Where(l => !l.Novo)) l.Descartar();
            AtualizarContagem();
        }

        private void DuplicarLote_Click(object sender, RoutedEventArgs e) => Duplicar(AlvosLote());

        private void ApagarLote_Click(object sender, RoutedEventArgs e) => ApagarLinhas(AlvosLote());

        private void DescartarLote_Click(object sender, RoutedEventArgs e) => Descartar(AlvosLote());

        private void DuplicarSelecionados_Click(object sender, RoutedEventArgs e) => Duplicar(Selecionadas());

        private void ApagarSelecionados_Click(object sender, RoutedEventArgs e) => ApagarLinhas(Selecionadas());

        private void DescartarSelecionados_Click(object sender, RoutedEventArgs e) => Descartar(Selecionadas());

        private void DescartarTudo_Click(object sender, RoutedEventArgs e)
        {
            if (Pendente && !Mensagem.Confirmar(this, "Descartar tudo", "Voltar a lista ao que está no modelo? Linhas novas e edições não aplicadas serão perdidas.", "Descartar")) return;
            Descartar(_linhas.ToList());
            Status.Text = "Alterações descartadas.";
        }

        private void Recarregar_Click(object sender, RoutedEventArgs e)
        {
            if (Pendente && !Mensagem.Confirmar(this, "Ler de novo", "Ler os parâmetros do modelo de novo? O que não foi aplicado será perdido.", "Ler de novo")) return;
            NoRevit(() => { Carregar(); AtualizarArquivo(); Status.Text = "Lista lida do modelo."; });
        }

        // ================================================================= categorias (projeto)

        private void EditarCategorias_Click(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is LinhaParametro l)) return;
            NoRevit(() => EscolherCategorias(new[] { l }));
        }

        private void CategoriasLote_Click(object sender, RoutedEventArgs e)
        {
            var alvo = AlvosLote().Where(l => l.PodeEditarVinculo).ToList();
            if (alvo.Count == 0) { Avisar("Marque ou selecione os parâmetros."); return; }
            NoRevit(() => EscolherCategorias(alvo));
        }

        private void EscolherCategorias(IList<LinhaParametro> alvo)
        {
            var todas = Revit.Categorias.Vinculaveis(_doc).Select(c => c.Name).Distinct().ToList();
            var atuais = new HashSet<string>(alvo.Count == 1 ? Separar(alvo[0].Categorias) : Enumerable.Empty<string>(), StringComparer.CurrentCultureIgnoreCase);
            var marcados = new HashSet<int>(todas.Select((n, i) => (n, i)).Where(x => atuais.Contains(x.n)).Select(x => x.i));
            var escolha = Mensagem.EscolherItens(this, "Categorias",
                alvo.Count == 1 ? $"Categorias de {alvo[0].Nome}. Tirar uma categoria apaga os valores do parâmetro nos elementos dela."
                                : $"As categorias marcadas substituem as atuais de {alvo.Count} parâmetro(s).",
                todas, marcados: marcados);
            if (escolha == null) return;
            var texto = string.Join("; ", escolha.Select(i => todas[i]).OrderBy(n => n, StringComparer.CurrentCulture));
            foreach (var l in alvo) l.Categorias = texto;
        }

        private static IEnumerable<string> Separar(string categorias) =>
            (categorias ?? "").Split(';').Select(s => s.Trim()).Where(s => s.Length > 0);

        // ================================================================= aplicar

        private void Aplicar_Click(object sender, RoutedEventArgs e)
        {
            GradeParametros.CommitEdit(DataGridEditingUnit.Row, true);
            NoRevit(() =>
            {
                var problemas = GestaoParametros.Validar(_linhas);
                if (problemas.Count > 0) { Mensagem.Mostrar(this, "Confira antes de aplicar", string.Join("\n", problemas.Take(20))); return; }

                var criar = _linhas.Count(l => l.Estado == EstadoParametro.Novo);
                var modificar = _linhas.Where(l => l.Estado == EstadoParametro.Modificado).ToList();
                var apagar = _linhas.Count(l => l.Estado == EstadoParametro.Apagar);
                var alertas = new List<string>();
                if (apagar > 0) alertas.Add($"{apagar} parâmetro(s) serão apagados com os valores.");
                if (!_familia && modificar.Any(l => l.CategoriasMudaram)) alertas.Add("Categorias retiradas apagam os valores do parâmetro nos elementos delas.");
                if (_familia && modificar.Any(l => l.ValorMudou)) alertas.Add("Valores editados são gravados em todos os tipos da família.");
                if (!Mensagem.Confirmar(this, "Aplicar no modelo",
                        $"Criar {criar}, alterar {modificar.Count} e apagar {apagar} parâmetro(s)? Ctrl+Z no Revit desfaz tudo de uma vez."
                        + (alertas.Count > 0 ? "\n\n" + string.Join("\n", alertas) : ""), "Aplicar")) return;

                ResultadoGestao r;
                using (TelaCarregamento.Mostrar("Aplicando parâmetros"))
                    r = GestaoParametros.Aplicar(_doc, _linhas.ToList());

                Alteracoes += r.Criados + r.Modificados + r.Apagados;
                Carregar(r.NovosRecusados);
                AtualizarArquivo();
                Status.Text = r.Resumo + ".";
                if (r.Falhas.Count > 0) Mensagem.Mostrar(this, "Resultado", r.Resumo + ".\n\n" + string.Join("\n", r.Falhas.Take(40)));
            });
        }

        // ================================================================= arquivo de compartilhados

        private bool GarantirArquivo()
        {
            if (CriacaoParametros.TemArquivoCompartilhado(_doc.Application)) return true;
            if (!Mensagem.Confirmar(this, "Falta o arquivo de compartilhados",
                    "Parâmetros compartilhados ficam num arquivo de texto do Revit. Nenhum está configurado nesta máquina. Criar um agora?",
                    "Criar arquivo")) return false;
            return CriarArquivoNovo();
        }

        private bool CriarArquivoNovo()
        {
            var d = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Novo arquivo de parâmetros compartilhados",
                Filter = "Parâmetros compartilhados (*.txt)|*.txt",
                FileName = "Cadari - Parametros compartilhados.txt",
            };
            if (d.ShowDialog() != true) return false;
            try
            {
                CriacaoParametros.CriarArquivoCompartilhado(_doc.Application, d.FileName);
                AtualizarArquivo();
                return true;
            }
            catch (Exception ex)
            {
                Avisar("Não foi possível criar o arquivo: " + ex.Message);
                return false;
            }
        }

        private void NovoArquivo_Click(object sender, RoutedEventArgs e) => NoRevit(() => CriarArquivoNovo());

        private void TrocarArquivo_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var d = new Microsoft.Win32.OpenFileDialog { Title = "Arquivo de parâmetros compartilhados", Filter = "Parâmetros compartilhados (*.txt)|*.txt" };
                if (d.ShowDialog() != true) return;
                _doc.Application.SharedParametersFilename = d.FileName;
                AtualizarArquivo();
            });
        }

        private void ImportarCompartilhados_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!GarantirArquivo()) return;
                var definicoes = ParametrosProjeto.DefinicoesDoArquivo(_doc.Application);
                if (definicoes.Count == 0) { Avisar("O arquivo de compartilhados configurado não tem parâmetros."); return; }
                var usados = new HashSet<string>(NomesUsados, StringComparer.OrdinalIgnoreCase);
                var escolhidas = ImportarCompartilhadosJanela.Escolher(this, definicoes, usados);
                if (escolhidas == null || escolhidas.Count == 0) return;
                var novas = escolhidas.Where(d => !usados.Contains(d.Nome)).Select(d => GestaoParametros.LinhaDeDefinicao(_familia, d)).ToList();
                NoTopo(novas);
                var repetidos = escolhidas.Count - novas.Count;
                Status.Text = $"{novas.Count} parâmetro(s) do arquivo no topo da lista. Ajuste Agrupar sob, Instância/Tipo" + (_familia ? "" : " e categorias")
                              + " e clique Aplicar." + (repetidos > 0 ? $" {repetidos} já estavam na lista." : "");
            });
        }

        // ================================================================= ações imediatas (família)

        private bool SemPendencias()
        {
            if (!Pendente) return true;
            Avisar("Aplique ou descarte as alterações pendentes antes desta ação (ela grava direto no modelo).");
            return false;
        }

        private void TornarCompartilhado_Click(object sender, RoutedEventArgs e)
        {
            var alvo = AlvosLote().Where(l => !l.Novo && l.Origem == OrigemParametro.Familia).ToList();
            if (alvo.Count == 0) { Avisar("Marque parâmetros da família (não compartilhados) para tornar compartilhados."); return; }
            if (!SemPendencias()) return;
            NoRevit(() =>
            {
                if (!Mensagem.Confirmar(this, "Tornar compartilhados",
                        $"Trocar {alvo.Count} parâmetro(s) da família por compartilhados com o mesmo nome? Valores, fórmulas e associações continuam. " +
                        "Se o arquivo de compartilhados configurado tiver um parâmetro com o mesmo nome e tipo, ele é usado (GUID da empresa); senão, é criado um GUID novo sem mexer no arquivo.",
                        "Tornar compartilhados")) return;
                var (ok, falhas) = CriacaoParametros.TornarCompartilhado(_doc, alvo.Select(l => l.Nome));
                Alteracoes += ok;
                Carregar();
                Status.Text = $"{ok} parâmetro(s) agora compartilhado(s).";
                if (falhas.Count > 0) Mensagem.Mostrar(this, "Observações", string.Join("\n", falhas.Take(30)));
            });
        }

        private void TornarDaFamilia_Click(object sender, RoutedEventArgs e)
        {
            var alvo = AlvosLote().Where(l => !l.Novo && l.Origem == OrigemParametro.Compartilhado).ToList();
            if (alvo.Count == 0) { Avisar("Marque parâmetros compartilhados para tornar parâmetros da família."); return; }
            if (!SemPendencias()) return;
            NoRevit(() =>
            {
                if (!Mensagem.Confirmar(this, "Tornar parâmetros da família",
                        $"Trocar {alvo.Count} parâmetro(s) compartilhado(s) por parâmetros da família com o mesmo nome? Valores e fórmulas continuam, mas tabelas e etiquetas do projeto que usam o compartilhado deixam de ler esses parâmetros.",
                        "Tornar da família")) return;
                var (ok, falhas) = CriacaoParametros.TornarDaFamilia(_doc, alvo.Select(l => l.Nome));
                Alteracoes += ok;
                Carregar();
                Status.Text = $"{ok} parâmetro(s) agora da família.";
                if (falhas.Count > 0) Mensagem.Mostrar(this, "Alguns não foram trocados", string.Join("\n", falhas.Take(30)));
            });
        }

        // ================================================================= levar para famílias (projeto)

        /// <summary>Converte as linhas escolhidas para o formato da criação em famílias.</summary>
        private static List<LinhaParametroNovo> ParaFamilias(IEnumerable<LinhaParametro> linhas) => linhas.Select(l => new LinhaParametroNovo
        {
            Nome = l.Nome,
            IdTipoDado = l.IdTipoDado,
            IdGrupo = CatalogoParametros.GrupoPorRotulo(l.Grupo).Id,
            Instancia = l.Instancia,
            Compartilhado = l.Origem == OrigemParametro.Compartilhado,
            GrupoArquivo = string.IsNullOrEmpty(l.GrupoArquivo) ? "Cadari" : l.GrupoArquivo,
            Formula = l.Formula,
            Valor = l.Formula.Length == 0 ? l.Valor : "",
        }).ToList();

        private List<LinhaParametroNovo> LinhasParaFamilias()
        {
            var alvo = AlvosLote().Where(l => !l.Interno && !l.Apagar).ToList();
            if (alvo.Count == 0) { Avisar("Marque os parâmetros que vão para as famílias."); return null; }
            if (alvo.Any(l => l.Origem == OrigemParametro.Compartilhado) && !GarantirArquivo()) return null;
            return ParaFamilias(alvo);
        }

        private void AplicarFamiliasProjeto_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var linhas = LinhasParaFamilias();
                if (linhas == null) return;
                var familias = CriacaoParametros.FamiliasEditaveis(_doc);
                if (familias.Count == 0) { Avisar("O projeto não tem famílias carregáveis editáveis."); return; }
                var escolhidas = Mensagem.EscolherItens(this, "Famílias do projeto",
                    $"Marque as famílias que vão receber {linhas.Count} parâmetro(s). Cada uma é aberta no editor, recebe os parâmetros e é recarregada no projeto, sem salvar arquivo .rfa. Famílias no local e protegidas não aparecem.",
                    familias.Select(f => $"{f.FamilyCategory.Name} · {f.Name}").ToList());
                if (escolhidas == null || escolhidas.Count == 0) return;
                var alvo = escolhidas.Select(i => familias[i]).ToList();

                IList<string> resultado;
                using (var carga = TelaCarregamento.Mostrar("Aplicando nas famílias do projeto"))
                {
                    resultado = CriacaoParametros.AplicarEmFamiliasDoProjeto(_doc, alvo, linhas, (i, nome) =>
                    {
                        carga.Texto = $"Família {i} de {alvo.Count}";
                        carga.Detalhe = nome;
                    });
                }
                Alteracoes += alvo.Count;
                Mensagem.Mostrar(this, "Resultado por família", string.Join("\n", resultado.Take(60)) + (resultado.Count > 60 ? $"\n... e mais {resultado.Count - 60}" : ""));
                Status.Text = $"{alvo.Count} família(s) do projeto processada(s). Ctrl+Z desfaz tudo de uma vez.";
            });
        }

        private void AplicarArquivos_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var linhas = LinhasParaFamilias();
                if (linhas == null) return;
                var d = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "Famílias que vão receber os parâmetros",
                    Filter = "Família do Revit (*.rfa)|*.rfa",
                    Multiselect = true,
                };
                if (d.ShowDialog() != true) return;
                var arquivos = d.FileNames.ToList();
                if (!Mensagem.Confirmar(this, "Aplicar em arquivos .rfa",
                        $"Abrir {arquivos.Count} família(s), criar {linhas.Count} parâmetro(s) em cada uma e salvar? Faça uma cópia antes se as famílias forem da biblioteca oficial.",
                        "Aplicar")) return;
                var recarregar = Mensagem.Confirmar(this, "Recarregar no projeto",
                    "Depois de salvar cada família, carregar de novo neste projeto (sobrescrevendo os valores dos parâmetros)?", "Recarregar", "Não recarregar");

                IList<string> resultado;
                using (var carga = TelaCarregamento.Mostrar("Aplicando em famílias"))
                {
                    resultado = CriacaoParametros.AplicarEmArquivos(_doc.Application, arquivos, linhas, recarregar ? _doc : null, (i, nome) =>
                    {
                        carga.Texto = $"Família {i} de {arquivos.Count}";
                        carga.Detalhe = nome;
                    });
                }
                Alteracoes += arquivos.Count;
                Mensagem.Mostrar(this, "Resultado por família", string.Join("\n", resultado.Take(60)));
                Status.Text = $"{arquivos.Count} família(s) processada(s).";
            });
        }
    }
}
