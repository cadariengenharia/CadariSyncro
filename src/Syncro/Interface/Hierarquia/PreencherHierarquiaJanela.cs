using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Microsoft.Win32;
using Syncro.Infra;
using Syncro.Interface.Html;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Hierarquia;
using Syncro.Nucleo.Json;
using Syncro.Nucleo.Planilhas;
using Syncro.Revit;

namespace Syncro.Interface.Hierarquia
{
    /// <summary>
    /// Janela do Preencher hierarquia (página Web/ferramentas/preencher-hierarquia.html).
    /// Métodos para a página: iniciar, recarregar, escolherPlanilha, previa e preencher.
    /// </summary>
    public sealed class PreencherHierarquiaJanela : JanelaHtml
    {
        private static string _cacheCaminho;
        private static DateTime _cacheData;
        private static CatalogoHierarquia _cacheCatalogo;

        private readonly Document _doc;
        private CatalogoHierarquia _catalogo;
        private string _erroPlanilha;
        private EstadoFamilia _familia;

        /// <summary>Famílias preenchidas enquanto a janela esteve aberta (para o log).</summary>
        public int Preenchimentos { get; private set; }

        /// <summary>Parâmetros criados no total (para o log).</summary>
        public int Criados { get; private set; }

        /// <summary>Abre a janela para a família.</summary>
        public PreencherHierarquiaJanela(Document doc) : base("ferramentas/preencher-hierarquia.html")
        {
            _doc = doc;
            Title = "Preencher hierarquia";
            Width = 1000;
            Height = 760;
            MinWidth = 760;
            MinHeight = 560;

            RegistrarNoRevit("iniciar", _ => Estado(lerFamilia: true, forcarPlanilha: false));
            RegistrarNoRevit("recarregar", _ => Estado(lerFamilia: true, forcarPlanilha: true));
            Registrar("escolherPlanilha", _ => EscolherPlanilha());
            Registrar("previa", d => Previa(Item(d)));
            RegistrarNoRevit("preencher", Preencher);
        }

        // ------------------------------------------------------------------ planilha e família

        private object Estado(bool lerFamilia, bool forcarPlanilha)
        {
            if (lerFamilia || _familia == null) _familia = HierarquiaFamilia.Ler(_doc);
            CarregarPlanilha(forcarPlanilha);

            var caminho = Contexto.Configuracao.PlanilhaHierarquiaBim ?? "";
            return new Dictionary<string, object>
            {
                ["ehFamilia"] = _familia.EhFamilia,
                ["familia"] = new Dictionary<string, object> { ["nome"] = _familia.Nome, ["categoria"] = _familia.Categoria },
                ["planilha"] = caminho,
                ["erroPlanilha"] = _erroPlanilha,
                ["avisos"] = _catalogo?.Avisos ?? new List<string>(),
                ["itens"] = _catalogo?.Itens ?? new List<ItemHierarquia>(),
                ["atual"] = _familia.Atual,
                ["existentes"] = _familia.Existentes.ToList(),
            };
        }

        private void CarregarPlanilha(bool forcar)
        {
            _erroPlanilha = null;
            var caminho = Contexto.Configuracao.PlanilhaHierarquiaBim;
            if (string.IsNullOrWhiteSpace(caminho))
            {
                _catalogo = null;
                _erroPlanilha = "Escolha a planilha da hierarquia BIM (CA_Ordem-Hieraquica-BIM.xlsx). O Syncro guarda a escolha para as próximas vezes.";
                return;
            }
            try
            {
                if (!File.Exists(caminho)) throw new FileNotFoundException();
                var data = File.GetLastWriteTimeUtc(caminho);
                if (!forcar && _cacheCatalogo != null && _cacheCaminho == caminho && _cacheData == data)
                {
                    _catalogo = _cacheCatalogo;
                    return;
                }
                _catalogo = CatalogoHierarquia.Carregar(PlanilhaXlsx.Ler(caminho));
                _cacheCaminho = caminho;
                _cacheData = data;
                _cacheCatalogo = _catalogo;
            }
            catch (FileNotFoundException)
            {
                _catalogo = null;
                _erroPlanilha = $"Planilha não encontrada: {caminho}. Confira se a rede (Z:) está conectada ou escolha outro arquivo.";
            }
            catch (IOException ex)
            {
                _catalogo = null;
                _erroPlanilha = "Não foi possível ler a planilha: " + ex.Message;
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is InvalidDataException)
            {
                _catalogo = null;
                _erroPlanilha = ex.Message;
            }
        }

        private object EscolherPlanilha()
        {
            var atual = Contexto.Configuracao.PlanilhaHierarquiaBim;
            var dialogo = new OpenFileDialog
            {
                Title = "Planilha da hierarquia BIM",
                Filter = "Planilha do Excel (*.xlsx)|*.xlsx",
                FileName = string.IsNullOrWhiteSpace(atual) ? "CA_Ordem-Hieraquica-BIM.xlsx" : Path.GetFileName(atual),
            };
            try
            {
                var pasta = string.IsNullOrWhiteSpace(atual) ? null : Path.GetDirectoryName(atual);
                if (pasta != null && Directory.Exists(pasta)) dialogo.InitialDirectory = pasta;
            }
            catch { /* pasta inválida: abre na padrão */ }

            if (dialogo.ShowDialog(this) != true) return null; // a página mantém o que tem
            Contexto.Configuracao.PlanilhaHierarquiaBim = dialogo.FileName;
            try { Contexto.Configuracao.Salvar(); } catch { /* vale para esta sessão */ }
            return Estado(lerFamilia: false, forcarPlanilha: true);
        }

        // ------------------------------------------------------------------ prévia e preenchimento

        private ItemHierarquia Item(object dados)
        {
            if (_catalogo == null) throw new InvalidOperationException("A planilha da hierarquia não foi carregada.");
            var texto = JsonSimples.Texto(dados, "item");
            if (!int.TryParse(texto, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) || id < 0 || id >= _catalogo.Itens.Count)
                throw new InvalidOperationException("Linha da hierarquia inválida. Clique em Recarregar.");
            return _catalogo.Itens[id];
        }

        /// <summary>Nome completo para CA_Autor da Família (conta do Syncro ou lista da equipe).</summary>
        private static string Autor => Infra.SessaoSyncro.Atual?.Nome;

        private object Previa(ItemHierarquia item)
        {
            var valores = FormulasHierarquia.Montar(_catalogo, item, DateTime.Today, Autor);
            var controles = valores.Select(v => v.Controle).Where(c => c != null).Distinct().ToList();

            var linhas = valores.Select(v =>
            {
                var texto = !_familia.Existentes.Contains(v.Parametro) || _familia.Textos.Contains(v.Parametro);
                return new Dictionary<string, object>
                {
                    ["Parametro"] = v.Parametro,
                    ["Valor"] = v.Valor,
                    ["ValorSeVerdadeiro"] = v.ValorSeVerdadeiro,
                    ["Controle"] = v.Controle,
                    ["Atual"] = _familia.Atual.TryGetValue(v.Parametro, out var a) ? a : null,
                    // Como o valor aparece depois de gravado (para marcar o que muda).
                    ["Formatado"] = v.ValorSeVerdadeiro == null ? v.Valor : FormulasHierarquia.Formula(v, texto),
                    ["Vinculo"] = v.Instancia ? "Instância" : "Tipo",
                    ["VinculoAtual"] = _familia.Existentes.Contains(v.Parametro) ? (_familia.Instancias.Contains(v.Parametro) ? "Instância" : "Tipo") : null,
                };
            }).ToList();

            var omni = OmniClassDeco.Buscar(item);
            if (omni != null)
                linhas.Add(new Dictionary<string, object>
                {
                    ["Parametro"] = "Número OmniClass",
                    ["Valor"] = omni.ToString(),
                    ["ValorSeVerdadeiro"] = null,
                    ["Controle"] = null,
                    ["Atual"] = _familia.OmniClass,
                    ["Formatado"] = omni.Numero,
                    ["Vinculo"] = "Família",
                    ["VinculoAtual"] = "Família",
                });

            var tipos = _catalogo.Parametros.ToDictionary(p => p.Nome, p => p.TipoDado, StringComparer.Ordinal);
            var parametros = controles.Select(c => new Dictionary<string, object>
                {
                    ["Nome"] = c,
                    ["TipoDado"] = tipos.TryGetValue(c, out var t) ? t : "YESNO",
                    ["Existe"] = _familia.Existentes.Contains(c),
                    ["Obrigatorio"] = true,
                })
                .Concat(_catalogo.ParametrosDe(item.Especificacao)
                    .Where(p => !controles.Contains(p.Nome) && !FormulasHierarquia.ParametrosHierarquia.Contains(p.Nome))
                    .Select(p => new Dictionary<string, object>
                    {
                        ["Nome"] = p.Nome,
                        ["TipoDado"] = p.TipoDado,
                        ["Existe"] = _familia.Existentes.Contains(p.Nome),
                        ["Obrigatorio"] = false,
                    }))
                .ToList();

            var normal = CatalogoHierarquia.Normalizar(item.Especificacao);
            return new Dictionary<string, object>
            {
                ["valores"] = linhas,
                ["controle"] = controles.FirstOrDefault(),
                ["parametros"] = parametros,
                ["semColuna"] = !_catalogo.EspecificacoesComParametros.Any(e => CatalogoHierarquia.Normalizar(e) == normal),
            };
        }

        private object Preencher(object dados)
        {
            var item = Item(dados);
            var escolhidos = JsonSimples.Textos(dados, "parametros");

            // CA_Autor da Família leva o nome completo: na primeira vez, a pessoa confirma (fica salvo na conta).
            var sessao = Infra.SessaoSyncro.Atual;
            if (sessao != null && !sessao.NomeConfirmado)
            {
                var nome = Mensagem.PerguntarTexto(this, "Nome completo",
                    "O CA_Autor da Família recebe o seu nome completo, e a sigla (ex.: HVLO) vai para o log do Syncro. Confira o nome; ele fica salvo na sua conta.",
                    sessao.Nome);
                if (nome == null) throw new InvalidOperationException("Preenchimento cancelado: confirme o nome completo para o Autor da família.");
                Infra.SessaoSyncro.AtualizarNome(nome);
            }
            var valores = FormulasHierarquia.Montar(_catalogo, item, DateTime.Today, Autor);

            var resultados = HierarquiaFamilia.Aplicar(_doc, valores, escolhidos, OmniClassDeco.Buscar(item));
            var criados = resultados.Count(r => r.Criado);
            var formulas = resultados.Count(r => r.FormulaGravada);
            var falhas = resultados.Count(r => !r.Ok);
            Preenchimentos++;
            Criados += criados;

            var resumo = $"{item.Detalhe}: {criados} parâmetro(s) criado(s), {formulas} preenchido(s)" +
                         (falhas > 0 ? $", {falhas} com problema (veja a coluna Situação)" : "");
            return new Dictionary<string, object>
            {
                ["resultados"] = resultados,
                ["estado"] = Estado(lerFamilia: true, forcarPlanilha: false),
                ["resumo"] = resumo,
                ["falhas"] = falhas,
            };
        }
    }
}
