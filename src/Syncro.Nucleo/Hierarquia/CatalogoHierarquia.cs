using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Syncro.Nucleo.Planilhas;

namespace Syncro.Nucleo.Hierarquia
{
    /// <summary>Uma linha da hierarquia BIM (aba CA_Ordem-Hieraquica-BIM da planilha).</summary>
    public sealed class ItemHierarquia
    {
        /// <summary>Posição na lista do catálogo (identifica a linha na troca com a janela).</summary>
        public int Id { get; set; }

        /// <summary>CA_Código, ex.: EQ-AR-CA-TOR.</summary>
        public string Codigo { get; set; }

        /// <summary>CA_Ordem, ex.: EQUIPAMENTOS.</summary>
        public string Ordem { get; set; }

        /// <summary>CA_Classificação, ex.: AR-CONDICIONADO.</summary>
        public string Classificacao { get; set; }

        /// <summary>CA_Especificação, ex.: CENTRAIS DE ÁGUA GELADA.</summary>
        public string Especificacao { get; set; }

        /// <summary>CA_Detalhe, ex.: TORRE DE RESFRIAMENTO.</summary>
        public string Detalhe { get; set; }

        /// <summary>CA_Tag, ex.: CAC.</summary>
        public string Tag { get; set; }

        /// <summary>CA_Unid., ex.: unid.</summary>
        public string Unidade { get; set; }

        /// <summary>CA_Dígito, ex.: 1101.</summary>
        public string Digito { get; set; }

        /// <summary>Número OmniClass da coluna "OmniClass" da planilha (opcional; vazio = tabela <see cref="OmniClassDeco"/>).</summary>
        public string OmniClass { get; set; }

        /// <summary>Título OmniClass da planilha (opcional).</summary>
        public string OmniClassTitulo { get; set; }
    }

    /// <summary>Parâmetro da aba CA_Padronização de parametros e as especificações em que é usado.</summary>
    public sealed class ParametroPlanilha
    {
        /// <summary>Nome exato do parâmetro (coluna NAME).</summary>
        public string Nome { get; set; }

        /// <summary>Tipo de dado informado na planilha (coluna DATA), só para mostrar.</summary>
        public string TipoDado { get; set; }

        /// <summary>Especificações marcadas com X para este parâmetro.</summary>
        public List<string> Especificacoes { get; set; } = new List<string>();
    }

    /// <summary>Par de detalhes que vira um só, alternado por um parâmetro Sim/Não (ex.: ventilador axial).</summary>
    public sealed class ParAlternado
    {
        /// <summary>Detalhe usado quando o controle está desmarcado.</summary>
        public string DetalheSeFalso { get; set; }

        /// <summary>Detalhe usado quando o controle está marcado.</summary>
        public string DetalheSeVerdadeiro { get; set; }

        /// <summary>Parâmetro Sim/Não que escolhe entre os dois.</summary>
        public string Controle { get; set; }
    }

    /// <summary>
    /// Hierarquia BIM lida da planilha CA_Ordem-Hieraquica-BIM.xlsx: a lista Ordem → Classificação → Especificação → Detalhe
    /// e os parâmetros de cada especificação. As abas são encontradas pelo cabeçalho, não pelo nome nem pela posição,
    /// então a planilha pode ganhar colunas ou mudar a ordem delas.
    /// </summary>
    public sealed class CatalogoHierarquia
    {
        /// <summary>Pares que a rotina Dynamo original tratava juntos.</summary>
        public static readonly IReadOnlyList<ParAlternado> Pares = new[]
        {
            new ParAlternado
            {
                DetalheSeFalso = "VENTILADOR DE INSUFLAMENTO AXIAL",
                DetalheSeVerdadeiro = "VENTILADOR DE EXAUSTÃO AXIAL",
                Controle = "CA_Exaustor",
            },
            // Manual de revisão MEC R01, seção 6.4: gabinete também é condicional por CA_Exaustor.
            new ParAlternado
            {
                DetalheSeFalso = "GABINETE DE INSUFLAMENTO",
                DetalheSeVerdadeiro = "GABINETE DE EXAUSTÃO",
                Controle = "CA_Exaustor",
            },
        };

        /// <summary>Linhas da hierarquia, na ordem da planilha.</summary>
        public List<ItemHierarquia> Itens { get; } = new List<ItemHierarquia>();

        /// <summary>Parâmetros da aba de padronização, na ordem da planilha.</summary>
        public List<ParametroPlanilha> Parametros { get; } = new List<ParametroPlanilha>();

        /// <summary>Especificações que têm coluna na aba de padronização.</summary>
        public List<string> EspecificacoesComParametros { get; } = new List<string>();

        /// <summary>Problemas encontrados na leitura que não impedem o uso (aba ausente, linhas incompletas).</summary>
        public List<string> Avisos { get; } = new List<string>();

        /// <summary>Monta o catálogo a partir das abas lidas com <see cref="PlanilhaXlsx.Ler"/>.</summary>
        /// <exception cref="InvalidOperationException">A planilha não tem a aba da hierarquia.</exception>
        public static CatalogoHierarquia Carregar(IList<AbaPlanilha> abas)
        {
            var cat = new CatalogoHierarquia();
            if (!cat.LerHierarquia(abas))
                throw new InvalidOperationException(
                    "A planilha não tem a aba da hierarquia: nenhuma aba com as colunas CA_Ordem, CA_Classificação, CA_Especificação e CA_Detalhe.");
            if (!cat.LerParametros(abas))
                cat.Avisos.Add("A planilha não tem a aba de padronização de parâmetros (coluna NAME e colunas das especificações). Só os parâmetros da hierarquia serão criados.");
            return cat;
        }

        private bool LerHierarquia(IList<AbaPlanilha> abas)
        {
            foreach (var aba in abas)
            {
                for (var l = 0; l < Math.Min(aba.Linhas.Count, 20); l++)
                {
                    var cab = aba.Linhas[l];
                    int Col(string nome) => cab.FindIndex(c => Normalizar(c) == Normalizar(nome));
                    int ordem = Col("CA_Ordem"), classif = Col("CA_Classificação"), espec = Col("CA_Especificação"), detalhe = Col("CA_Detalhe");
                    if (ordem < 0 || classif < 0 || espec < 0 || detalhe < 0) continue;
                    int codigo = Col("CA_Código"), tag = Col("CA_Tag"), unid = Col("CA_Unid."), digito = Col("CA_Dígito");
                    var omni = Col("OmniClass");
                    if (omni < 0) omni = Col("OmniClass Número");
                    if (omni < 0) omni = Col("Número OmniClass");
                    var omniTitulo = Col("OmniClass Título");
                    if (omniTitulo < 0) omniTitulo = Col("Título OmniClass");

                    var incompletas = 0;
                    for (var i = l + 1; i < aba.Linhas.Count; i++)
                    {
                        var linha = aba.Linhas[i];
                        string V(int c) => c >= 0 && c < linha.Count ? (linha[c] ?? "").Trim() : "";
                        var item = new ItemHierarquia
                        {
                            Codigo = V(codigo), Ordem = V(ordem), Classificacao = V(classif), Especificacao = V(espec),
                            Detalhe = V(detalhe), Tag = V(tag), Unidade = V(unid), Digito = V(digito),
                            OmniClass = V(omni), OmniClassTitulo = V(omniTitulo),
                        };
                        if (item.Ordem == "" && item.Detalhe == "") continue; // linha vazia
                        if (item.Ordem == "" || item.Classificacao == "" || item.Especificacao == "" || item.Detalhe == "")
                        {
                            incompletas++;
                            continue;
                        }
                        item.Id = Itens.Count;
                        Itens.Add(item);
                    }
                    if (incompletas > 0)
                        Avisos.Add($"{incompletas} linha(s) da aba {aba.Nome} sem Ordem, Classificação, Especificação ou Detalhe foram ignoradas.");
                    return true;
                }
            }
            return false;
        }

        private bool LerParametros(IList<AbaPlanilha> abas)
        {
            foreach (var aba in abas)
            {
                for (var l = 0; l < Math.Min(aba.Linhas.Count, 20); l++)
                {
                    var cab = aba.Linhas[l];
                    if (cab.Count < 2 || Normalizar(cab[0]) != "NAME") continue;

                    var colTipo = cab.FindIndex(c => Normalizar(c) == "DATA");
                    var colunas = new List<(int Indice, string Especificacao)>();
                    for (var c = 1; c < cab.Count; c++)
                    {
                        var nome = (cab[c] ?? "").Trim();
                        var n = Normalizar(nome);
                        if (n == "" || n == "TIPOS" || n == "DATA" || n.StartsWith("NAME,", StringComparison.Ordinal)) continue;
                        colunas.Add((c, nome));
                    }
                    if (colunas.Count == 0) continue;
                    EspecificacoesComParametros.AddRange(colunas.Select(c => c.Especificacao));

                    for (var i = l + 1; i < aba.Linhas.Count; i++)
                    {
                        var linha = aba.Linhas[i];
                        var nome = linha.Count > 0 ? (linha[0] ?? "").Trim() : "";
                        if (nome == "") continue;
                        var p = new ParametroPlanilha
                        {
                            Nome = nome,
                            TipoDado = colTipo >= 0 && colTipo < linha.Count ? (linha[colTipo] ?? "").Trim() : "",
                        };
                        foreach (var (indice, especificacao) in colunas)
                            if (indice < linha.Count && !string.IsNullOrWhiteSpace(linha[indice])) p.Especificacoes.Add(especificacao);
                        Parametros.Add(p);
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>Parâmetros marcados para a especificação, na ordem da planilha.</summary>
        public List<ParametroPlanilha> ParametrosDe(string especificacao)
        {
            var n = Normalizar(especificacao);
            return Parametros.Where(p => p.Especificacoes.Any(e => Normalizar(e) == n)).ToList();
        }

        /// <summary>
        /// Se o item faz parte de um <see cref="ParAlternado"/>, devolve o par e os dois itens (falso, verdadeiro).
        /// O outro item é procurado com a mesma Ordem, Classificação e Especificação.
        /// </summary>
        public bool TentarPar(ItemHierarquia item, out ParAlternado par, out ItemHierarquia seFalso, out ItemHierarquia seVerdadeiro)
        {
            par = null;
            seFalso = seVerdadeiro = null;
            if (item == null) return false;
            var detalhe = Normalizar(item.Detalhe);
            foreach (var p in Pares)
            {
                var ehFalso = detalhe == Normalizar(p.DetalheSeFalso);
                var ehVerdadeiro = detalhe == Normalizar(p.DetalheSeVerdadeiro);
                if (!ehFalso && !ehVerdadeiro) continue;
                var outroDetalhe = Normalizar(ehFalso ? p.DetalheSeVerdadeiro : p.DetalheSeFalso);
                var outro = Itens.FirstOrDefault(i => Normalizar(i.Detalhe) == outroDetalhe
                                                      && Normalizar(i.Ordem) == Normalizar(item.Ordem)
                                                      && Normalizar(i.Classificacao) == Normalizar(item.Classificacao)
                                                      && Normalizar(i.Especificacao) == Normalizar(item.Especificacao));
                if (outro == null) return false;
                par = p;
                seFalso = ehFalso ? item : outro;
                seVerdadeiro = ehFalso ? outro : item;
                return true;
            }
            return false;
        }

        /// <summary>Texto em maiúsculas, sem acento e sem espaços nas pontas, para comparar nomes da planilha.</summary>
        public static string Normalizar(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return "";
            var decomposto = texto.Trim().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposto.Length);
            foreach (var c in decomposto)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString().Normalize(NormalizationForm.FormC).ToUpperInvariant();
        }
    }
}
