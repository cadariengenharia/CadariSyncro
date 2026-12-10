using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Syncro.Nucleo
{
    /// <summary>Operações de texto usadas em renomear vistas, folhas e valores de parâmetro.</summary>
    public enum TipoTransformacao
    {
        /// <summary>Troca o valor inteiro pelo texto informado (aceita campos {Parametro}).</summary>
        Definir,
        /// <summary>Localiza e substitui.</summary>
        Substituir,
        /// <summary>Acrescenta no começo.</summary>
        Prefixo,
        /// <summary>Acrescenta no fim.</summary>
        Sufixo,
        /// <summary>MAIÚSCULAS.</summary>
        Maiusculas,
        /// <summary>minúsculas.</summary>
        Minusculas,
        /// <summary>Primeira Letra De Cada Palavra.</summary>
        Titulo,
        /// <summary>Remove espaços nas pontas e repetidos.</summary>
        LimparEspacos,
        /// <summary>Deixa o parâmetro sem valor.</summary>
        Limpar,
    }

    /// <summary>Uma transformação configurada.</summary>
    public sealed class TransformacaoTexto
    {
        /// <summary>Tipo da operação.</summary>
        public TipoTransformacao Tipo { get; set; }

        /// <summary>Texto principal (valor, prefixo, sufixo ou o que localizar).</summary>
        public string Texto { get; set; } = "";

        /// <summary>Texto de substituição (só em Substituir).</summary>
        public string Substituto { get; set; } = "";

        /// <summary>Diferenciar maiúsculas em Substituir.</summary>
        public bool DiferenciarMaiusculas { get; set; }

        /// <summary>Nomes amigáveis para a tela, na ordem do enum.</summary>
        public static readonly string[] Nomes =
        {
            "Definir valor", "Localizar e substituir", "Prefixo", "Sufixo",
            "MAIÚSCULAS", "minúsculas", "Primeira Letra Maiúscula", "Limpar espaços", "Limpar valor",
        };

        /// <summary>
        /// Aplica a transformação. Em Definir, Prefixo e Sufixo, campos {Nome} são trocados pelos
        /// valores informados (outros parâmetros do mesmo elemento).
        /// </summary>
        public string Aplicar(string valor, IDictionary<string, string> campos = null)
        {
            valor = valor ?? "";
            string Campos(string t) => campos == null || t.IndexOf('{') < 0 ? t : SubstituirCampos(t, campos);

            switch (Tipo)
            {
                case TipoTransformacao.Definir: return Campos(Texto);
                case TipoTransformacao.Prefixo: return Campos(Texto) + valor;
                case TipoTransformacao.Sufixo: return valor + Campos(Texto);
                case TipoTransformacao.Maiusculas: return valor.ToUpper(CultureInfo.CurrentCulture);
                case TipoTransformacao.Minusculas: return valor.ToLower(CultureInfo.CurrentCulture);
                case TipoTransformacao.Titulo:
                    return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(valor.ToLower(CultureInfo.CurrentCulture));
                case TipoTransformacao.LimparEspacos: return Regex.Replace(valor, @"\s+", " ").Trim();
                case TipoTransformacao.Limpar: return "";
                case TipoTransformacao.Substituir:
                    if (string.IsNullOrEmpty(Texto)) return valor;
                    return Regex.Replace(valor, Regex.Escape(Texto), (Substituto ?? "").Replace("$", "$$"),
                        DiferenciarMaiusculas ? RegexOptions.None : RegexOptions.IgnoreCase);
                default: return valor;
            }
        }

        private static string SubstituirCampos(string texto, IDictionary<string, string> campos)
        {
            var dic = new Dictionary<string, string>(campos, StringComparer.OrdinalIgnoreCase);
            return Regex.Replace(texto, @"\{([^{}]+)\}", m =>
                dic.TryGetValue(m.Groups[1].Value.Trim(), out var v) ? v ?? "" : m.Value);
        }
    }

    /// <summary>Numeração sequencial com prefixo, início, passo e zeros à esquerda (ex.: A-101, A-102...).</summary>
    public static class Numeracao
    {
        /// <summary>Gera <paramref name="quantidade"/> números.</summary>
        public static IList<string> Gerar(string prefixo, int inicio, int passo, int digitos, int quantidade, string sufixo = "")
        {
            var lista = new List<string>();
            for (var i = 0; i < quantidade; i++)
                lista.Add((prefixo ?? "") + (inicio + i * passo).ToString(new string('0', Math.Max(1, digitos))) + (sufixo ?? ""));
            return lista;
        }
    }
}
