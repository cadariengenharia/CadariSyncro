using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Syncro.Interface.Html;
using Syncro.Interface.Tema;
using Syncro.Nucleo;
using Syncro.Nucleo.Json;
using Syncro.Revit;

namespace Syncro.Interface.Parametros
{
    /// <summary>
    /// Editar valores (página Web/ferramentas/editar-valores.html): escolhe elementos (seleção, vista ou projeto),
    /// um parâmetro e uma operação (definir, substituir, prefixo, sufixo, maiúsculas, numerar...), mostra a prévia e aplica.
    /// A coluna Novo valor também pode ser editada à mão antes de aplicar. O filtro pelo valor atual limita a lista
    /// (e a operação) aos elementos que casam; "Selecionar no Revit" seleciona esses elementos.
    ///
    /// Métodos para a página: iniciar, escopo, categorias, parametro, filtrar, previa, montar, selecionar e aplicar.
    /// A prévia é calculada aqui (TransformacaoTexto, FiltroValor e Numeracao do Syncro.Nucleo), não no JavaScript.
    ///
    /// No editor de família, cada linha é um tipo da família e o valor é gravado pelo FamilyManager
    /// (tipo atual = o tipo da linha), com uma transação por tipo e um único Desfazer.
    /// </summary>
    public sealed class EditarValoresJanela : JanelaHtml
    {
        private const string TextoNumerar = "Numerar em sequência";
        private static readonly int IndiceNumerar = TransformacaoTexto.Nomes.Length;

        private readonly UIDocument _uidoc;
        private readonly bool _familia;
        private IList<Element> _elementos = new List<Element>();
        private HashSet<long> _marcadas = new HashSet<long>();
        private bool _incluirTipo;
        private List<InfoParametro> _parametros = new List<InfoParametro>();
        private InfoParametro _parametro;
        private IList<LinhaValor> _todas = new List<LinhaValor>();
        private IList<LinhaValor> _linhas = new List<LinhaValor>();

        /// <summary>Total de valores alterados (para o log).</summary>
        public int Alterados { get; private set; }

        /// <summary>Elementos selecionados no Revit enquanto a janela esteve aberta (0 = não usou "Selecionar no Revit").</summary>
        public int Selecionados { get; private set; }

        /// <summary>Cria a janela.</summary>
        public EditarValoresJanela(UIDocument uidoc) : base("ferramentas/editar-valores.html")
        {
            _uidoc = uidoc;
            _familia = uidoc.Document.IsFamilyDocument;
            Title = _familia ? "Editar valores · família" : "Editar valores";
            Width = 1120;
            Height = 720;
            MinWidth = 900;
            MinHeight = 560;

            RegistrarNoRevit("iniciar", _ => Iniciar());
            RegistrarNoRevit("escopo", Escopo);
            RegistrarNoRevit("categorias", MarcarCategorias);
            RegistrarNoRevit("parametro", Parametro);
            Registrar("filtrar", d => Filtrar(d));
            Registrar("previa", d => new Dictionary<string, object> { ["novos"] = Previa(d) });
            Registrar("montar", Montar);
            RegistrarNoRevit("selecionar", _ => Selecionar());
            RegistrarNoRevit("aplicar", Aplicar);
        }

        // ------------------------------------------------------------------ elementos e parâmetro

        private object Iniciar() => new Dictionary<string, object>
        {
            ["operacoes"] = TransformacaoTexto.Nomes.Concat(new[] { TextoNumerar }).ToList(),
            ["filtros"] = FiltroValor.Nomes,
            ["escopo"] = _familia ? nameof(EscopoElementos.Projeto)
                : _uidoc.Selection.GetElementIds().Count > 0 ? nameof(EscopoElementos.Selecao) : nameof(EscopoElementos.VistaAtiva),
            ["familia"] = _familia,
        };

        private object Escopo(object dados)
        {
            if (_familia) return EscopoFamilia();
            if (!Enum.TryParse(JsonSimples.Texto(dados, "escopo"), out EscopoElementos escopo)) escopo = EscopoElementos.VistaAtiva;
            _elementos = EdicaoValores.Elementos(_uidoc, escopo);
            var marcar = escopo == EscopoElementos.Selecao;
            var categorias = _elementos.GroupBy(x => IdsRevit.Valor(x.Category.Id))
                .Select(g => new { Id = g.Key, Texto = $"{g.First().Category.Name} ({g.Count()})" })
                .OrderBy(c => c.Texto, StringComparer.CurrentCulture).ToList();
            _marcadas = marcar ? new HashSet<long>(categorias.Select(c => c.Id)) : new HashSet<long>();
            var resposta = AtualizarParametros();
            resposta["categorias"] = categorias.Select(c => new Dictionary<string, object>
            {
                ["id"] = c.Id.ToString(CultureInfo.InvariantCulture),
                ["texto"] = c.Texto,
                ["marcado"] = marcar,
            }).ToList();
            return resposta;
        }

        /// <summary>No editor de família, a lista tem um item só: os tipos da família.</summary>
        private Dictionary<string, object> EscopoFamilia()
        {
            var tipos = _uidoc.Document.FamilyManager.Types.Size;
            _elementos = new List<Element>();
            _marcadas = new HashSet<long> { 0 };
            var resposta = AtualizarParametros();
            resposta["elementos"] = tipos;
            resposta["categorias"] = new List<object>
            {
                new Dictionary<string, object> { ["id"] = "0", ["texto"] = $"Tipos da família ({tipos})", ["marcado"] = true },
            };
            return resposta;
        }

        private object MarcarCategorias(object dados)
        {
            _marcadas = new HashSet<long>(JsonSimples.Textos(dados, "marcadas")
                .Select(t => long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : (long?)null)
                .Where(id => id.HasValue).Select(id => id.Value));
            _incluirTipo = JsonSimples.Booleano(dados, "incluirTipo");
            return AtualizarParametros();
        }

        private IEnumerable<Element> ElementosMarcados() => _elementos.Where(x => _marcadas.Contains(IdsRevit.Valor(x.Category.Id)));

        /// <summary>Lista os parâmetros editáveis das categorias marcadas; mantém o escolhido se ainda existir.</summary>
        private Dictionary<string, object> AtualizarParametros()
        {
            var anterior = _parametro?.Rotulo;
            _parametros = _familia
                ? (_marcadas.Count == 0 ? new List<InfoParametro>() : EdicaoValores.ParametrosFamilia(_uidoc.Document).ToList())
                : Categorias.Parametros(_uidoc.Document, ElementosMarcados(), _incluirTipo).Where(p => !p.SomenteLeitura).ToList();
            _parametro = _parametros.FirstOrDefault(p => p.Rotulo == anterior);
            if (_parametro == null) _todas = _linhas = new List<LinhaValor>();
            return new Dictionary<string, object>
            {
                ["parametros"] = _parametros.Select(p => p.Rotulo).ToList(),
                ["parametro"] = _parametro?.Rotulo ?? "",
                ["elementos"] = _familia ? _uidoc.Document.FamilyManager.Types.Size : ElementosMarcados().Count(),
            };
        }

        private object Parametro(object dados)
        {
            var rotulo = JsonSimples.Texto(dados, "parametro") ?? "";
            _parametro = _parametros.FirstOrDefault(p => p.Rotulo == rotulo);
            if (_parametro == null)
            {
                _todas = _linhas = new List<LinhaValor>();
                return Filtrar(dados);
            }
            _todas = _familia
                ? EdicaoValores.LinhasFamilia(_uidoc.Document, _parametro)
                : EdicaoValores.Linhas(_uidoc.Document, ElementosMarcados(), _parametro);
            return Filtrar(dados);
        }

        // ------------------------------------------------------------------ filtro e prévia

        private static FiltroValor Filtro(object dados)
        {
            var f = JsonSimples.Campo(dados, "filtro");
            int.TryParse(JsonSimples.Texto(f, "modo"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var modo);
            return new FiltroValor
            {
                Modo = (ModoFiltro)Math.Max(0, Math.Min(modo, FiltroValor.Nomes.Length - 1)),
                Texto = JsonSimples.Texto(f, "texto") ?? "",
                DiferenciarMaiusculas = JsonSimples.Booleano(f, "maiusculas"),
            };
        }

        /// <summary>Mostra só as linhas cujo valor atual passa no filtro, com a prévia da operação.</summary>
        private Dictionary<string, object> Filtrar(object dados)
        {
            var f = Filtro(dados);
            _linhas = _todas.Where(l => f.Aceita(l.Atual)).ToList();
            var instancias = _familia ? _linhas.Count : _linhas.Sum(l => l.Quantidade);
            return new Dictionary<string, object>
            {
                ["parametro"] = _parametro?.Rotulo ?? "",
                ["linhas"] = _linhas.Select(l => new Dictionary<string, object>
                {
                    ["id"] = l.Id.ToString(CultureInfo.InvariantCulture),
                    ["categoria"] = l.Categoria,
                    ["familiaTipo"] = l.FamiliaTipo,
                    ["quantidade"] = _familia ? 1 : l.Quantidade,
                    ["atual"] = l.Atual ?? "",
                }).ToList(),
                ["resumoFiltro"] = _parametro == null ? "" : f.Modo == ModoFiltro.Todos
                    ? (_familia ? $"{_todas.Count} tipo(s) da família." : $"{_todas.Count} linha(s), {instancias} elemento(s).")
                    : _familia ? $"{_linhas.Count} de {_todas.Count} tipo(s) passam no filtro."
                    : $"{_linhas.Count} de {_todas.Count} linha(s) passam no filtro ({instancias} elemento(s)).",
                ["novos"] = Previa(dados),
            };
        }

        /// <summary>Calcula o novo valor de cada linha da lista (na ordem da lista) e guarda em <see cref="LinhaValor.Novo"/>.</summary>
        private List<string> Previa(object dados)
        {
            var op = JsonSimples.Campo(dados, "operacao");
            int.TryParse(JsonSimples.Texto(op, "tipo"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var tipo);
            if (tipo == IndiceNumerar)
            {
                int.TryParse(JsonSimples.Texto(op, "inicio"), out var inicio);
                if (!int.TryParse(JsonSimples.Texto(op, "passo"), out var passo) || passo == 0) passo = 1;
                int.TryParse(JsonSimples.Texto(op, "digitos"), out var digitos);
                var numeros = Numeracao.Gerar(JsonSimples.Texto(op, "prefixo"), inicio, passo, digitos, _linhas.Count);
                for (var i = 0; i < _linhas.Count; i++) _linhas[i].Novo = numeros[i];
            }
            else
            {
                var t = new TransformacaoTexto
                {
                    Tipo = (TipoTransformacao)Math.Max(0, Math.Min(tipo, IndiceNumerar - 1)),
                    Texto = JsonSimples.Texto(op, "texto") ?? "",
                    Substituto = JsonSimples.Texto(op, "substituto") ?? "",
                    DiferenciarMaiusculas = JsonSimples.Booleano(op, "maiusculas"),
                };
                foreach (var l in _linhas) l.Novo = t.Aplicar(l.Atual, l.Campos);
            }
            return _linhas.Select(l => l.Novo).ToList();
        }

        /// <summary>Abre o montador de nome com os parâmetros das linhas; devolve o padrão montado (ou null se cancelar).</summary>
        private object Montar(object dados)
        {
            if (_todas.Count == 0) throw new InvalidOperationException("Escolha o parâmetro primeiro.");
            var campos = _todas.SelectMany(l => l.Campos.Keys).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c, StringComparer.CurrentCulture).ToList();
            var exemplo = (_linhas.FirstOrDefault() ?? _todas[0]).Campos;
            var padrao = Folhas.MontadorNomeJanela.Abrir(this, JsonSimples.Texto(dados, "texto") ?? "", campos, exemplo);
            return padrao == null ? null : new Dictionary<string, object> { ["padrao"] = padrao };
        }

        // ------------------------------------------------------------------ ações no modelo

        private object Selecionar()
        {
            if (_familia) throw new InvalidOperationException("No editor de família as linhas são tipos, não elementos: não há o que selecionar.");
            var ids = _linhas.SelectMany(l => l.Instancias).Distinct().ToList();
            if (ids.Count == 0) throw new InvalidOperationException("A lista está vazia: escolha o parâmetro e ajuste o filtro.");
            _uidoc.Selection.SetElementIds(ids);
            Selecionados += ids.Count;
            return new Dictionary<string, object> { ["quantidade"] = ids.Count };
        }

        private object Aplicar(object dados)
        {
            if (_parametro == null) throw new InvalidOperationException("Escolha o parâmetro.");

            // Valores editados à mão na coluna Novo valor (id -> texto).
            if (JsonSimples.Campo(dados, "editados") is Dictionary<string, object> editados)
            {
                foreach (var l in _linhas)
                    if (editados.TryGetValue(l.Id.ToString(CultureInfo.InvariantCulture), out var v) && v is string s) l.Novo = s;
            }

            var mudam = _linhas.Count(l => l.Muda);
            if (mudam == 0) throw new InvalidOperationException("Nenhum valor vai mudar.");
            if (!Mensagem.Confirmar(this, "Aplicar no modelo", $"Alterar {mudam} valor(es) de {_parametro.Rotulo}? Dá para desfazer com Ctrl+Z no Revit.", "Aplicar"))
                return null;

            int ok;
            List<string> falhas;
            if (_familia)
            {
                (ok, falhas) = EdicaoValores.AplicarFamilia(_uidoc.Document, _linhas, _parametro.Nome, $"Syncro: Editar {_parametro.Nome}");
            }
            else
            {
                using (var t = new TransacaoSyncro(_uidoc.Document, $"Syncro: Editar {_parametro.Nome}"))
                {
                    t.Start();
                    (ok, falhas) = EdicaoValores.Aplicar(_linhas, _parametro.Nome);
                    t.Commit();
                }
            }
            Alterados += ok;

            // Relê os valores atuais e refaz o filtro e a prévia.
            var resposta = (Dictionary<string, object>)Parametro(new Dictionary<string, object>
            {
                ["parametro"] = _parametro.Rotulo,
                ["filtro"] = JsonSimples.Campo(dados, "filtro"),
                ["operacao"] = JsonSimples.Campo(dados, "operacao"),
            });
            resposta["alterados"] = ok;
            resposta["falhas"] = falhas.Take(30).ToList();
            resposta["totalFalhas"] = falhas.Count;
            return resposta;
        }
    }
}
