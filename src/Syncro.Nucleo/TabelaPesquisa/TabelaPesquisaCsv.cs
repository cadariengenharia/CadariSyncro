using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Syncro.Nucleo.TabelaPesquisa
{
    /// <summary>Coluna de parâmetro de uma tabela de pesquisa (cabeçalho "Nome##tipo##unidade").</summary>
    public sealed class ColunaTabela
    {
        /// <summary>Posição no CSV (a coluna 0 é o nome da linha e não vira coluna).</summary>
        public int Indice { get; set; }

        /// <summary>Nome do parâmetro, como no cabeçalho.</summary>
        public string Nome { get; set; }

        /// <summary>Tipo do cabeçalho: other, length, angle, number...</summary>
        public string Tipo { get; set; }

        /// <summary>Unidade do cabeçalho: millimeters, degrees, general... (vazio para other).</summary>
        public string Unidade { get; set; }

        /// <summary>A coluna guarda texto (tipo other).</summary>
        public bool EhTexto => string.IsNullOrEmpty(Tipo) || string.Equals(Tipo, "other", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Tipo da família que sai da tabela: o nome (coluna 0) e o valor da chave na primeira linha dele.</summary>
    public sealed class TipoTabela
    {
        /// <summary>Nome do tipo (coluna 0).</summary>
        public string Nome { get; set; }

        /// <summary>Valor da coluna chave (coluna 1) na primeira linha do tipo.</summary>
        public string ValorChave { get; set; }

        /// <summary>Quantas linhas da tabela têm este nome.</summary>
        public int Linhas { get; set; }
    }

    /// <summary>
    /// Tabela de pesquisa (lookup table) do Revit lida do CSV, como a rotina Dynamo ADD LOOKUP TABLE fazia:
    /// a coluna 0 é o nome do tipo; as outras são parâmetros no formato <c>Nome##tipo##unidade</c>;
    /// a primeira delas (coluna 1) é a chave usada no <c>size_lookup</c>.
    /// </summary>
    public sealed class TabelaPesquisaCsv
    {
        /// <summary>Nome da tabela no Revit: o nome do arquivo, sem a extensão.</summary>
        public string Nome { get; private set; }

        /// <summary>Separador detectado (vírgula, ponto e vírgula, tab ou barra vertical).</summary>
        public char Separador { get; private set; }

        /// <summary>Colunas de parâmetro, na ordem do arquivo.</summary>
        public List<ColunaTabela> Colunas { get; } = new List<ColunaTabela>();

        /// <summary>Linhas de dados (sem o cabeçalho e sem linhas vazias).</summary>
        public List<List<string>> Linhas { get; } = new List<List<string>>();

        /// <summary>Coluna chave do size_lookup (a primeira coluna de parâmetro), ou null se não houver colunas.</summary>
        public ColunaTabela Chave => Colunas.FirstOrDefault();

        /// <summary>Lê o texto do CSV.</summary>
        /// <param name="texto">Conteúdo do arquivo, já decodificado (<see cref="Decodificar"/>).</param>
        /// <param name="caminhoOuNome">Caminho ou nome do arquivo (dá o nome da tabela).</param>
        /// <exception cref="InvalidDataException">Arquivo sem cabeçalho ou sem colunas de parâmetro.</exception>
        public static TabelaPesquisaCsv Ler(string texto, string caminhoOuNome)
        {
            var t = new TabelaPesquisaCsv { Nome = Path.GetFileNameWithoutExtension(caminhoOuNome ?? "") };
            var linhas = (texto ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var cabecalho = linhas.FirstOrDefault(l => l.Trim().Length > 0);
            if (cabecalho == null) throw new InvalidDataException("O CSV está vazio.");
            t.Separador = DetectarSeparador(cabecalho);

            var primeira = true;
            foreach (var linha in linhas)
            {
                if (linha.Trim().Length == 0) continue;
                var campos = Dividir(linha, t.Separador);
                if (!campos.Any(c => c.Trim().Length > 0)) continue;
                if (primeira)
                {
                    primeira = false;
                    for (var i = 1; i < campos.Count; i++)
                    {
                        var partes = campos[i].Split(new[] { "##" }, StringSplitOptions.None);
                        var nome = partes[0].Trim();
                        if (nome.Length == 0) continue;
                        t.Colunas.Add(new ColunaTabela
                        {
                            Indice = i,
                            Nome = nome,
                            Tipo = partes.Length > 1 ? partes[1].Trim() : "",
                            Unidade = partes.Length > 2 ? LimparFim(partes[2]) : "",
                        });
                    }
                    continue;
                }
                t.Linhas.Add(campos);
            }
            if (t.Colunas.Count == 0)
                throw new InvalidDataException("O CSV não tem colunas de parâmetro no cabeçalho (formato Nome##tipo##unidade a partir da segunda coluna).");
            return t;
        }

        /// <summary>Valor de uma célula (vazio se a linha for curta).</summary>
        public static string Valor(List<string> linha, int indice) => indice < linha.Count ? linha[indice].Trim() : "";

        /// <summary>Tipos da família: nomes distintos da coluna 0, na ordem em que aparecem.</summary>
        public List<TipoTabela> Tipos()
        {
            var lista = new List<TipoTabela>();
            var porNome = new Dictionary<string, TipoTabela>(StringComparer.Ordinal);
            foreach (var linha in Linhas)
            {
                var nome = Valor(linha, 0);
                if (nome.Length == 0) continue;
                if (porNome.TryGetValue(nome, out var existente))
                {
                    existente.Linhas++;
                    continue;
                }
                var tipo = new TipoTabela { Nome = nome, ValorChave = Chave == null ? "" : Valor(linha, Chave.Indice), Linhas = 1 };
                porNome[nome] = tipo;
                lista.Add(tipo);
            }
            return lista;
        }

        /// <summary>Valores de uma coluna (pelo nome do parâmetro), linha a linha.</summary>
        public List<string> ValoresDa(string parametro)
        {
            var col = Colunas.FirstOrDefault(c => string.Equals(c.Nome, parametro, StringComparison.OrdinalIgnoreCase));
            return col == null ? new List<string>() : Linhas.Select(l => Valor(l, col.Indice)).ToList();
        }

        /// <summary>
        /// Separador mais frequente no cabeçalho, fora de aspas (vírgula em caso de empate),
        /// como o detector da rotina original.
        /// </summary>
        public static char DetectarSeparador(string cabecalho)
        {
            var candidatos = new[] { ',', ';', '\t', '|' };
            var contagem = candidatos.ToDictionary(c => c, c => 0);
            var aspas = false;
            foreach (var c in cabecalho ?? "")
            {
                if (c == '"') aspas = !aspas;
                else if (!aspas && contagem.ContainsKey(c)) contagem[c]++;
            }
            var melhor = ',';
            foreach (var c in candidatos)
                if (contagem[c] > contagem[melhor]) melhor = c;
            return melhor;
        }

        /// <summary>Divide uma linha do CSV respeitando campos entre aspas ("a, b" e aspas dobradas).</summary>
        public static List<string> Dividir(string linha, char separador)
        {
            var campos = new List<string>();
            var atual = new StringBuilder();
            var aspas = false;
            for (var i = 0; i < linha.Length; i++)
            {
                var c = linha[i];
                if (aspas)
                {
                    if (c == '"')
                    {
                        if (i + 1 < linha.Length && linha[i + 1] == '"') { atual.Append('"'); i++; }
                        else aspas = false;
                    }
                    else atual.Append(c);
                }
                else if (c == '"' && atual.ToString().Trim().Length == 0) { atual.Clear(); aspas = true; }
                else if (c == separador) { campos.Add(atual.ToString()); atual.Clear(); }
                else atual.Append(c);
            }
            campos.Add(atual.ToString());
            return campos;
        }

        /// <summary>
        /// Converte os bytes do arquivo em texto: UTF-8 (com ou sem BOM) quando válido; senão Windows-1252,
        /// que é como o Excel em português salva CSV.
        /// </summary>
        public static string Decodificar(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return "";
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            try
            {
                return new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                var sb = new StringBuilder(bytes.Length);
                foreach (var b in bytes)
                    sb.Append(b >= 0x80 && b <= 0x9F ? Cp1252[b - 0x80] : (char)b);
                return sb.ToString();
            }
        }

        // Faixa 0x80-0x9F do Windows-1252 (o resto coincide com o Latin-1).
        private static readonly char[] Cp1252 =
        {
            (char)0x20AC, (char)0x0081, (char)0x201A, (char)0x0192, (char)0x201E, (char)0x2026, (char)0x2020, (char)0x2021,
            (char)0x02C6, (char)0x2030, (char)0x0160, (char)0x2039, (char)0x0152, (char)0x008D, (char)0x017D, (char)0x008F,
            (char)0x0090, (char)0x2018, (char)0x2019, (char)0x201C, (char)0x201D, (char)0x2022, (char)0x2013, (char)0x2014,
            (char)0x02DC, (char)0x2122, (char)0x0161, (char)0x203A, (char)0x0153, (char)0x009D, (char)0x017E, (char)0x0178,
        };

        // "millimeters;;" (lixo de separador no fim do cabeçalho) vira "millimeters".
        private static string LimparFim(string s) => new string((s ?? "").Trim().TakeWhile(ch => char.IsLetterOrDigit(ch) || ch == '_').ToArray());
    }
}
