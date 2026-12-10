using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Syncro.Nucleo.Planilhas;

namespace Syncro.Revit
{
    /// <summary>Uma alteração encontrada na planilha importada.</summary>
    public sealed class AlteracaoPlanilha
    {
        /// <summary>Aba de origem.</summary>
        public string Aba { get; set; }

        /// <summary>Id do elemento alterado (instância ou tipo).</summary>
        public long Id { get; set; }

        /// <summary>Elemento alterado.</summary>
        public Element Alvo { get; set; }

        /// <summary>Nome do parâmetro (com o prefixo [Tipo] quando é de tipo).</summary>
        public string Parametro { get; set; }

        /// <summary>Valor atual no modelo.</summary>
        public string Atual { get; set; }

        /// <summary>Valor da planilha.</summary>
        public string Novo { get; set; }
    }

    /// <summary>
    /// Exporta elementos e parâmetros para .xlsx (uma aba por categoria) e importa as alterações de volta.
    /// A coluna ID liga cada linha ao elemento (ou ao tipo, na exportação por tipo); colunas "[Tipo] Nome" alteram o tipo.
    /// Cores: amarelo = valor de tipo, vermelho = somente leitura, cinza = parâmetro não existe no elemento.
    /// Parâmetros de nível, fase, material e subprojeto ganham lista suspensa.
    /// </summary>
    public static class PlanilhaDados
    {
        /// <summary>Colunas fixas que nunca são parâmetros.</summary>
        public static readonly string[] ColunasFixas = { "ID", "Categoria", "Família e tipo", "Qtd. elementos" };

        private const string NomeAbaListas = "Listas";

        /// <summary>Gera a planilha.</summary>
        /// <param name="doc">Documento.</param>
        /// <param name="elementos">Elementos exportados.</param>
        /// <param name="parametros">Parâmetros (colunas).</param>
        /// <param name="caminho">Arquivo .xlsx.</param>
        /// <param name="porTipo">Uma linha por tipo (só parâmetros de tipo), em vez de uma por elemento.</param>
        /// <returns>Quantidade de linhas exportadas.</returns>
        public static int Exportar(Document doc, IList<Element> elementos, IList<InfoParametro> parametros, string caminho, bool porTipo)
        {
            if (porTipo) parametros = parametros.Where(p => p.DeTipo).ToList();
            var fixas = porTipo ? ColunasFixas : ColunasFixas.Take(3).ToArray();
            var abas = new List<AbaPlanilha>();
            var listas = new AbaPlanilha { Nome = NomeAbaListas, Oculta = true };
            var origemPorParametro = new Dictionary<string, string>();
            var total = 0;

            foreach (var grupo in elementos.GroupBy(e => e.Category.Name).OrderBy(g => g.Key))
            {
                // Linhas: elementos, ou tipos (com quantos elementos usam cada um).
                var linhasModelo = porTipo
                    ? grupo.GroupBy(e => IdsRevit.Valor(e.GetTypeId()))
                        .Select(g => (alvo: doc.GetElement(g.First().GetTypeId()), ref_: g.First(), qtd: g.Count()))
                        .Where(x => x.alvo != null)
                        .ToList()
                    : grupo.Select(e => (alvo: (Element)e, ref_: e, qtd: 1)).ToList();
                linhasModelo = linhasModelo.OrderBy(x => EdicaoValores.NomeFamiliaTipo(doc, x.ref_)).ThenBy(x => IdsRevit.Valor(x.alvo.Id)).ToList();

                var aba = new AbaPlanilha { Nome = grupo.Key };
                aba.Linhas.Add(fixas.Concat(parametros.Select(p => p.Rotulo)).ToList());
                var exemplo = new Parameter[parametros.Count];

                foreach (var (alvo, ref_, qtd) in linhasModelo)
                {
                    var r = aba.Linhas.Count;
                    var tipo = porTipo ? alvo : doc.GetElement(ref_.GetTypeId());
                    var linha = new List<string>
                    {
                        IdsRevit.Valor(alvo.Id).ToString(CultureInfo.InvariantCulture),
                        grupo.Key,
                        EdicaoValores.NomeFamiliaTipo(doc, ref_),
                    };
                    if (porTipo) linha.Add(qtd.ToString(CultureInfo.InvariantCulture));
                    for (var c = 0; c < fixas.Length; c++) aba.DefinirEstilo(r, c, EstiloCelula.SomenteLeitura);

                    for (var i = 0; i < parametros.Count; i++)
                    {
                        var info = parametros[i];
                        var dono = info.DeTipo ? tipo : alvo;
                        var p = dono?.LookupParameter(info.Nome);
                        var c = fixas.Length + i;
                        if (p == null)
                        {
                            linha.Add("");
                            aba.DefinirEstilo(r, c, EstiloCelula.Inexistente);
                            continue;
                        }
                        linha.Add(LeitorParametros.Texto(p));
                        if (p.IsReadOnly) aba.DefinirEstilo(r, c, EstiloCelula.SomenteLeitura);
                        else
                        {
                            if (info.DeTipo) aba.DefinirEstilo(r, c, EstiloCelula.Tipo);
                            if (exemplo[i] == null) exemplo[i] = p;
                        }
                    }
                    aba.Linhas.Add(linha);
                }

                // Listas suspensas para referências (nível, fase, material, subprojeto).
                if (aba.Linhas.Count > 1)
                {
                    for (var i = 0; i < parametros.Count; i++)
                    {
                        if (exemplo[i] == null) continue;
                        var chave = parametros[i].Rotulo;
                        if (!origemPorParametro.TryGetValue(chave, out var origem))
                        {
                            var opcoes = LeitorParametros.OpcoesReferencia(exemplo[i]);
                            if (opcoes == null || opcoes.Count == 0) continue;
                            origem = AdicionarLista(listas, chave, opcoes);
                            origemPorParametro[chave] = origem;
                        }
                        aba.Validacoes.Add(new ValidacaoLista
                        {
                            Coluna = fixas.Length + i,
                            LinhaInicial = 2,
                            LinhaFinal = aba.Linhas.Count,
                            Origem = origem,
                        });
                    }
                }

                total += aba.Linhas.Count - 1;
                abas.Add(aba);
            }

            abas.Add(LeiaMe(parametros, porTipo));
            if (listas.Linhas.Count > 0) abas.Add(listas);
            PlanilhaXlsx.Escrever(caminho, abas);
            return total;
        }

        /// <summary>Coloca a lista numa coluna nova da aba oculta e devolve a faixa para a validação.</summary>
        private static string AdicionarLista(AbaPlanilha listas, string titulo, IList<string> opcoes)
        {
            if (listas.Linhas.Count == 0) listas.Linhas.Add(new List<string>());
            var coluna = listas.Linhas[0].Count;
            listas.Linhas[0].Add(titulo);
            for (var i = 0; i < opcoes.Count; i++)
            {
                while (listas.Linhas.Count <= i + 1) listas.Linhas.Add(new List<string>());
                var linha = listas.Linhas[i + 1];
                while (linha.Count < coluna) linha.Add("");
                linha.Add(opcoes[i]);
            }
            var letra = PlanilhaXlsx.Coluna(coluna);
            return $"'{NomeAbaListas}'!${letra}$2:${letra}${opcoes.Count + 1}";
        }

        private static AbaPlanilha LeiaMe(IList<InfoParametro> parametros, bool porTipo)
        {
            var a = new AbaPlanilha { Nome = "Leia-me" };
            void L(string texto, EstiloCelula estilo = EstiloCelula.Normal)
            {
                a.Linhas.Add(new List<string> { texto });
                a.DefinirEstilo(a.Linhas.Count - 1, 0, estilo);
            }
            L("Planilha gerada pelo Syncro (Planilha de dados)", EstiloCelula.Titulo);
            L("Edite os valores e importe de volta pela mesma ferramenta. Não altere a coluna ID nem os nomes das colunas.");
            L(porTipo
                ? "Exportação por tipo: cada linha é um tipo; a coluna Qtd. elementos mostra quantos elementos usam o tipo."
                : "Colunas que começam com [Tipo] alteram o tipo: todos os elementos daquele tipo mudam juntos. Use o mesmo valor em todas as linhas do tipo.");
            L("Números podem levar a unidade (ex.: 1200 mm). Sim/Não: Sim ou Não. Célula vazia limpa o valor.");
            L("Nível, fase, material e subprojeto têm lista suspensa com os nomes do projeto.");
            L("");
            L("Legenda das cores", EstiloCelula.Titulo);
            L("Valor de parâmetro de tipo (vale para todos os elementos do tipo)", EstiloCelula.Tipo);
            L("Somente leitura: é ignorado na importação", EstiloCelula.SomenteLeitura);
            L("O parâmetro não existe neste elemento", EstiloCelula.Inexistente);
            var leitura = parametros.Where(p => p.SomenteLeitura).Select(p => p.Rotulo).ToList();
            if (leitura.Count > 0)
            {
                L("");
                L("Somente leitura em todos os elementos: " + string.Join(", ", leitura));
            }
            a.LargurasColunas.Add(110);
            for (var r = 0; r < a.Linhas.Count; r++)
                if (a.Estilo(r, 0) == EstiloCelula.Cabecalho) a.DefinirEstilo(r, 0, EstiloCelula.Titulo);
            return a;
        }

        /// <summary>Lê a planilha e devolve só o que difere do modelo.</summary>
        /// <param name="doc">Documento ativo.</param>
        /// <param name="abas">Abas lidas da planilha.</param>
        /// <param name="avisos">Linhas ignoradas e o motivo.</param>
        public static IList<AlteracaoPlanilha> Comparar(Document doc, IList<AbaPlanilha> abas, List<string> avisos)
        {
            var porChave = new Dictionary<string, AlteracaoPlanilha>();
            foreach (var aba in abas)
            {
                if (aba.Linhas.Count < 2) continue;
                var cab = aba.Linhas[0];
                if (cab.Count == 0 || !string.Equals((cab[0] ?? "").Trim(), "ID", StringComparison.OrdinalIgnoreCase)) continue;
                var inicio = 1;
                while (inicio < cab.Count && ColunasFixas.Contains((cab[inicio] ?? "").Trim(), StringComparer.OrdinalIgnoreCase)) inicio++;

                for (var r = 1; r < aba.Linhas.Count; r++)
                {
                    var linha = aba.Linhas[r];
                    if (linha.Count == 0 || string.IsNullOrWhiteSpace(linha[0])) continue;
                    if (!long.TryParse(linha[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
                    {
                        avisos.Add($"{aba.Nome}, linha {r + 1}: ID inválido");
                        continue;
                    }
                    var e = doc.GetElement(IdsRevit.Criar(id));
                    if (e == null)
                    {
                        avisos.Add($"{aba.Nome}, linha {r + 1}: elemento {id} não existe mais");
                        continue;
                    }

                    for (var c = inicio; c < cab.Count && c < linha.Count; c++)
                    {
                        var rotulo = (cab[c] ?? "").Trim();
                        if (rotulo.Length == 0) continue;
                        var deTipo = rotulo.StartsWith(InfoParametro.PrefixoTipo, StringComparison.Ordinal);
                        var nome = deTipo ? rotulo.Substring(InfoParametro.PrefixoTipo.Length) : rotulo;
                        var alvo = deTipo && !(e is ElementType) ? doc.GetElement(e.GetTypeId()) : e;
                        var p = alvo?.LookupParameter(nome);
                        if (p == null || p.IsReadOnly) continue;

                        var atual = LeitorParametros.Texto(p);
                        var novo = linha[c] ?? "";
                        if (atual.Trim() == novo.Trim()) continue;

                        porChave[IdsRevit.Valor(alvo.Id) + "|" + nome] = new AlteracaoPlanilha
                        {
                            Aba = aba.Nome,
                            Id = IdsRevit.Valor(alvo.Id),
                            Alvo = alvo,
                            Parametro = rotulo,
                            Atual = atual,
                            Novo = novo,
                        };
                    }
                }
            }
            return porChave.Values.OrderBy(a => a.Aba).ThenBy(a => a.Id).ToList();
        }

        /// <summary>Grava as alterações. Chamar dentro de Transaction.</summary>
        public static (int, List<string>) Aplicar(IEnumerable<AlteracaoPlanilha> alteracoes)
        {
            var ok = 0;
            var falhas = new List<string>();
            foreach (var a in alteracoes)
            {
                var nome = a.Parametro.StartsWith(InfoParametro.PrefixoTipo, StringComparison.Ordinal)
                    ? a.Parametro.Substring(InfoParametro.PrefixoTipo.Length) : a.Parametro;
                try
                {
                    if (LeitorParametros.Gravar(a.Alvo.LookupParameter(nome), a.Novo)) ok++;
                    else falhas.Add($"{a.Id} · {a.Parametro}: \"{a.Novo}\" não aceito");
                }
                catch (Exception ex) { falhas.Add($"{a.Id} · {a.Parametro}: {ex.Message}"); }
            }
            return (ok, falhas);
        }
    }
}
