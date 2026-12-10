using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Microsoft.Win32;
using Syncro.Interface.Html;
using Syncro.Nucleo.Json;
using Syncro.Nucleo.TabelaPesquisa;
using Syncro.Revit;

namespace Syncro.Interface.TabelaPesquisa
{
    /// <summary>
    /// Janela do Adicionar Lookup Table (página Web/ferramentas/tabela-pesquisa.html).
    /// Métodos para a página: iniciar, escolherCsv, recarregar e aplicar.
    /// </summary>
    public sealed class TabelaPesquisaJanela : JanelaHtml
    {
        private static string _ultimaPasta;

        private readonly Document _doc;
        private EstadoFamiliaTabela _familia;
        private string _caminho;
        private TabelaPesquisaCsv _tabela;
        private RegraAlimentacao _alimentacao;

        /// <summary>Tabelas adicionadas enquanto a janela esteve aberta (para o log).</summary>
        public int Adicionadas { get; private set; }

        /// <summary>Abre a janela para a família.</summary>
        public TabelaPesquisaJanela(Document doc) : base("ferramentas/tabela-pesquisa.html")
        {
            _doc = doc;
            Title = "Adicionar Lookup Table";
            Width = 1040;
            Height = 760;
            MinWidth = 780;
            MinHeight = 560;

            RegistrarNoRevit("iniciar", _ => Estado());
            Registrar("escolherCsv", _ => EscolherCsv());
            RegistrarNoRevit("recarregar", _ =>
            {
                if (_caminho != null) LerCsv(_caminho);
                return Estado();
            });
            RegistrarNoRevit("aplicar", Aplicar);
        }

        // ------------------------------------------------------------------ leitura

        private object Estado()
        {
            _familia = TabelaPesquisaFamilia.Ler(_doc);
            if (_tabela != null) _alimentacao = FormulasTabela.Alimentacao(_tabela, _familia.Ordem);
            return new Dictionary<string, object>
            {
                ["ehFamilia"] = _familia.EhFamilia,
                ["familia"] = new Dictionary<string, object>
                {
                    ["nome"] = _familia.Nome,
                    ["categoria"] = _familia.Categoria,
                    ["tipos"] = _familia.Tipos.Count,
                    ["tabelas"] = _familia.Tabelas,
                },
                ["previa"] = _tabela == null ? null : Previa(),
            };
        }

        private object EscolherCsv()
        {
            var dialogo = new OpenFileDialog
            {
                Title = "CSV da tabela de pesquisa",
                Filter = "Tabela de pesquisa (*.csv)|*.csv",
            };
            var pasta = _caminho != null ? Path.GetDirectoryName(_caminho) : _ultimaPasta;
            if (!string.IsNullOrEmpty(pasta) && Directory.Exists(pasta)) dialogo.InitialDirectory = pasta;
            if (dialogo.ShowDialog(this) != true) return null;

            LerCsv(dialogo.FileName);
            _ultimaPasta = Path.GetDirectoryName(dialogo.FileName);
            _alimentacao = FormulasTabela.Alimentacao(_tabela, _familia?.Ordem);
            return new Dictionary<string, object> { ["previa"] = Previa() };
        }

        private void LerCsv(string caminho)
        {
            byte[] bytes;
            try
            {
                using (var fs = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var ms = new MemoryStream())
                {
                    fs.CopyTo(ms);
                    bytes = ms.ToArray();
                }
            }
            catch (IOException ex)
            {
                throw new InvalidOperationException("Não foi possível ler o CSV: " + ex.Message);
            }
            try
            {
                _tabela = TabelaPesquisaCsv.Ler(TabelaPesquisaCsv.Decodificar(bytes), caminho);
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidOperationException(ex.Message);
            }
            _caminho = caminho;
        }

        private object Previa()
        {
            var t = _tabela;
            var chave = t.Chave;
            InfoParametroTabela P(string nome) => _familia != null && _familia.Parametros.TryGetValue(nome, out var p) ? p : null;

            var colunas = t.Colunas.Select(c =>
            {
                var p = P(c.Nome);
                var ehChave = c == chave;
                return new Dictionary<string, object>
                {
                    ["Nome"] = c.Nome,
                    ["Tipo"] = c.Tipo,
                    ["Unidade"] = c.Unidade,
                    ["Existe"] = p != null,
                    ["Chave"] = ehChave,
                    ["Instancia"] = p?.Instancia ?? false,
                    ["FormulaAtual"] = p?.Formula ?? "",
                    ["Formula"] = ehChave || p == null ? null : FormulasTabela.Busca(t.Nome, c.Nome, chave.Nome, p.EhTexto),
                };
            }).ToList();

            var tipos = t.Tipos().Select(x => new Dictionary<string, object>
            {
                ["Nome"] = x.Nome,
                ["ValorChave"] = x.ValorChave,
                ["Linhas"] = x.Linhas,
                ["Existe"] = _familia?.Tipos.Contains(x.Nome) ?? false,
            }).ToList();

            var alim = _alimentacao ?? new RegraAlimentacao();
            var pAlim = P(FormulasTabela.ParametroAlimentacao);
            var temColuna = t.Colunas.Any(c => c.Nome == FormulasTabela.ParametroCaracteristicas);

            return new Dictionary<string, object>
            {
                ["arquivo"] = _caminho,
                ["nome"] = t.Nome,
                ["separador"] = t.Separador == ',' ? "vírgula" : t.Separador == ';' ? "ponto e vírgula" : t.Separador == '\t' ? "tab" : t.Separador.ToString(),
                ["linhas"] = t.Linhas.Count,
                ["substitui"] = _familia?.Tabelas.Contains(t.Nome) ?? false,
                ["chave"] = new Dictionary<string, object>
                {
                    ["Nome"] = chave.Nome,
                    ["Existe"] = P(chave.Nome) != null,
                    ["TemFormula"] = !string.IsNullOrEmpty(P(chave.Nome)?.Formula),
                },
                ["colunas"] = colunas,
                ["tipos"] = tipos,
                ["alimentacao"] = temColuna ? new Dictionary<string, object>
                {
                    ["Aplica"] = alim.Aplica,
                    ["Motivo"] = alim.Motivo,
                    ["Formula"] = alim.Formula,
                    ["Existe"] = pAlim != null,
                    ["Atual"] = pAlim?.Formula ?? "",
                    ["Resumo"] = alim.Aplica ? $"{alim.Potencias.Count} potência(s), {alim.Tensao} V, {alim.Fases}f" : null,
                } : null,
            };
        }

        // ------------------------------------------------------------------ aplicação

        private object Aplicar(object dados)
        {
            if (_tabela == null || _caminho == null) throw new InvalidOperationException("Escolha o CSV primeiro.");
            if (!File.Exists(_caminho)) throw new InvalidOperationException($"O CSV não está mais em {_caminho}.");

            var opcoes = new OpcoesTabelaPesquisa
            {
                CriarTipos = JsonSimples.Booleano(dados, "criarTipos", true),
                PreencherChave = JsonSimples.Booleano(dados, "preencherChave", true),
                Formulas = JsonSimples.Textos(dados, "formulas"),
                Alimentacao = JsonSimples.Booleano(dados, "alimentacao"),
            };
            var resultados = TabelaPesquisaFamilia.Aplicar(_doc, _caminho, _tabela, opcoes, _alimentacao);
            Adicionadas++;

            var tiposCriados = resultados.Count(r => r.Alvo == "tipo" && r.Situacao.StartsWith("Criado", StringComparison.Ordinal));
            var formulas = resultados.Count(r => r.Alvo == "parametro" && r.Ok);
            var falhas = resultados.Count(r => !r.Ok);
            var resumo = $"{_tabela.Nome}: tabela carregada, {tiposCriados} tipo(s) criado(s), {formulas} fórmula(s)" +
                         (falhas > 0 ? $", {falhas} com problema (veja a coluna Situação)" : "");

            var estado = (Dictionary<string, object>)Estado();
            estado["resultados"] = resultados;
            estado["resumo"] = resumo;
            estado["falhas"] = falhas;
            return estado;
        }
    }
}
