using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Autodesk.Revit.DB;
using Syncro.Interface.Tema;
using Syncro.Nucleo;
using Syncro.Revit;
using Vis = System.Windows.Visibility;

namespace Syncro.Interface.Folhas
{
    /// <summary>Gerenciar vistas: filtrar, renomear em lote, aplicar modelo, duplicar e excluir.</summary>
    public partial class GerenciarVistasJanela
    {
        private const string TodosTipos = "(todos os tipos)";
        private readonly Document _doc;
        private IList<InfoVista> _vistas = new List<InfoVista>();

        /// <summary>Total de alterações (para o log).</summary>
        public int Alteracoes { get; private set; }

        /// <summary>Cria a tela.</summary>
        public GerenciarVistasJanela(Document doc)
        {
            InitializeComponent();
            _doc = doc;
            ComboOperacao.ItemsSource = TransformacaoTexto.Nomes.Take((int)TipoTransformacao.Limpar).ToList(); // vista não pode ficar sem nome
            ComboOperacao.SelectedIndex = (int)TipoTransformacao.Substituir;
            ComboDuplicar.SelectedIndex = 0;
            ComboModelo.ItemsSource = GestaoVistas.Modelos(doc);
            OperacaoModelos.ItemsSource = TransformacaoTexto.Nomes.Take((int)TipoTransformacao.Limpar).ToList();
            OperacaoModelos.SelectedIndex = (int)TipoTransformacao.Substituir;
            Recarregar();
            CarregarModelos();
            CarregarFaixa();
        }

        // ================================================================= modelos de vista

        private IList<InfoModelo> _modelos = new List<InfoModelo>();
        private List<ItemMarcavel<InfoModelo>> _destinos = new List<ItemMarcavel<InfoModelo>>();
        private List<ItemMarcavel<PropriedadeModelo>> _propriedades = new List<ItemMarcavel<PropriedadeModelo>>();

        private void CarregarModelos()
        {
            _modelos = ModelosVista.Listar(_doc);
            foreach (var m in _modelos)
            {
                var modelo = m;
                m.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(InfoModelo.Marcado)) PreverModelo(modelo, RegraModelos); };
            }
            FiltrarModelos();
            var origem = (ComboOrigem.SelectedItem as InfoModelo)?.Id;
            ComboOrigem.ItemsSource = _modelos;
            ComboOrigem.SelectedItem = _modelos.FirstOrDefault(m => m.Id == origem);
            ComboModelo.ItemsSource = GestaoVistas.Modelos(_doc);
        }

        private void FiltrarModelos()
        {
            var f = FiltroModelos.Text ?? "";
            GradeModelos.ItemsSource = _modelos.Where(m =>
                (f.Length == 0 || m.Nome.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0)
                && (SoUsados.IsChecked != true || m.Vistas > 0)
                && (SoSemUso.IsChecked != true || m.Vistas == 0)).ToList();
        }

        private void FiltroModelos_Changed(object sender, RoutedEventArgs e)
        {
            if (IsInitialized) FiltrarModelos();
        }

        private TransformacaoTexto RegraModelos => new TransformacaoTexto
        {
            Tipo = (TipoTransformacao)Math.Max(0, OperacaoModelos.SelectedIndex),
            Texto = TextoModelos.Text ?? "",
            Substituto = SubstitutoModelos.Text ?? "",
        };

        private static void PreverModelo(InfoModelo m, TransformacaoTexto regra) =>
            m.NovoNome = m.Marcado ? regra.Aplicar(m.Nome, new Dictionary<string, string> { ["Nome"] = m.Nome }) : null;

        private void RegraModelos_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized) return;
            var regra = RegraModelos;
            foreach (var m in _modelos) PreverModelo(m, regra);
        }

        private List<InfoModelo> ModelosMarcados()
        {
            var m = _modelos.Where(x => x.Marcado).ToList();
            if (m.Count == 0) Avisar("Marque ao menos um modelo de vista.");
            return m;
        }

        private void ExecutarModelos(string transacao, Func<(int, List<string>)> acao, string verbo)
        {
            int ok;
            List<string> falhas;
            using (var t = new TransacaoSyncro(_doc, "Syncro: " + transacao))
            {
                t.Start();
                (ok, falhas) = acao();
                t.Commit();
            }
            Alteracoes += ok;
            CarregarModelos();
            Recarregar();
            Status.Text = $"{ok} {verbo}" + (falhas.Count > 0 ? $", {falhas.Count} falha(s)." : ".");
            if (falhas.Count > 0) Mensagem.Mostrar(this, "Avisos", string.Join("\n", falhas.Take(30)));
        }

        private void RenomearModelos_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var marcados = ModelosMarcados();
                if (marcados.Count == 0) return;
                var regra = RegraModelos;
                var nomes = marcados.Select(m => (m.Id, novo: regra.Aplicar(m.Nome, new Dictionary<string, string> { ["Nome"] = m.Nome }).Trim()))
                    .Where(x => x.novo.Length > 0).ToDictionary(x => x.Id, x => x.novo);
                ExecutarModelos("Renomear modelos de vista", () => GestaoVistas.Renomear(_doc, nomes), "modelo(s) renomeado(s)");
            });
        }

        private void DuplicarModelos_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var marcados = ModelosMarcados();
                if (marcados.Count == 0) return;
                ExecutarModelos("Duplicar modelos de vista", () => ModelosVista.Duplicar(_doc, marcados.Select(m => m.Id)), "modelo(s) criado(s)");
            });
        }

        private void ExcluirModelos_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var marcados = ModelosMarcados();
                if (marcados.Count == 0) return;
                var emUso = marcados.Sum(m => m.Vistas);
                if (!Mensagem.Confirmar(this, "Excluir modelos de vista",
                        $"Excluir {marcados.Count} modelo(s)?" + (emUso > 0 ? $" {emUso} vista(s) usam esses modelos e ficarão sem modelo." : "") + " Dá para desfazer com Ctrl+Z no Revit.",
                        "Excluir")) return;
                ExecutarModelos("Excluir modelos de vista", () => GestaoVistas.Excluir(_doc, marcados.Select(m => m.Id), _doc.ActiveView.Id), "modelo(s) excluído(s)");
            });
        }

        // ================================================================= transferir

        private void Origem_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!(ComboOrigem.SelectedItem is InfoModelo origem)) { GradePropriedades.ItemsSource = null; GradeDestinos.ItemsSource = null; return; }
                var vista = (View)_doc.GetElement(IdsRevit.Criar(origem.Id));
                _propriedades = ModelosVista.Propriedades(vista).Select(p => new ItemMarcavel<PropriedadeModelo>(p, p.Nome)).ToList();
                GradePropriedades.ItemsSource = _propriedades;
                DestinosFiltro_Changed(null, null);
            });
        }

        private void DestinosFiltro_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized || !(ComboOrigem.SelectedItem is InfoModelo origem)) return;
            var marcados = new HashSet<long>(_destinos.Where(d => d.Marcado).Select(d => d.Valor.Id));
            _destinos = _modelos.Where(m => m.Id != origem.Id && (MesmoTipo.IsChecked != true || m.Tipo == origem.Tipo))
                .Select(m => new ItemMarcavel<InfoModelo>(m, $"{m.Nome} ({m.Tipo}, {m.Vistas} vista(s))", marcados.Contains(m.Id))).ToList();
            GradeDestinos.ItemsSource = _destinos;
        }

        private void MarcarPropriedades_Click(object sender, RoutedEventArgs e)
        {
            foreach (var p in _propriedades) p.Marcado = true;
        }

        private void DesmarcarPropriedades_Click(object sender, RoutedEventArgs e)
        {
            foreach (var p in _propriedades) p.Marcado = false;
        }

        private void Transferir_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!(ComboOrigem.SelectedItem is InfoModelo origem)) { Avisar("Escolha o modelo de origem."); return; }
                var props = _propriedades.Where(p => p.Marcado).Select(p => p.Valor.Id).ToList();
                var destinos = _destinos.Where(d => d.Marcado).Select(d => d.Valor.Id).ToList();
                if (props.Count == 0) { Avisar("Marque o que copiar."); return; }
                if (destinos.Count == 0) { Avisar("Marque os modelos de destino."); return; }
                if (!Mensagem.Confirmar(this, "Transferir propriedades",
                        $"Copiar {props.Count} propriedade(s) de \"{origem.Nome}\" para {destinos.Count} modelo(s)? Dá para desfazer com Ctrl+Z no Revit.", "Transferir")) return;
                ExecutarModelos("Transferir modelo de vista", () => ModelosVista.Transferir(_doc, origem.Id, destinos, props), "modelo(s) atualizado(s)");
            });
        }

        // ================================================================= faixa de vista

        private IList<InfoFaixa> _faixas = new List<InfoFaixa>();

        private void CarregarFaixa()
        {
            var marcadas = new HashSet<long>(_faixas.Where(f => f.Marcada).Select(f => f.Id));
            var situacoes = _faixas.ToDictionary(f => f.Id, f => f.Situacao);
            _faixas = ModelosVista.Plantas(_doc);
            foreach (var f in _faixas)
            {
                f.Marcada = marcadas.Contains(f.Id);
                if (situacoes.TryGetValue(f.Id, out var s)) f.Situacao = s;
                else if (f.PeloModelo) f.Situacao = "Controlada pelo modelo de vista";
            }
            FiltrarFaixa();
        }

        private void FiltrarFaixa()
        {
            var f = FiltroFaixa.Text ?? "";
            GradeFaixa.ItemsSource = _faixas.Where(x => f.Length == 0
                || x.Nome.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0
                || x.Nivel.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
        }

        private void FiltroFaixa_Changed(object sender, RoutedEventArgs e)
        {
            if (IsInitialized) FiltrarFaixa();
        }

        private void MarcarFaixa_Click(object sender, RoutedEventArgs e)
        {
            foreach (var x in (IEnumerable<InfoFaixa>)GradeFaixa.ItemsSource) x.Marcada = true;
        }

        private void DesmarcarFaixa_Click(object sender, RoutedEventArgs e)
        {
            foreach (var x in (IEnumerable<InfoFaixa>)GradeFaixa.ItemsSource) x.Marcada = false;
        }

        private static bool LerMm(System.Windows.Controls.TextBox campo, out double? valor)
        {
            valor = null;
            var t = (campo.Text ?? "").Trim().Replace(',', '.');
            if (t.Length == 0) return true;
            if (!double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return false;
            valor = v;
            return true;
        }

        private void AplicarFaixa_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var marcadas = _faixas.Where(f => f.Marcada).ToList();
                if (marcadas.Count == 0) { Avisar("Marque as plantas."); return; }
                if (!LerMm(FaixaSuperior, out var sup) || !LerMm(FaixaCorte, out var corte) || !LerMm(FaixaInferior, out var inf) || !LerMm(FaixaProfundidade, out var prof))
                {
                    Avisar("Use só números em milímetros (ex.: 1200).");
                    return;
                }
                if (sup == null && corte == null && inf == null && prof == null) { Avisar("Preencha ao menos um deslocamento."); return; }

                int ok;
                List<string> falhas;
                using (var t = new TransacaoSyncro(_doc, "Syncro: Faixa de vista"))
                {
                    t.Start();
                    (ok, falhas) = ModelosVista.AlterarFaixa(_doc, marcadas, sup, corte, inf, prof);
                    t.Commit();
                }
                Alteracoes += ok;
                CarregarFaixa();
                Status.Text = $"{ok} planta(s) alterada(s)" + (falhas.Count > 0 ? $", {falhas.Count} recusada(s) (veja Situação)." : ".");
            });
        }

        private void Recarregar()
        {
            var marcadas = new HashSet<long>(_vistas.Where(v => v.Marcada).Select(v => v.Id));
            _vistas = GestaoVistas.Listar(_doc);
            foreach (var v in _vistas)
            {
                v.Marcada = marcadas.Contains(v.Id);
                var vista = v;
                v.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName != nameof(InfoVista.Marcada)) return;
                    PreverUma(vista, Regra);
                    Status.Text = $"{Marcadas.Count} de {_vistas.Count} vista(s) marcada(s).";
                };
            }
            var tipoAtual = ComboTipo.SelectedItem as string;
            ComboTipo.ItemsSource = new[] { TodosTipos }.Concat(_vistas.Select(v => v.Tipo).Distinct().OrderBy(t => t)).ToList();
            ComboTipo.SelectedItem = tipoAtual ?? TodosTipos;
            Filtrar();
        }

        private IEnumerable<InfoVista> Visiveis => Grade.ItemsSource as IEnumerable<InfoVista> ?? Enumerable.Empty<InfoVista>();

        private List<InfoVista> Marcadas => _vistas.Where(v => v.Marcada).ToList();

        private void Filtrar()
        {
            var f = Filtro.Text ?? "";
            var tipo = ComboTipo.SelectedItem as string;
            Grade.ItemsSource = _vistas.Where(v =>
                (f.Length == 0 || v.Nome.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0)
                && (tipo == null || tipo == TodosTipos || v.Tipo == tipo)
                && (SoForaDeFolhas.IsChecked != true || v.Folha.Length == 0)).ToList();
            Previa();
        }

        private void Filtro_Changed(object sender, RoutedEventArgs e)
        {
            if (IsInitialized) Filtrar();
        }

        private void Marcar_Click(object sender, RoutedEventArgs e)
        {
            foreach (var v in Visiveis) v.Marcada = true;
            Previa();
        }

        private void Desmarcar_Click(object sender, RoutedEventArgs e)
        {
            foreach (var v in Visiveis) v.Marcada = false;
            Previa();
        }

        private TransformacaoTexto Regra => new TransformacaoTexto
        {
            Tipo = (TipoTransformacao)Math.Max(0, ComboOperacao.SelectedIndex),
            Texto = CampoTexto.Text ?? "",
            Substituto = CampoSubstituto.Text ?? "",
        };

        private void Regra_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized) return;
            var tipo = Regra.Tipo;
            PainelSubstituir.Visibility = tipo == TipoTransformacao.Substituir ? Vis.Visible : Vis.Collapsed;
            var usaTexto = tipo == TipoTransformacao.Definir || tipo == TipoTransformacao.Substituir
                           || tipo == TipoTransformacao.Prefixo || tipo == TipoTransformacao.Sufixo;
            CampoTexto.Visibility = RotuloTexto.Visibility = usaTexto ? Vis.Visible : Vis.Collapsed;
            RotuloTexto.Text = tipo == TipoTransformacao.Substituir ? "Localizar" : tipo == TipoTransformacao.Definir ? "Novo nome" : "Texto";
            Previa();
        }

        private void Previa()
        {
            var regra = Regra;
            foreach (var v in _vistas) PreverUma(v, regra);
            Status.Text = $"{Marcadas.Count} de {_vistas.Count} vista(s) marcada(s).";
        }

        private void Montar_Click(object sender, RoutedEventArgs e)
        {
            var campos = new[] { "Nome" }.Concat(_vistas.SelectMany(v => v.Campos.Keys)).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c == "Nome" ? 0 : 1).ThenBy(c => c, StringComparer.CurrentCulture).ToList();
            var ex = _vistas.FirstOrDefault(v => v.Marcada) ?? _vistas.FirstOrDefault();
            var exemplo = ex == null ? null : new Dictionary<string, string>(ex.Campos, StringComparer.OrdinalIgnoreCase) { ["Nome"] = ex.Nome };
            var padrao = MontadorNomeJanela.Abrir(this, CampoTexto.Text, campos, exemplo);
            if (padrao == null) return;
            ComboOperacao.SelectedIndex = (int)TipoTransformacao.Definir;
            CampoTexto.Text = padrao;
        }

        private static void PreverUma(InfoVista v, TransformacaoTexto regra)
        {
            if (!v.Marcada) { v.NovoNome = null; return; }
            var campos = new Dictionary<string, string>(v.Campos, StringComparer.OrdinalIgnoreCase) { ["Nome"] = v.Nome };
            v.NovoNome = regra.Aplicar(v.Nome, campos);
        }

        private bool TemMarcadas()
        {
            if (Marcadas.Count > 0) return true;
            Avisar("Marque ao menos uma vista.");
            return false;
        }

        private void Executar(string nomeTransacao, Func<(int, List<string>)> acao, string verbo)
        {
            int ok;
            List<string> falhas;
            using (var t = new TransacaoSyncro(_doc, "Syncro: " + nomeTransacao))
            {
                t.Start();
                (ok, falhas) = acao();
                t.Commit();
            }
            Alteracoes += ok;
            Recarregar();
            Status.Text = $"{ok} vista(s) {verbo}" + (falhas.Count > 0 ? $", {falhas.Count} falha(s)." : ".");
            if (falhas.Count > 0) Mensagem.Mostrar(this, "Algumas vistas não foram alteradas", string.Join("\n", falhas.Take(30)));
        }

        private void Renomear_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!TemMarcadas()) return;
                Previa();
                var nomes = Marcadas.Where(v => !string.IsNullOrWhiteSpace(v.NovoNome) && v.NovoNome != v.Nome)
                    .ToDictionary(v => v.Id, v => v.NovoNome.Trim());
                if (nomes.Count == 0) { Avisar("Nenhum nome vai mudar com esta regra."); return; }
                Executar("Renomear vistas", () => GestaoVistas.Renomear(_doc, nomes), "renomeada(s)");
            });
        }

        private void AplicarModelo_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!TemMarcadas()) return;
                if (!(ComboModelo.SelectedItem is View modelo)) { Avisar("Escolha o modelo de vista."); return; }
                Executar("Aplicar modelo de vista", () => GestaoVistas.AplicarModelo(_doc, Marcadas.Select(v => v.Id), modelo.Id), "atualizada(s)");
            });
        }

        private void Duplicar_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!TemMarcadas()) return;
                if (!int.TryParse(Copias.Text, out var copias) || copias < 1 || copias > 20) { Avisar("Cópias: de 1 a 20."); return; }
                var opcao = ComboDuplicar.SelectedIndex == 1 ? ViewDuplicateOption.WithDetailing
                    : ComboDuplicar.SelectedIndex == 2 ? ViewDuplicateOption.AsDependent : ViewDuplicateOption.Duplicate;
                Executar("Duplicar vistas", () => GestaoVistas.Duplicar(_doc, Marcadas.Select(v => v.Id), opcao, copias), "criada(s)");
            });
        }

        private void Excluir_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!TemMarcadas()) return;
                var naFolha = Marcadas.Count(v => v.Folha.Length > 0);
                var aviso = $"Excluir {Marcadas.Count} vista(s)?" + (naFolha > 0 ? $" {naFolha} delas estão em folhas e sairão das folhas." : "")
                            + " Dá para desfazer com Ctrl+Z no Revit.";
                if (!Mensagem.Confirmar(this, "Excluir vistas", aviso, "Excluir")) return;
                Executar("Excluir vistas", () => GestaoVistas.Excluir(_doc, Marcadas.Select(v => v.Id), _doc.ActiveView.Id), "excluída(s)");
            });
        }
    }
}
