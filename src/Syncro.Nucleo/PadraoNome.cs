using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Syncro.Nucleo
{
    /// <summary>
    /// Monta nomes de arquivo a partir de um padrão com campos entre chaves,
    /// por exemplo <c>{Numero da folha} - {Nome da folha} - R{Revisao}</c>.
    /// Os campos são nomes de parâmetro (ou apelidos) fornecidos por quem chama.
    /// </summary>
    public static class PadraoNome
    {
        private static readonly Regex Campo = new Regex(@"\{([^{}]+)\}");
        private static readonly char[] Invalidos = Path.GetInvalidFileNameChars();

        /// <summary>Lista os campos usados no padrão, na ordem em que aparecem, sem repetição.</summary>
        public static IList<string> Campos(string padrao)
        {
            if (string.IsNullOrEmpty(padrao)) return new List<string>();
            return Campo.Matches(padrao).Cast<Match>()
                .Select(m => m.Groups[1].Value.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>
        /// Substitui cada campo pelo valor correspondente (sem diferenciar maiúsculas).
        /// Campo sem valor vira vazio. O resultado já sai limpo para nome de arquivo.
        /// </summary>
        /// <param name="padrao">Padrão com campos entre chaves.</param>
        /// <param name="valores">Valor de cada campo.</param>
        public static string Aplicar(string padrao, IDictionary<string, string> valores)
        {
            if (string.IsNullOrWhiteSpace(padrao)) padrao = "{Numero da folha} - {Nome da folha}";
            var dic = new Dictionary<string, string>(valores ?? new Dictionary<string, string>(),
                StringComparer.OrdinalIgnoreCase);

            var texto = Campo.Replace(padrao, m =>
                dic.TryGetValue(m.Groups[1].Value.Trim(), out var v) ? v ?? "" : "");
            return LimparNomeArquivo(texto);
        }

        /// <summary>
        /// Troca caracteres proibidos no Windows por "_", junta espaços repetidos
        /// e remove espaços, hífens e pontos soltos nas pontas.
        /// </summary>
        public static string LimparNomeArquivo(string nome)
        {
            if (string.IsNullOrEmpty(nome)) return "sem_nome";
            var sb = new StringBuilder(nome.Length);
            foreach (var c in nome) sb.Append(Array.IndexOf(Invalidos, c) >= 0 ? '_' : c);

            var limpo = Regex.Replace(sb.ToString(), @"\s+", " ").Trim(' ', '.', '-', '_');
            limpo = Regex.Replace(limpo, @"(\s-\s)+$", "").Trim();
            return limpo.Length == 0 ? "sem_nome" : limpo;
        }

        /// <summary>
        /// Garante nomes únicos dentro de um lote: o segundo "A" vira "A (2)", e assim por diante.
        /// </summary>
        public static IList<string> TornarUnicos(IEnumerable<string> nomes)
        {
            var vistos = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var saida = new List<string>();
            foreach (var n in nomes)
            {
                if (!vistos.TryGetValue(n, out var qtd))
                {
                    vistos[n] = 1;
                    saida.Add(n);
                    continue;
                }
                string candidato;
                do { qtd++; candidato = $"{n} ({qtd})"; } while (vistos.ContainsKey(candidato));
                vistos[n] = qtd;
                vistos[candidato] = 1;
                saida.Add(candidato);
            }
            return saida;
        }
    }
}
