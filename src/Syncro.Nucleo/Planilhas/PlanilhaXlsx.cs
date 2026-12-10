using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace Syncro.Nucleo.Planilhas
{
    /// <summary>Aparência de uma célula na planilha gerada.</summary>
    public enum EstiloCelula
    {
        /// <summary>Texto comum.</summary>
        Normal,
        /// <summary>Cabeçalho (negrito, fundo azul claro).</summary>
        Cabecalho,
        /// <summary>Valor de parâmetro de tipo (fundo amarelo).</summary>
        Tipo,
        /// <summary>Somente leitura (fundo vermelho claro, texto cinza).</summary>
        SomenteLeitura,
        /// <summary>O parâmetro não existe neste elemento (fundo cinza).</summary>
        Inexistente,
        /// <summary>Título (negrito, sem fundo).</summary>
        Titulo,
    }

    /// <summary>Lista suspensa em uma faixa de células, com os valores vindos de uma faixa de outra aba.</summary>
    public sealed class ValidacaoLista
    {
        /// <summary>Coluna (0 = A).</summary>
        public int Coluna { get; set; }

        /// <summary>Primeira linha (1 = linha 1 do Excel).</summary>
        public int LinhaInicial { get; set; }

        /// <summary>Última linha (1 = linha 1 do Excel).</summary>
        public int LinhaFinal { get; set; }

        /// <summary>Faixa com os valores, ex.: <c>'Listas'!$A$2:$A$20</c>.</summary>
        public string Origem { get; set; }
    }

    /// <summary>Uma aba de planilha: nome e linhas (cada linha é uma lista de textos).</summary>
    public sealed class AbaPlanilha
    {
        private readonly Dictionary<long, EstiloCelula> _estilos = new Dictionary<long, EstiloCelula>();

        /// <summary>Aba oculta (ex.: listas de valores das listas suspensas).</summary>
        public bool Oculta { get; set; }

        /// <summary>Listas suspensas da aba.</summary>
        public List<ValidacaoLista> Validacoes { get; } = new List<ValidacaoLista>();

        /// <summary>Define o estilo de uma célula (linha e coluna começando em 0).</summary>
        public void DefinirEstilo(int linha, int coluna, EstiloCelula estilo) => _estilos[(long)linha * 100000 + coluna] = estilo;

        /// <summary>Estilo da célula. Sem estilo definido: cabeçalho na linha 0, normal nas demais.</summary>
        public EstiloCelula Estilo(int linha, int coluna) =>
            _estilos.TryGetValue((long)linha * 100000 + coluna, out var e) ? e : linha == 0 ? EstiloCelula.Cabecalho : EstiloCelula.Normal;

        /// <summary>Nome da aba (máx. 31 caracteres no Excel).</summary>
        public string Nome { get; set; }

        /// <summary>Linhas; a primeira costuma ser o cabeçalho.</summary>
        public List<List<string>> Linhas { get; set; } = new List<List<string>>();

        /// <summary>Largura de cada coluna em caracteres (opcional).</summary>
        public List<double> LargurasColunas { get; set; } = new List<double>();
    }

    /// <summary>
    /// Leitura e escrita de .xlsx sem bibliotecas externas (o arquivo é um zip de XMLs).
    /// Atende o que as ferramentas precisam: textos, números e cabeçalho em negrito.
    /// Sem dependência extra, evita conflito de DLL com outros add-ins dentro do Revit.
    /// </summary>
    public static class PlanilhaXlsx
    {
        private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace NsRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace NsPkgRel = "http://schemas.openxmlformats.org/package/2006/relationships";

        /// <summary>Grava as abas em um .xlsx. A primeira linha de cada aba sai em negrito e congelada.</summary>
        public static void Escrever(string caminho, IList<AbaPlanilha> abas)
        {
            if (abas == null || abas.Count == 0) throw new ArgumentException("Nenhuma aba para gravar.");
            var nomes = NomesUnicos(abas.Select(a => a.Nome));

            if (File.Exists(caminho)) File.Delete(caminho);
            using (var zip = ZipFile.Open(caminho, ZipArchiveMode.Create))
            {
                Gravar(zip, "[Content_Types].xml", ContentTypes(abas.Count));
                Gravar(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");

                var wb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
                var rels = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
                for (var i = 0; i < abas.Count; i++)
                {
                    var oculta = abas[i].Oculta ? " state=\"hidden\"" : "";
                    wb.Append($"<sheet name=\"{Esc(nomes[i])}\" sheetId=\"{i + 1}\"{oculta} r:id=\"rId{i + 1}\"/>");
                    rels.Append($"<Relationship Id=\"rId{i + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{i + 1}.xml\"/>");
                }
                rels.Append($"<Relationship Id=\"rId{abas.Count + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
                wb.Append("</sheets></workbook>");
                Gravar(zip, "xl/workbook.xml", wb.ToString());
                Gravar(zip, "xl/_rels/workbook.xml.rels", rels.ToString());
                Gravar(zip, "xl/styles.xml", Estilos());

                for (var i = 0; i < abas.Count; i++)
                    Gravar(zip, $"xl/worksheets/sheet{i + 1}.xml", Aba(abas[i]));
            }
        }

        /// <summary>Lê todas as abas de um .xlsx (valores como texto, como aparecem nas células).</summary>
        public static List<AbaPlanilha> Ler(string caminho)
        {
            using (var fs = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                var compartilhados = LerCompartilhados(zip);
                var workbook = LerXml(zip, "xl/workbook.xml");
                var rels = LerXml(zip, "xl/_rels/workbook.xml.rels");
                var alvos = rels.Root.Elements(NsPkgRel + "Relationship")
                    .ToDictionary(r => (string)r.Attribute("Id"), r => (string)r.Attribute("Target"));

                var saida = new List<AbaPlanilha>();
                foreach (var sheet in workbook.Root.Element(Ns + "sheets").Elements(Ns + "sheet"))
                {
                    var alvo = alvos[(string)sheet.Attribute(NsRel + "id")].TrimStart('/');
                    if (!alvo.StartsWith("xl/", StringComparison.OrdinalIgnoreCase)) alvo = "xl/" + alvo;
                    saida.Add(new AbaPlanilha
                    {
                        Nome = (string)sheet.Attribute("name"),
                        Linhas = LerAba(LerXml(zip, alvo), compartilhados),
                    });
                }
                return saida;
            }
        }

        /// <summary>Converte índice de coluna (0 = A) em letras.</summary>
        public static string Coluna(int indice)
        {
            var s = "";
            for (var n = indice + 1; n > 0; n = (n - 1) / 26) s = (char)('A' + (n - 1) % 26) + s;
            return s;
        }

        /// <summary>Converte letras de coluna (A, AB) em índice (0 = A).</summary>
        public static int IndiceColuna(string letras)
        {
            var n = 0;
            foreach (var c in letras) n = n * 26 + (char.ToUpperInvariant(c) - 'A' + 1);
            return n - 1;
        }

        private static List<List<string>> LerAba(XDocument xml, List<string> compartilhados)
        {
            var linhas = new List<List<string>>();
            var dados = xml.Root.Element(Ns + "sheetData");
            if (dados == null) return linhas;

            foreach (var row in dados.Elements(Ns + "row"))
            {
                var numero = (int?)row.Attribute("r") ?? linhas.Count + 1;
                while (linhas.Count < numero - 1) linhas.Add(new List<string>());
                var linha = new List<string>();
                var proxima = 0;
                foreach (var c in row.Elements(Ns + "c"))
                {
                    var r = (string)c.Attribute("r");
                    var col = r == null ? proxima : IndiceColuna(new string(r.TakeWhile(char.IsLetter).ToArray()));
                    while (linha.Count < col) linha.Add("");
                    linha.Add(ValorCelula(c, compartilhados));
                    proxima = col + 1;
                }
                linhas.Add(linha);
            }
            return linhas;
        }

        private static string ValorCelula(XElement c, List<string> compartilhados)
        {
            var tipo = (string)c.Attribute("t");
            if (tipo == "inlineStr") return string.Concat(c.Descendants(Ns + "t").Select(t => t.Value));
            var v = c.Element(Ns + "v")?.Value ?? "";
            switch (tipo)
            {
                case "s": return int.TryParse(v, out var i) && i < compartilhados.Count ? compartilhados[i] : "";
                case "b": return v == "1" ? "VERDADEIRO" : "FALSO";
                case "str":
                case "e": return v;
                default:
                    // Número: devolve com vírgula decimal, como o usuário vê no Excel em pt-BR.
                    return double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
                        ? d.ToString("0.##########", CultureInfo.GetCultureInfo("pt-BR"))
                        : v;
            }
        }

        private static List<string> LerCompartilhados(ZipArchive zip)
        {
            var entrada = zip.GetEntry("xl/sharedStrings.xml");
            if (entrada == null) return new List<string>();
            using (var s = entrada.Open())
                return XDocument.Load(s).Root.Elements(Ns + "si")
                    .Select(si => string.Concat(si.Descendants(Ns + "t").Select(t => t.Value)))
                    .ToList();
        }

        private static XDocument LerXml(ZipArchive zip, string nome)
        {
            var entrada = zip.GetEntry(nome) ?? throw new InvalidDataException($"Arquivo .xlsx inválido: falta {nome}.");
            using (var s = entrada.Open()) return XDocument.Load(s);
        }

        private static string Aba(AbaPlanilha aba)
        {
            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");

            var colunas = aba.Linhas.Count == 0 ? 0 : aba.Linhas.Max(l => l.Count);
            if (colunas > 0)
            {
                sb.Append("<cols>");
                for (var c = 0; c < colunas; c++)
                {
                    var largura = c < aba.LargurasColunas.Count ? aba.LargurasColunas[c]
                        : Math.Min(60, Math.Max(10, aba.Linhas.Take(200).Max(l => c < l.Count ? (l[c] ?? "").Length : 0) + 2));
                    sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{largura.ToString(CultureInfo.InvariantCulture)}\" customWidth=\"1\"/>");
                }
                sb.Append("</cols>");
            }

            sb.Append("<sheetData>");
            for (var r = 0; r < aba.Linhas.Count; r++)
            {
                sb.Append($"<row r=\"{r + 1}\">");
                var linha = aba.Linhas[r];
                for (var c = 0; c < linha.Count; c++)
                {
                    var valor = linha[c] ?? "";
                    var indice = (int)aba.Estilo(r, c);
                    var estilo = indice == 0 ? "" : $" s=\"{indice}\"";
                    sb.Append($"<c r=\"{Coluna(c)}{r + 1}\" t=\"inlineStr\"{estilo}><is><t xml:space=\"preserve\">{Esc(valor)}</t></is></c>");
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData>");
            if (aba.Validacoes.Count > 0)
            {
                sb.Append($"<dataValidations count=\"{aba.Validacoes.Count}\">");
                foreach (var v in aba.Validacoes)
                    sb.Append($"<dataValidation type=\"list\" allowBlank=\"1\" showErrorMessage=\"1\" errorStyle=\"warning\" sqref=\"{Coluna(v.Coluna)}{v.LinhaInicial}:{Coluna(v.Coluna)}{v.LinhaFinal}\"><formula1>{Esc(v.Origem)}</formula1></dataValidation>");
                sb.Append("</dataValidations>");
            }
            sb.Append("</worksheet>");
            return sb.ToString();
        }

        /// <summary>Estilos na mesma ordem de <see cref="EstiloCelula"/> (o índice do enum é o índice do cellXfs).</summary>
        private static string Estilos() =>
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
            "<fonts count=\"3\">" +
            "<font><sz val=\"10\"/><color rgb=\"FF595959\"/><name val=\"Segoe UI\"/></font>" +
            "<font><b/><sz val=\"10\"/><color rgb=\"FF10475C\"/><name val=\"Segoe UI\"/></font>" +
            "<font><sz val=\"10\"/><color rgb=\"FF8C8C8C\"/><name val=\"Segoe UI\"/></font>" +
            "</fonts>" +
            "<fills count=\"6\">" +
            "<fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
            "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFDCE5E9\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
            "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFFFF2CC\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
            "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFFBE2E2\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
            "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFEDEDED\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
            "</fills>" +
            "<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border><border><left/><right/><top/><bottom style=\"medium\"><color rgb=\"FF10475C\"/></bottom><diagonal/></border></borders>" +
            "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
            "<cellXfs count=\"6\">" +
            "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
            "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" +
            "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"3\" borderId=\"0\" xfId=\"0\" applyFill=\"1\"/>" +
            "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"4\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>" +
            "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"5\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>" +
            "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
            "</cellXfs>" +
            "</styleSheet>";

        private static string ContentTypes(int abas)
        {
            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
            for (var i = 1; i <= abas; i++)
                sb.Append($"<Override PartName=\"/xl/worksheets/sheet{i}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            return sb.Append("</Types>").ToString();
        }

        private static List<string> NomesUnicos(IEnumerable<string> nomes)
        {
            var saida = new List<string>();
            foreach (var n in nomes)
            {
                var limpo = new string((string.IsNullOrWhiteSpace(n) ? "Planilha" : n)
                    .Select(ch => "[]:*?/\\".IndexOf(ch) >= 0 ? '_' : ch).ToArray());
                if (limpo.Length > 31) limpo = limpo.Substring(0, 31);
                var candidato = limpo;
                for (var k = 2; saida.Contains(candidato, StringComparer.OrdinalIgnoreCase); k++)
                    candidato = (limpo.Length > 27 ? limpo.Substring(0, 27) : limpo) + " (" + k + ")";
                saida.Add(candidato);
            }
            return saida;
        }

        private static void Gravar(ZipArchive zip, string nome, string conteudo)
        {
            using (var s = zip.CreateEntry(nome, CompressionLevel.Optimal).Open())
            {
                var bytes = new UTF8Encoding(false).GetBytes(conteudo);
                s.Write(bytes, 0, bytes.Length);
            }
        }

        private static string Esc(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s)
            {
                switch (ch)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    default:
                        if (ch < 0x20 && ch != '\t' && ch != '\n' && ch != '\r') continue; // inválido em XML
                        sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
