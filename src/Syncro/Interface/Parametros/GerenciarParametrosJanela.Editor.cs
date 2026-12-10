using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Parametros;
using Syncro.Revit;

namespace Syncro.Interface.Parametros
{
    /// <summary>Linha do editor: um parâmetro do arquivo de compartilhados.</summary>
    public sealed class ItemCompartilhado : ModeloNotificavel
    {
        private bool _marcado;
        private readonly Func<int, string> _nomeGrupo;

        /// <summary>Cria a linha.</summary>
        public ItemCompartilhado(ParametroCompartilhado p, Func<int, string> nomeGrupo)
        {
            Parametro = p;
            _nomeGrupo = nomeGrupo;
        }

        /// <summary>Parâmetro do arquivo.</summary>
        public ParametroCompartilhado Parametro { get; }

        /// <summary>Marcado.</summary>
        public bool Marcado { get => _marcado; set => Definir(ref _marcado, value); }

        /// <summary>Nome (editável).</summary>
        public string Nome { get => Parametro.Nome; set { Parametro.Nome = (value ?? "").Trim(); Avisar(); } }

        /// <summary>Nome do grupo.</summary>
        public string GrupoNome => _nomeGrupo(Parametro.Grupo);

        /// <summary>Tipo de dado.</summary>
        public string TipoDado => Parametro.TipoDado;

        /// <summary>Descrição (editável).</summary>
        public string Descricao { get => Parametro.Descricao; set { Parametro.Descricao = value; Avisar(); } }

        /// <summary>Visível.</summary>
        public bool Visivel { get => Parametro.Visivel; set { Parametro.Visivel = value; Avisar(); } }

        /// <summary>Editável pelo usuário.</summary>
        public bool Editavel { get => Parametro.EditavelPeloUsuario; set { Parametro.EditavelPeloUsuario = value; Avisar(); } }

        /// <summary>Ocultar quando vazio.</summary>
        public bool OcultarSemValor { get => Parametro.OcultarSemValor; set { Parametro.OcultarSemValor = value; Avisar(); } }

        /// <summary>GUID.</summary>
        public string Guid => Parametro.Guid;

        /// <summary>Atualiza colunas calculadas (grupo, GUID).</summary>
        public void Atualizar()
        {
            Avisar(nameof(GrupoNome));
            Avisar(nameof(Guid));
        }
    }

    /// <summary>Aba "Editor de compartilhados" do Gerenciar parâmetros.</summary>
    public partial class GerenciarParametrosJanela
    {
        private ArquivoCompartilhados _arquivoEditor;
        private string _caminhoEditor;
        private List<ItemCompartilhado> _itensEditor = new List<ItemCompartilhado>();
        private bool _editorAlterado;

        private void CarregarEditor()
        {
            _caminhoEditor = _doc.Application.SharedParametersFilename;
            _itensEditor = new List<ItemCompartilhado>();
            _arquivoEditor = null;
            if (!CriacaoParametros.TemArquivoCompartilhado(_doc.Application))
            {
                GradeEditor.ItemsSource = null;
                GradeGruposEditor.ItemsSource = null;
                return;
            }
            try
            {
                _arquivoEditor = ArquivoCompartilhados.Ler(_caminhoEditor);
            }
            catch (Exception ex)
            {
                Status.Text = "Não foi possível ler o arquivo de compartilhados: " + ex.Message;
                return;
            }
            _itensEditor = _arquivoEditor.Parametros.Select(p => new ItemCompartilhado(p, NomeGrupo)).ToList();
            foreach (var i in _itensEditor) i.PropertyChanged += (s, e) => { if (e.PropertyName != nameof(ItemCompartilhado.Marcado)) _editorAlterado = true; };
            AtualizarGruposEditor();
            FiltrarEditor();
            _editorAlterado = false;
        }

        private string NomeGrupo(int id) => _arquivoEditor?.Grupos.FirstOrDefault(g => g.Id == id)?.Nome ?? $"(grupo {id})";

        private void AtualizarGruposEditor()
        {
            var lista = new ObservableCollection<GrupoCompartilhado>(_arquivoEditor.Grupos.OrderBy(g => g.Nome, StringComparer.CurrentCulture));
            var selecionado = GradeGruposEditor.SelectedItem as GrupoCompartilhado;
            GradeGruposEditor.ItemsSource = lista;
            GradeGruposEditor.SelectedItem = selecionado != null ? lista.FirstOrDefault(g => g.Id == selecionado.Id) : null;
            GrupoDestino.ItemsSource = lista;
            if (GrupoDestino.SelectedIndex < 0 && lista.Count > 0) GrupoDestino.SelectedIndex = 0;
        }

        private void FiltrarEditor()
        {
            if (_arquivoEditor == null) return;
            var f = FiltroEditor.Text ?? "";
            var grupo = SoGrupoSelecionado.IsChecked == true ? GradeGruposEditor.SelectedItem as GrupoCompartilhado : null;
            GradeEditor.ItemsSource = _itensEditor.Where(i =>
                (f.Length == 0 || i.Nome.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0 || i.Descricao.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0)
                && (grupo == null || i.Parametro.Grupo == grupo.Id)).ToList();
        }

        private void FiltroEditor_Changed(object sender, RoutedEventArgs e)
        {
            if (IsInitialized) FiltrarEditor();
        }

        private void GrupoEditor_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (IsInitialized && SoGrupoSelecionado.IsChecked == true) FiltrarEditor();
        }

        private void GrupoEditor_Editado(object sender, DataGridCellEditEndingEventArgs e)
        {
            _editorAlterado = true;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                foreach (var i in _itensEditor) i.Atualizar(); // nome do grupo mudou
                AtualizarGruposEditor();
            }));
        }

        private bool TemArquivoEditor()
        {
            if (_arquivoEditor != null) return true;
            Avisar("Nenhum arquivo de compartilhados carregado. Escolha ou crie um no topo da janela.");
            return false;
        }

        private List<ItemCompartilhado> MarcadosEditor()
        {
            var m = _itensEditor.Where(i => i.Marcado).ToList();
            if (m.Count == 0) Avisar("Marque os parâmetros na lista.");
            return m;
        }

        private void NovoGrupo_Click(object sender, RoutedEventArgs e)
        {
            if (!TemArquivoEditor()) return;
            var nome = (NomeGrupoNovo.Text ?? "").Trim();
            if (nome.Length == 0) { Avisar("Digite o nome do grupo novo."); return; }
            _arquivoEditor.NovoGrupo(nome);
            NomeGrupoNovo.Text = "";
            _editorAlterado = true;
            AtualizarGruposEditor();
        }

        private void ExcluirGrupo_Click(object sender, RoutedEventArgs e)
        {
            if (!TemArquivoEditor()) return;
            if (!(GradeGruposEditor.SelectedItem is GrupoCompartilhado g)) { Avisar("Selecione o grupo."); return; }
            if (_arquivoEditor.Parametros.Any(p => p.Grupo == g.Id)) { Avisar("O grupo tem parâmetros. Mova ou exclua os parâmetros antes."); return; }
            _arquivoEditor.Grupos.Remove(g);
            _editorAlterado = true;
            AtualizarGruposEditor();
        }

        private void MoverParaGrupo_Click(object sender, RoutedEventArgs e)
        {
            if (!TemArquivoEditor()) return;
            if (!(GrupoDestino.SelectedItem is GrupoCompartilhado g)) { Avisar("Escolha o grupo de destino."); return; }
            var m = MarcadosEditor();
            foreach (var i in m) { i.Parametro.Grupo = g.Id; i.Atualizar(); }
            if (m.Count > 0) _editorAlterado = true;
            FiltrarEditor();
        }

        private void NovoGuid_Click(object sender, RoutedEventArgs e)
        {
            if (!TemArquivoEditor()) return;
            var m = MarcadosEditor();
            if (m.Count == 0) return;
            if (!Mensagem.Confirmar(this, "Novo GUID",
                    $"Gerar GUID novo para {m.Count} parâmetro(s)? Para o Revit eles viram outros parâmetros: projetos e famílias que já usam os atuais não vão reconhecer os novos.",
                    "Gerar GUID")) return;
            foreach (var i in m) { ArquivoCompartilhados.NovoGuid(i.Parametro); i.Atualizar(); }
            _editorAlterado = true;
        }

        private void ExcluirDoArquivo_Click(object sender, RoutedEventArgs e)
        {
            if (!TemArquivoEditor()) return;
            var m = MarcadosEditor();
            if (m.Count == 0) return;
            if (!Mensagem.Confirmar(this, "Excluir do arquivo",
                    $"Excluir {m.Count} parâmetro(s) do arquivo de compartilhados? Projetos e famílias que já usam esses parâmetros continuam com eles; só o arquivo muda.",
                    "Excluir")) return;
            foreach (var i in m) _arquivoEditor.Parametros.Remove(i.Parametro);
            _itensEditor.RemoveAll(i => m.Contains(i));
            _editorAlterado = true;
            FiltrarEditor();
        }

        private void RecarregarEditor_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (_editorAlterado && !Mensagem.Confirmar(this, "Recarregar", "Descartar as alterações que não foram salvas?", "Descartar")) return;
                CarregarEditor();
            });
        }

        private void SalvarEditor_Click(object sender, RoutedEventArgs e)
        {
            NoRevit(() =>
            {
                if (!TemArquivoEditor()) return;
                GradeEditor.CommitEdit(DataGridEditingUnit.Row, true);
                GradeGruposEditor.CommitEdit(DataGridEditingUnit.Row, true);
                var problemas = _arquivoEditor.Validar();
                if (problemas.Count > 0) { Mensagem.Mostrar(this, "Corrija antes de salvar", string.Join("\n", problemas.Take(30))); return; }
                if (!Mensagem.Confirmar(this, "Salvar arquivo de compartilhados",
                        $"Gravar as alterações em {_caminhoEditor}? Uma cópia do arquivo atual fica em .bak ao lado.", "Salvar")) return;
                try
                {
                    _arquivoEditor.Salvar(_caminhoEditor);
                }
                catch (Exception ex)
                {
                    Avisar("Não foi possível salvar: " + ex.Message);
                    return;
                }
                _editorAlterado = false;
                AtualizarArquivo(); // relê definições e o editor
                Status.Text = "Arquivo de compartilhados salvo (cópia anterior em .bak).";
            });
        }
    }
}
