using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Autodesk.Revit.DB;
using Syncro.Interface.Tema;
using Syncro.Nucleo;
using Syncro.Nucleo.Planilhas;
using Syncro.Revit;

namespace Syncro.Interface.Folhas
{
    /// <summary>Criar folhas em lote (sequência ou planilha) e duplicar folhas com as vistas.</summary>
    public partial class CriarFolhasJanela
    {
        private const string SemCarimbo = "(sem carimbo)";
        private readonly Document _doc;
        private readonly ObservableCollection<LinhaFolhaNova> _novas = new ObservableCollection<LinhaFolhaNova>();
        private IList<InfoFolha> _folhas;
        private readonly IList<FamilySymbol> _carimbos;

        /// <summary>Total de folhas criadas (para o log).</summary>
        public int Criadas { get; private set; }

        /// <summary>Cria a tela.</summary>
        public CriarFolhasJanela(Document doc)
        {
            InitializeComponent();
            _doc = doc;
            _carimbos = CriacaoFolhas.Carimbos(doc);
            ComboCarimbo.ItemsSource = new[] { SemCarimbo }.Concat(_carimbos.Select(c => $"{c.FamilyName}: {c.Name}")).ToList();
            ComboCarimbo.SelectedIndex = _carimbos.Count > 0 ? 1 : 0;
            GradeNovas.ItemsSource = _novas;
            _novas.CollectionChanged += (s, e) => NoRevit(() => Validar());
            CarimboConverter.ItemsSource = _carimbos.Select(c => $"{c.FamilyName}: {c.Name}").ToList();
            CarimboConverter.SelectedIndex = _carimbos.Count > 0 ? 0 : -1;
            OperacaoRenomear.ItemsSource = TransformacaoTexto.Nomes.Take((int)TipoTransformacao.Limpar).ToList();
            OperacaoRenomear.SelectedIndex = (int)TipoTransformacao.Substituir;
            CarregarFolhas();
            CarregarExistentes();
            CarregarRevisoes();
        }

        // ---------------- Folhas existentes ----------------

        private IList<InfoFolhaEditavel> _existentes = new List<InfoFolhaEditavel>();

        private void CarregarExistentes()
        {
            _existentes = EdicaoFolhas.Listar(_doc);
            FiltrarExistentes();
        }

        private void CarregarRevisoes()
        {
            ComboRevisoes.ItemsSource = EdicaoFolhas.Revisoes(_doc);
            if (ComboRevisoes.Items.Count > 0) ComboRevisoes.SelectedIndex = ComboRevisoes.Items.Count - 1;
        }

        private void FiltrarExistentes()
        {
            var f = FiltroExistentes.Text ?? "";
            GradeExistentes.ItemsSource = _existentes.Where(x =>
                (f.Length == 0 || (x.Numero ?? "").IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0
                               || (x.Nome ?? "").IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0)
                && (SoMarcadores.IsChecked != true || x.Marcador)).ToList();
            AtualizarStatusExistentes();
        }

        private void AtualizarStatusExistentes()
        {
            var pendentes = _existentes.Count(x => x.Mudou);
            Status.Text = $"{_existentes.Count} folha(s), {_existentes.Count(x => x.Marcada)} marcada(s)" + (pendentes > 0 ? $", {pendentes} com alteração pendente." : ".");
        }

        private void FiltroExistentes_Changed(object sender, RoutedEventArgs e)
        {
            if (IsInitialized) FiltrarExistentes();
        }

        private IEnumerable<InfoFolhaEditavel> VisiveisExistentes => GradeExistentes.ItemsSource as IEnumerable<InfoFolhaEditavel> ?? Enumerable.Empty<InfoFolhaEditavel>();

        private List<InfoFolhaEditavel> MarcadasExistentes()
        {
            var m = _existentes.Where(x => x.Marcada).ToList();
            if (m.Count == 0) Avisar("Marque as folhas primeiro (caixa à esquerda).");
            return m;
        }

        private void MarcarExistentes_Click(object sender, RoutedEventArgs e)
        {
            foreach (var x in VisiveisExistentes) x.Marcada = true;
            AtualizarStatusExistentes();
        }

        private void DesmarcarExistentes_Click(object sender, RoutedEventArgs e)
        {
            foreach (var x in VisiveisExistentes) x.Marcada = false;
            AtualizarStatusExistentes();
        }

        private void Renomear_Click(object sender, RoutedEventArgs e)
        {
            GradeExistentes.CommitEdit(DataGridEditingUnit.Row, true);
            var marcadas = MarcadasExistentes();
            if (marcadas.Count == 0) return;
            var regra = new TransformacaoTexto
            {
                Tipo = (TipoTransformacao)Math.Max(0, OperacaoRenomear.SelectedIndex),
                Texto = TextoRenomear.Text ?? "",
                Substituto = SubstitutoRenomear.Text ?? "",
            };
            var nome = CampoNome.IsChecked == true;
            foreach (var f in marcadas)
            {
                var campos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Número"] = f.Numero, ["Nome"] = f.Nome };
                if (nome) f.Nome = regra.Aplicar(f.Nome, campos);
                else f.Numero = regra.Aplicar(f.Numero, campos);
            }
            EdicaoFolhas.Validar(_existentes);
            AtualizarStatusExistentes();
        }

        private void Descartar_Click(object sender, RoutedEventArgs e)
        {
            foreach (var f in _existentes) f.Descartar();
            AtualizarStatusExistentes();
        }

        private void AplicarExistentes_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                GradeExistentes.CommitEdit(DataGridEditingUnit.Row, true);
                EdicaoFolhas.LimparParametrosIguais(_doc, _existentes);
                var pendentes = _existentes.Count(x => x.Mudou);
                if (pendentes == 0) { Avisar("Nenhuma alteração pendente."); return; }
                if (EdicaoFolhas.Validar(_existentes) > 0) { Avisar("Há números vazios ou repetidos (coluna Situação)."); return; }
                if (!Mensagem.Confirmar(this, "Aplicar alterações", $"Gravar as alterações de {pendentes} folha(s)? Dá para desfazer com Ctrl+Z no Revit.", "Aplicar")) return;

                int ok;
                List<string> falhas;
                using (var t = new TransacaoSyncro(_doc, "Syncro: Editar folhas"))
                {
                    t.Start();
                    (ok, falhas) = EdicaoFolhas.Aplicar(_doc, _existentes);
                    t.Commit();
                }
                Criadas += ok;
                CarregarExistentes();
                CarregarFolhas();
                Status.Text = $"{ok} folha(s) alterada(s)" + (falhas.Count > 0 ? $", {falhas.Count} aviso(s)." : ".");
                if (falhas.Count > 0) Mensagem.Mostrar(this, "Avisos", string.Join("\n", falhas.Take(30)));
            });
        }

        private void ExportarFolhas_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var caminho = Dialogos.SalvarPlanilha($"Folhas - {_doc.Title}");
                if (caminho == null) return;
                try
                {
                    var n = EdicaoFolhas.Exportar(_doc, caminho);
                    if (Mensagem.Confirmar(this, "Planilha gerada", $"{n} folha(s) exportada(s).\nAbrir a planilha agora?", "Abrir", "Fechar"))
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(caminho) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    Avisar("Não foi possível salvar a planilha. Ela está aberta no Excel?\n\n" + ex.Message);
                }
            });
        }

        private void ImportarFolhas_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var caminho = Dialogos.AbrirPlanilha();
                if (caminho == null) return;
                try
                {
                    var (atualizadas, novas, avisos) = EdicaoFolhas.Importar(PlanilhaXlsx.Ler(caminho), _existentes);
                    EdicaoFolhas.LimparParametrosIguais(_doc, _existentes);
                    EdicaoFolhas.Validar(_existentes);
                    foreach (var n in novas) _novas.Add(n);
                    FiltrarExistentes();
                    var msg = $"{_existentes.Count(x => x.Mudou)} folha(s) com alteração pendente (confira e clique em Aplicar alterações).";
                    if (novas.Count > 0) msg += $"\n{novas.Count} folha(s) nova(s) foram para a aba Novas folhas.";
                    if (avisos.Count > 0) msg += "\n\n" + string.Join("\n", avisos.Take(20));
                    Mensagem.Mostrar(this, "Planilha lida", msg);
                }
                catch (Exception ex)
                {
                    Avisar("Não foi possível ler a planilha: " + ex.Message);
                }
            });
        }

        private void Converter_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var marcadores = _existentes.Where(x => x.Marcada && x.Marcador).ToList();
                if (marcadores.Count == 0) { Avisar("Marque marcadores de posição (use Só marcadores para achar)."); return; }
                if (CarimboConverter.SelectedIndex < 0) { Avisar("O projeto não tem carimbo carregado."); return; }
                if (_existentes.Any(x => x.Mudou) && !Mensagem.Confirmar(this, "Alterações pendentes",
                        "Há alterações pendentes que ainda não foram aplicadas. Elas serão descartadas. Continuar?", "Continuar")) return;

                int ok;
                List<string> falhas;
                using (var t = new TransacaoSyncro(_doc, "Syncro: Converter marcadores em folhas"))
                {
                    t.Start();
                    (ok, falhas) = EdicaoFolhas.ConverterMarcadores(_doc, marcadores.Select(m => m.Id), _carimbos[CarimboConverter.SelectedIndex].Id);
                    t.Commit();
                }
                Criadas += ok;
                CarregarExistentes();
                CarregarFolhas();
                Status.Text = $"{ok} marcador(es) convertido(s) em folha.";
                if (falhas.Count > 0) Mensagem.Mostrar(this, "Avisos", string.Join("\n", falhas.Take(30)));
            });
        }

        private void AtribuirRevisao_Click(object sender, RoutedEventArgs e) => MudarRevisao(true);

        private void RetirarRevisao_Click(object sender, RoutedEventArgs e) => MudarRevisao(false);

        private void MudarRevisao(bool adicionar)
        {
            NoRevit(() =>
            {
                if (!(ComboRevisoes.SelectedItem is InfoRevisao rev)) { Avisar("Escolha ou crie uma revisão."); return; }
                var marcadas = MarcadasExistentes();
                if (marcadas.Count == 0) return;
                int ok;
                List<string> falhas;
                using (var t = new TransacaoSyncro(_doc, adicionar ? "Syncro: Atribuir revisão" : "Syncro: Retirar revisão"))
                {
                    t.Start();
                    (ok, falhas) = EdicaoFolhas.AtribuirRevisao(_doc, marcadas.Select(m => m.Id), rev.Id, adicionar);
                    t.Commit();
                }
                Criadas += ok;
                var marcadasIds = new HashSet<long>(marcadas.Select(m => m.Id));
                CarregarExistentes();
                foreach (var f in _existentes.Where(x => marcadasIds.Contains(x.Id))) f.Marcada = true;
                Status.Text = $"Revisão {(adicionar ? "atribuída a" : "retirada de")} {ok} folha(s).";
                if (falhas.Count > 0) Mensagem.Mostrar(this, "Avisos", string.Join("\n", falhas.Take(30)));
            });
        }

        private void CriarRevisao_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (string.IsNullOrWhiteSpace(RevDescricao.Text)) { Avisar("Informe a descrição da revisão."); return; }
                using (var t = new TransacaoSyncro(_doc, "Syncro: Criar revisão"))
                {
                    t.Start();
                    EdicaoFolhas.CriarRevisao(_doc, RevDescricao.Text.Trim(), RevData.Text, RevPara.Text, RevPor.Text);
                    t.Commit();
                }
                RevDescricao.Text = RevData.Text = RevPara.Text = RevPor.Text = "";
                CarregarRevisoes();
                Status.Text = "Revisão criada. Ela está selecionada na lista: marque as folhas e clique em Atribuir às marcadas.";
            });
        }

        // ---------------- Novas ----------------

        private void Gerar_Click(object sender, RoutedEventArgs e)
        {
            int.TryParse(Inicio.Text, out var inicio);
            if (!int.TryParse(Passo.Text, out var passo) || passo == 0) passo = 1;
            int.TryParse(Digitos.Text, out var digitos);
            if (!int.TryParse(Quantidade.Text, out var qtd) || qtd < 1 || qtd > 500) { Avisar("Quantidade: de 1 a 500."); return; }
            foreach (var n in Numeracao.Gerar(Prefixo.Text, inicio, passo, digitos, qtd))
                _novas.Add(new LinhaFolhaNova { Numero = n, Nome = NomeBase.Text ?? "" });
        }

        private void Importar_Click(object sender, RoutedEventArgs e)
        {
            var caminho = Dialogos.AbrirPlanilha();
            if (caminho == null) return;
            try
            {
                var linhas = PlanilhaXlsx.Ler(caminho).First().Linhas;
                if (linhas.Count < 2) { Avisar("A planilha precisa de cabeçalho e ao menos uma linha."); return; }
                var cab = linhas[0];
                foreach (var l in linhas.Skip(1))
                {
                    if (l.Count == 0 || string.IsNullOrWhiteSpace(l[0])) continue;
                    var nova = new LinhaFolhaNova { Numero = l[0].Trim(), Nome = l.Count > 1 ? l[1] : "" };
                    for (var c = 2; c < cab.Count && c < l.Count; c++)
                        if (!string.IsNullOrWhiteSpace(cab[c]) && !string.IsNullOrEmpty(l[c])) nova.Parametros[cab[c].Trim()] = l[c];
                    _novas.Add(nova);
                }
            }
            catch (Exception ex)
            {
                Avisar("Não foi possível ler a planilha: " + ex.Message);
            }
        }

        private void Limpar_Click(object sender, RoutedEventArgs e) => _novas.Clear();

        private void RemoverLinhas_Click(object sender, RoutedEventArgs e)
        {
            foreach (var l in GradeNovas.SelectedItems.OfType<LinhaFolhaNova>().ToList()) _novas.Remove(l);
        }

        private int Validar()
        {
            var existentes = CriacaoFolhas.NumerosExistentes(_doc);
            var naLista = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var problemas = 0;
            foreach (var l in _novas)
            {
                var n = (l.Numero ?? "").Trim();
                l.Situacao = n.Length == 0 ? "Sem número"
                    : existentes.Contains(n) ? "Número já existe no projeto"
                    : !naLista.Add(n) ? "Número repetido na lista"
                    : "";
                if (l.Situacao.Length > 0) problemas++;
            }
            Status.Text = $"{_novas.Count} folha(s) na lista" + (problemas > 0 ? $", {problemas} com problema." : ".");
            return problemas;
        }

        private void Criar_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                GradeNovas.CommitEdit(DataGridEditingUnit.Row, true);
                if (_novas.Count == 0) { Avisar("A lista está vazia."); return; }
                if (Validar() > 0) { Avisar("Corrija as linhas com problema (coluna Situação)."); return; }
                var marcador = Marcador.IsChecked == true;
                var carimbo = ComboCarimbo.SelectedIndex > 0 ? _carimbos[ComboCarimbo.SelectedIndex - 1].Id : ElementId.InvalidElementId;

                int ok;
                List<string> falhas;
                using (var t = new TransacaoSyncro(_doc, "Syncro: Criar folhas"))
                {
                    t.Start();
                    (ok, falhas) = CriacaoFolhas.Criar(_doc, _novas.ToList(), carimbo, marcador);
                    t.Commit();
                }
                Criadas += ok;
                _novas.Clear();
                CarregarFolhas();
                Status.Text = $"{ok} folha(s) criada(s)" + (falhas.Count > 0 ? $", {falhas.Count} aviso(s)." : ".");
                if (falhas.Count > 0) Mensagem.Mostrar(this, "Avisos", string.Join("\n", falhas.Take(30)));
            });
        }

        // ---------------- Duplicar ----------------

        private void CarregarFolhas()
        {
            _folhas = CriacaoFolhas.Folhas(_doc);
            FiltrarFolhas();
        }

        private void FiltrarFolhas()
        {
            var f = FiltroFolhas.Text ?? "";
            GradeFolhas.ItemsSource = _folhas.Where(x => f.Length == 0
                || x.Numero.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0
                || x.Nome.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
        }

        private void FiltroFolhas_TextChanged(object sender, TextChangedEventArgs e) => FiltrarFolhas();

        private void Duplicar_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                var marcadas = _folhas.Where(f => f.Marcada).Select(f => f.Id).ToList();
                if (marcadas.Count == 0) { Avisar("Marque as folhas que quer duplicar."); return; }
                if (!int.TryParse(CopiasFolha.Text, out var copias) || copias < 1 || copias > 20) { Avisar("Quantidade: de 1 a 20."); return; }

                int ok;
                List<string> falhas;
                using (var t = new TransacaoSyncro(_doc, "Syncro: Duplicar folhas"))
                {
                    t.Start();
                    (ok, falhas) = CriacaoFolhas.Duplicar(_doc, marcadas, copias, Sufixo.Text ?? "", ComVistas.IsChecked == true, CopiarParametros.IsChecked == true);
                    t.Commit();
                }
                Criadas += ok;
                CarregarFolhas();
                Status.Text = $"{ok} folha(s) criada(s)" + (falhas.Count > 0 ? $", {falhas.Count} aviso(s)." : ".");
                if (falhas.Count > 0) Mensagem.Mostrar(this, "Avisos", string.Join("\n", falhas.Take(30)));
            });
        }
    }
}
