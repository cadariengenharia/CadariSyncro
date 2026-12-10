using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Syncro.Nucleo.Planilhas;

namespace Syncro.Nucleo.Exportacao
{
    /// <summary>
    /// Variáveis que valem fora do Revit: data, hora e usuário. Entram no nome do arquivo
    /// (como campos) e no caminho da pasta de destino.
    /// </summary>
    public static class VariaveisExportacao
    {
        /// <summary>Nomes das variáveis, na ordem em que aparecem nas listas de campos.</summary>
        public static readonly string[] Nomes = { "Data", "Hora", "Usuario" };

        /// <summary>Valores das variáveis no instante informado. Data em aaaa-mm-dd (ordena certo no Explorer).</summary>
        public static Dictionary<string, string> Valores(DateTime agora, string usuario) => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Data"] = agora.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["Hora"] = agora.ToString("HHmm", CultureInfo.InvariantCulture),
            ["Usuario"] = usuario ?? "",
        };

        /// <summary>
        /// Troca {Data}, {Hora} e {Usuario} no caminho da pasta. Outras chaves ficam como estão.
        /// Os valores são limpos para nome de pasta; as barras do caminho são mantidas.
        /// </summary>
        public static string ResolverPasta(string pasta, DateTime agora, string usuario)
        {
            if (string.IsNullOrEmpty(pasta)) return pasta;
            var valores = Valores(agora, usuario);
            return Regex.Replace(pasta, @"\{([^{}\\/]+)\}", m =>
                valores.TryGetValue(m.Groups[1].Value.Trim(), out var v) ? PadraoNome.LimparNomeArquivo(v) : m.Value);
        }

        /// <summary>Monta a planilha do relatório da exportação (uma linha por arquivo).</summary>
        public static AbaPlanilha Relatorio(ResultadoExportacao resultado)
        {
            var aba = new AbaPlanilha { Nome = "Exportação" };
            aba.Linhas.Add(new List<string> { "Projeto", "Folha", "Formato", "Situação", "Arquivo" });
            foreach (var i in resultado.Itens)
            {
                aba.Linhas.Add(new List<string> { i.Projeto, i.Folha, i.Formato, i.Situacao, i.Arquivo });
                if (!i.Ok) aba.DefinirEstilo(aba.Linhas.Count - 1, 3, EstiloCelula.SomenteLeitura);
            }
            return aba;
        }

        /// <summary>Ordena folhas pelo valor de um campo (ordem natural: A-2 antes de A-10).</summary>
        public static IList<T> Ordenar<T>(IEnumerable<T> itens, Func<T, string> valor) =>
            itens.OrderBy(valor, Comparer<string>.Create(OrdemNatural.Comparar)).ToList();
    }
}
