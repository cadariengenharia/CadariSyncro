using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Syncro.Nucleo.Json
{
    /// <summary>
    /// Leitura e escrita de JSON sem biblioteca externa, para a troca de mensagens entre as janelas HTML e o C#.
    /// Leitura: objeto vira <see cref="Dictionary{TKey,TValue}"/> (string, object), lista vira <see cref="List{T}"/> de object,
    /// número vira double, e o resto string, bool ou null.
    /// Escrita: aceita dicionários, listas, textos, números, bool, null e objetos (propriedades públicas).
    /// </summary>
    public static class JsonSimples
    {
        // ------------------------------------------------------------------ escrita

        /// <summary>Converte um valor em texto JSON.</summary>
        public static string Escrever(object valor)
        {
            var sb = new StringBuilder();
            EscreverValor(sb, valor, 0);
            return sb.ToString();
        }

        private static void EscreverValor(StringBuilder sb, object v, int profundidade)
        {
            if (profundidade > 64) throw new InvalidOperationException("JSON muito profundo (referência circular?).");
            switch (v)
            {
                case null: sb.Append("null"); return;
                case string s: EscreverTexto(sb, s); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case char c: EscreverTexto(sb, c.ToString()); return;
                case double d: EscreverNumero(sb, d); return;
                case float f: EscreverNumero(sb, f); return;
                case decimal m: sb.Append(m.ToString(CultureInfo.InvariantCulture)); return;
                case int _:
                case long _:
                case short _:
                case byte _:
                case uint _:
                case ulong _:
                case ushort _:
                case sbyte _:
                    sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture)); return;
                case Enum e: EscreverTexto(sb, e.ToString()); return;
                case DateTime dt: EscreverTexto(sb, dt.ToString("o", CultureInfo.InvariantCulture)); return;
                case IDictionary dic:
                    sb.Append('{');
                    var primeiro = true;
                    foreach (DictionaryEntry par in dic)
                    {
                        if (!primeiro) sb.Append(',');
                        primeiro = false;
                        EscreverTexto(sb, Convert.ToString(par.Key, CultureInfo.InvariantCulture));
                        sb.Append(':');
                        EscreverValor(sb, par.Value, profundidade + 1);
                    }
                    sb.Append('}');
                    return;
                case IEnumerable lista:
                    sb.Append('[');
                    var p = true;
                    foreach (var item in lista)
                    {
                        if (!p) sb.Append(',');
                        p = false;
                        EscreverValor(sb, item, profundidade + 1);
                    }
                    sb.Append(']');
                    return;
                default:
                    sb.Append('{');
                    var prim = true;
                    foreach (var prop in v.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    {
                        if (!prop.CanRead || prop.GetIndexParameters().Length > 0) continue;
                        if (!prim) sb.Append(',');
                        prim = false;
                        EscreverTexto(sb, prop.Name);
                        sb.Append(':');
                        EscreverValor(sb, prop.GetValue(v, null), profundidade + 1);
                    }
                    sb.Append('}');
                    return;
            }
        }

        private static void EscreverNumero(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) sb.Append("null");
            else sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void EscreverTexto(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        // < e > escapados para o texto poder ir dentro de <script> sem fechar a tag.
                        if (c < 0x20 || c == '<' || c == '>' || c == (char)0x2028 || c == (char)0x2029)
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ------------------------------------------------------------------ leitura

        /// <summary>Lê um texto JSON. Lança <see cref="FormatException"/> se o texto for inválido.</summary>
        public static object Ler(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var leitor = new Leitor(json);
            leitor.Espacos();
            var valor = leitor.Valor(0);
            leitor.Espacos();
            if (!leitor.Fim) throw leitor.Erro("conteúdo depois do fim");
            return valor;
        }

        private sealed class Leitor
        {
            private readonly string _s;
            private int _i;

            public Leitor(string s) { _s = s; }

            public bool Fim => _i >= _s.Length;

            public FormatException Erro(string motivo) => new FormatException($"JSON inválido na posição {_i}: {motivo}.");

            public void Espacos()
            {
                while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++;
            }

            public object Valor(int profundidade)
            {
                if (profundidade > 64) throw Erro("muito profundo");
                if (Fim) throw Erro("fim inesperado");
                var c = _s[_i];
                switch (c)
                {
                    case '{': return Objeto(profundidade);
                    case '[': return Lista(profundidade);
                    case '"': return Texto();
                    case 't': Palavra("true"); return true;
                    case 'f': Palavra("false"); return false;
                    case 'n': Palavra("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return Numero();
                        throw Erro($"caractere '{c}'");
                }
            }

            private void Palavra(string p)
            {
                if (string.CompareOrdinal(_s, _i, p, 0, p.Length) != 0) throw Erro("palavra desconhecida");
                _i += p.Length;
            }

            private Dictionary<string, object> Objeto(int profundidade)
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                _i++;
                Espacos();
                if (!Fim && _s[_i] == '}') { _i++; return d; }
                while (true)
                {
                    Espacos();
                    if (Fim || _s[_i] != '"') throw Erro("esperava nome entre aspas");
                    var chave = Texto();
                    Espacos();
                    if (Fim || _s[_i] != ':') throw Erro("esperava ':'");
                    _i++;
                    Espacos();
                    d[chave] = Valor(profundidade + 1);
                    Espacos();
                    if (Fim) throw Erro("objeto sem fim");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == '}') { _i++; return d; }
                    throw Erro("esperava ',' ou '}'");
                }
            }

            private List<object> Lista(int profundidade)
            {
                var l = new List<object>();
                _i++;
                Espacos();
                if (!Fim && _s[_i] == ']') { _i++; return l; }
                while (true)
                {
                    Espacos();
                    l.Add(Valor(profundidade + 1));
                    Espacos();
                    if (Fim) throw Erro("lista sem fim");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == ']') { _i++; return l; }
                    throw Erro("esperava ',' ou ']'");
                }
            }

            private string Texto()
            {
                _i++; // aspas de abertura
                var sb = new StringBuilder();
                while (true)
                {
                    if (Fim) throw Erro("texto sem fim");
                    var c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (Fim) throw Erro("escape incompleto");
                    var e = _s[_i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw Erro("\\u incompleto");
                            sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _i += 4;
                            break;
                        default: throw Erro($"escape \\{e}");
                    }
                }
            }

            private double Numero()
            {
                var inicio = _i;
                if (_s[_i] == '-') _i++;
                while (_i < _s.Length && "0123456789.eE+-".IndexOf(_s[_i]) >= 0) _i++;
                var trecho = _s.Substring(inicio, _i - inicio);
                if (!double.TryParse(trecho, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) throw Erro($"número '{trecho}'");
                return d;
            }
        }

        // ------------------------------------------------------------------ ajuda para ler o resultado

        /// <summary>Texto de um campo do objeto (null se não existir ou não for texto/número/bool).</summary>
        public static string Texto(object objeto, string campo)
        {
            var v = Campo(objeto, campo);
            switch (v)
            {
                case null: return null;
                case string s: return s;
                case double d: return d.ToString(CultureInfo.InvariantCulture);
                case bool b: return b ? "true" : "false";
                default: return null;
            }
        }

        /// <summary>Lista de textos de um campo do objeto (vazia se não existir).</summary>
        public static List<string> Textos(object objeto, string campo) =>
            Campo(objeto, campo) is List<object> l ? l.Select(x => x as string ?? Convert.ToString(x, CultureInfo.InvariantCulture)).ToList() : new List<string>();

        /// <summary>Booleano de um campo do objeto.</summary>
        public static bool Booleano(object objeto, string campo, bool padrao = false) =>
            Campo(objeto, campo) is bool b ? b : padrao;

        /// <summary>Valor bruto de um campo (null se o objeto não for objeto JSON ou o campo não existir).</summary>
        public static object Campo(object objeto, string campo) =>
            objeto is Dictionary<string, object> d && d.TryGetValue(campo, out var v) ? v : null;
    }
}
