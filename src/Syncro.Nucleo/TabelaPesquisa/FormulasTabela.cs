using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Syncro.Nucleo.TabelaPesquisa
{
    /// <summary>Potência, tensão e fases lidas de um texto como "1500W - 220V/ 1f".</summary>
    public sealed class CaracteristicaEletrica
    {
        /// <summary>Potência em W.</summary>
        public int Potencia { get; set; }

        /// <summary>Tensão em V.</summary>
        public int Tensao { get; set; }

        /// <summary>Número de fases.</summary>
        public int Fases { get; set; }

        private static readonly Regex Padrao = new Regex(@"(\d+)\s*W\s*-\s*(\d+)\s*V\s*/\s*(\d+)\s*f", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Lê o texto; null quando não está no formato "potênciaW - tensãoV/ fasesf".</summary>
        public static CaracteristicaEletrica Ler(string texto)
        {
            var m = Padrao.Match(texto ?? "");
            if (!m.Success) return null;
            return new CaracteristicaEletrica
            {
                Potencia = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                Tensao = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                Fases = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
            };
        }
    }

    /// <summary>Resultado da regra de CA_Alimentação para uma tabela.</summary>
    public sealed class RegraAlimentacao
    {
        /// <summary>A regra vale para esta tabela e esta família.</summary>
        public bool Aplica { get; set; }

        /// <summary>Por que não vale, ou observação (ex.: tensões diferentes nas linhas).</summary>
        public string Motivo { get; set; }

        /// <summary>Fórmula para CA_Alimentação (quando aplica).</summary>
        public string Formula { get; set; }

        /// <summary>Tensão usada.</summary>
        public int Tensao { get; set; }

        /// <summary>Fases usadas.</summary>
        public int Fases { get; set; }

        /// <summary>Potências distintas, na ordem da tabela.</summary>
        public List<int> Potencias { get; set; } = new List<int>();
    }

    /// <summary>
    /// Fórmulas da antiga rotina Dynamo ADD LOOKUP TABLE: size_lookup para cada parâmetro da tabela e
    /// a fórmula de CA_Alimentação para equipamentos com CA_Características Elétricas do equipamento.
    /// </summary>
    public static class FormulasTabela
    {
        /// <summary>Coluna com potência, tensão e fases (ex.: "1500W - 220V/ 1f").</summary>
        public const string ParametroCaracteristicas = "CA_Características Elétricas do equipamento";

        /// <summary>Parâmetro que recebe a fórmula de alimentação.</summary>
        public const string ParametroAlimentacao = "CA_Alimentação";

        /// <summary>Parâmetros usados dentro da fórmula de alimentação.</summary>
        public const string ParametroPotencia = "CA_Potência";

        /// <summary>Tensão usada dentro da fórmula de alimentação (220 V).</summary>
        public const string ParametroTensao = "CA_Tensão";

        /// <summary>
        /// size_lookup do parâmetro na tabela, procurando pelo parâmetro chave.
        /// Texto devolve "NF" quando não acha; número devolve 0 e leva "*1", como na rotina original.
        /// </summary>
        public static string Busca(string tabela, string parametro, string chave, bool ehTexto) =>
            ehTexto
                ? $"size_lookup(\"{Limpar(tabela)}\", \"{Limpar(parametro)}\", \"NF\", {chave})"
                : $"size_lookup(\"{Limpar(tabela)}\", \"{Limpar(parametro)}\", 0, {chave})*1";

        /// <summary>
        /// Regra de CA_Alimentação: vale quando a tabela tem a coluna de características elétricas com valores
        /// no formato "1500W - 220V/ 1f" e a família é da ordem EQUIPAMENTOS. Usa a tensão e as fases da primeira linha.
        /// </summary>
        /// <param name="tabela">Tabela lida do CSV.</param>
        /// <param name="ordemDaFamilia">Valor de CA_Ordem na família (vazio se não tiver).</param>
        public static RegraAlimentacao Alimentacao(TabelaPesquisaCsv tabela, string ordemDaFamilia)
        {
            var regra = new RegraAlimentacao();
            var valores = tabela?.ValoresDa(ParametroCaracteristicas) ?? new List<string>();
            if (valores.Count == 0)
            {
                regra.Motivo = $"A tabela não tem a coluna {ParametroCaracteristicas}.";
                return regra;
            }
            var lidas = valores.Select(CaracteristicaEletrica.Ler).Where(c => c != null).ToList();
            if (lidas.Count == 0)
            {
                regra.Motivo = "Os valores de características elétricas não estão no formato \"1500W - 220V/ 1f\".";
                return regra;
            }
            if (!string.Equals((ordemDaFamilia ?? "").Trim(), "EQUIPAMENTOS", StringComparison.OrdinalIgnoreCase))
            {
                regra.Motivo = "Só vale para famílias com CA_Ordem = EQUIPAMENTOS (preencha a hierarquia antes).";
                return regra;
            }

            regra.Aplica = true;
            regra.Tensao = lidas[0].Tensao;
            regra.Fases = lidas[0].Fases;
            regra.Potencias = lidas.Select(c => c.Potencia).Distinct().ToList();
            var observacoes = new List<string>();
            if (lidas.Select(c => c.Tensao).Distinct().Count() > 1) observacoes.Add($"a tabela tem mais de uma tensão; vale a da primeira linha ({regra.Tensao} V)");
            if (lidas.Select(c => c.Fases).Distinct().Count() > 1) observacoes.Add($"a tabela tem mais de um número de fases; vale o da primeira linha ({regra.Fases}f)");
            if (lidas.Count < valores.Count) observacoes.Add($"{valores.Count - lidas.Count} linha(s) fora do formato foram ignoradas");
            regra.Motivo = observacoes.Count == 0 ? null : char.ToUpper(observacoes[0][0]) + string.Join("; ", observacoes).Substring(1) + ".";
            regra.Formula = FormulaAlimentacao(regra.Potencias, regra.Tensao, regra.Fases);
            return regra;
        }

        /// <summary>Fórmula de CA_Alimentação (if encadeado), igual à da rotina original.</summary>
        public static string FormulaAlimentacao(IList<int> potencias, int tensao, int fases)
        {
            var condicoes = new List<(string Condicao, string Resultado)>();
            string padrao;
            if (tensao == 127 || tensao == 380)
            {
                var f = tensao == 127 ? 1 : 3;
                foreach (var p in potencias) condicoes.Add(($"{ParametroPotencia}={p}", $"\"{p}W - {tensao}V/ {f}f\""));
                padrao = "\"N/A\"";
            }
            else if (tensao == 220 && fases == 1)
            {
                foreach (var p in potencias)
                {
                    condicoes.Add(($"and({ParametroTensao}=220, {ParametroPotencia}={p})", $"\"{p}W - 220V/ 1f\""));
                    condicoes.Add(($"and({ParametroTensao}=127, {ParametroPotencia}={p})", $"\"{p}W - 127V/ 2f\""));
                }
                padrao = "\"NF\"";
            }
            else if (tensao == 220 && fases == 3)
            {
                foreach (var p in potencias)
                {
                    condicoes.Add(($"and({ParametroTensao}=127, {ParametroPotencia}={p})", $"\"{p}W - 220V/ 1f\""));
                    condicoes.Add(($"and({ParametroTensao}=220, {ParametroPotencia}={p})", $"\"{p}W - 220V/ 3f\""));
                }
                padrao = "\"NF\"";
            }
            else
            {
                return "\"NF\"";
            }

            var expr = padrao;
            for (var i = condicoes.Count - 1; i >= 0; i--) expr = $"if({condicoes[i].Condicao}, {condicoes[i].Resultado}, {expr})";
            return expr;
        }

        // Aspas não podem aparecer dentro de texto de fórmula do Revit.
        private static string Limpar(string s) => (s ?? "").Replace("\"", "");
    }
}
