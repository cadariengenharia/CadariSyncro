using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Syncro.Nucleo.InformacoesProjeto
{
    /// <summary>Uma linha da planilha RELAÇÃO DE PROJETOS (só as colunas que o Preencher informações de projeto usa).</summary>
    public sealed class LinhaRelacao
    {
        /// <summary>Linha no Excel (para a mensagem).</summary>
        public int LinhaExcel { get; set; }

        /// <summary>Coluna B: Nº Cadari (ex.: CA-1486).</summary>
        public string Codigo { get; set; }

        /// <summary>Coluna D: nome do projeto / obra.</summary>
        public string Nome { get; set; }

        /// <summary>Coluna F: cliente (incorporadora).</summary>
        public string Cliente { get; set; }

        /// <summary>Coluna AH: RRT.</summary>
        public string Rrt { get; set; }

        /// <summary>Coluna AJ: ART.</summary>
        public string Art { get; set; }

        /// <summary>Coluna AK: cidade.</summary>
        public string Cidade { get; set; }

        /// <summary>Coluna AL: estado (UF).</summary>
        public string Estado { get; set; }

        /// <summary>Coluna AM: endereço.</summary>
        public string Endereco { get; set; }

        /// <summary>Coluna BO: proprietário.</summary>
        public string Proprietario { get; set; }

        /// <summary>Coluna BP: CNPJ / CPF do proprietário.</summary>
        public string Cnpj { get; set; }
    }

    /// <summary>
    /// Leitura da planilha RELAÇÃO DE PROJETOS (aba de mesmo nome, dados a partir da linha 8), como a antiga rotina
    /// Dynamo PREENCHER INFORMAÇÕES DE PROJETO: a linha do projeto é a que tem "CA-" + número do projeto na coluna B.
    /// </summary>
    public static class RelacaoProjetos
    {
        /// <summary>Nome da aba.</summary>
        public const string Aba = "RELAÇÃO DE PROJETOS";

        /// <summary>Primeira linha de dados (1 = primeira linha do Excel).</summary>
        public const int PrimeiraLinha = 8;

        /// <summary>Última linha lida (a rotina lia até a 2000).</summary>
        public const int UltimaLinha = 2000;

        private static readonly int ColCodigo = Coluna("B"), ColNome = Coluna("D"), ColCliente = Coluna("F"),
            ColRrt = Coluna("AH"), ColArt = Coluna("AJ"), ColCidade = Coluna("AK"), ColEstado = Coluna("AL"),
            ColEndereco = Coluna("AM"), ColProprietario = Coluna("BO"), ColCnpj = Coluna("BP");

        /// <summary>Código da planilha para o número do projeto do Revit: "1486" → "CA-1486".</summary>
        public static string Codigo(string numeroProjeto)
        {
            var n = (numeroProjeto ?? "").Trim();
            return n.StartsWith("CA-", StringComparison.OrdinalIgnoreCase) ? n : "CA-" + n;
        }

        /// <summary>
        /// Procura o projeto nas linhas da aba (linha 0 = linha 1 do Excel). Se o código aparecer mais de uma vez,
        /// vale a última, como na rotina; <paramref name="repeticoes"/> diz quantas vezes apareceu.
        /// </summary>
        public static LinhaRelacao Buscar(IList<List<string>> linhas, string numeroProjeto, out int repeticoes)
        {
            repeticoes = 0;
            var codigo = Codigo(numeroProjeto);
            LinhaRelacao achada = null;
            var fim = Math.Min(linhas?.Count ?? 0, UltimaLinha);
            for (var i = PrimeiraLinha - 1; i < fim; i++)
            {
                var l = linhas[i];
                if (!string.Equals(Celula(l, ColCodigo), codigo, StringComparison.OrdinalIgnoreCase)) continue;
                repeticoes++;
                achada = new LinhaRelacao
                {
                    LinhaExcel = i + 1,
                    Codigo = Celula(l, ColCodigo),
                    Nome = Celula(l, ColNome),
                    Cliente = Celula(l, ColCliente),
                    Rrt = Celula(l, ColRrt),
                    Art = Celula(l, ColArt),
                    Cidade = Celula(l, ColCidade),
                    Estado = Celula(l, ColEstado),
                    Endereco = Celula(l, ColEndereco),
                    Proprietario = Celula(l, ColProprietario),
                    Cnpj = Celula(l, ColCnpj),
                };
            }
            return achada;
        }

        private static string Celula(IList<string> linha, int coluna) =>
            linha != null && coluna < linha.Count ? (linha[coluna] ?? "").Trim() : "";

        /// <summary>Letras da coluna → índice (A = 0).</summary>
        private static int Coluna(string letras)
        {
            var n = 0;
            foreach (var c in letras) n = n * 26 + (c - 'A' + 1);
            return n - 1;
        }
    }

    /// <summary>Responsável técnico que vai para as Informações do projeto, os carimbos e as folhas.</summary>
    public sealed class ResponsavelTecnico
    {
        /// <summary>Nome completo (Aprovado por / Verificado por das folhas).</summary>
        public string Nome { get; set; }

        /// <summary>Nome com a formação (CA_Responsável Técnico).</summary>
        public string NomeComTitulo { get; set; }

        /// <summary>Registro (CA_CAU/CREA).</summary>
        public string Registro { get; set; }

        /// <summary>Parâmetro sim/não do carimbo que fica marcado (CA_CREA ou CA_CAU); o outro fica desmarcado.</summary>
        public string ConselhoMarcado { get; set; }

        /// <summary>Parâmetro sim/não do carimbo que fica desmarcado.</summary>
        public string ConselhoDesmarcado { get; set; }
    }

    /// <summary>
    /// Regras da antiga rotina Dynamo PREENCHER INFORMAÇÕES DE PROJETO, sem Revit: quem é o responsável técnico pela
    /// disciplina, ART ou RRT, endereço, tensão pela UF, logo pela incorporadora e a ordem dos valores.
    /// </summary>
    public static class RegrasInformacoesProjeto
    {
        /// <summary>
        /// Palavras em CA_Disciplina que pedem ART e o responsável de engenharia mecânica (CREA).
        /// Nas outras disciplinas vale RRT e o responsável com CAU.
        /// </summary>
        public static readonly string[] DisciplinasComArt =
        {
            "CLIMATIZAÇÃO", "PRESSURIZAÇÃO", "PRESSURIZAÇÃO DE ESCADA DE SEGURANÇA", "SANITÁRIO",
            "HIDRÁULICO", "ESGOTO", "DRENAGEM", "HIDROSSANITÁRIO",
        };

        /// <summary>Responsável das disciplinas com ART (mecânica e hidrossanitário).</summary>
        public static readonly ResponsavelTecnico ResponsavelCrea = new ResponsavelTecnico
        {
            Nome = "SIMONE LASMAR DE CARVALHO",
            NomeComTitulo = "SIMONE LASMAR DE CARVALHO - ENG. INDUSTRIAL MECÂNICA",
            Registro = "134.288/D-MG",
            ConselhoMarcado = "CA_CREA",
            ConselhoDesmarcado = "CA_CAU",
        };

        /// <summary>Responsável das demais disciplinas (RRT).</summary>
        public static readonly ResponsavelTecnico ResponsavelCau = new ResponsavelTecnico
        {
            Nome = "CARLOS ADRIANO DE FREITAS JORGE",
            NomeComTitulo = "CARLOS ADRIANO DE FREITAS JORGE - ENG. SEGURANÇA",
            Registro = "A31927-9",
            ConselhoMarcado = "CA_CAU",
            ConselhoDesmarcado = "CA_CREA",
        };

        /// <summary>Tensão da rede (V) por UF. UF fora da lista: 0 (não preenche).</summary>
        private static readonly Dictionary<string, int> TensaoPorUf = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["AC"] = 127, ["AL"] = 220, ["AP"] = 127, ["AM"] = 127, ["BA"] = 220,
            ["CE"] = 220, ["DF"] = 220, ["ES"] = 127, ["GO"] = 220, ["MA"] = 220,
            ["MT"] = 127, ["MS"] = 127, ["MG"] = 127, ["PA"] = 127, ["PB"] = 220,
            ["PR"] = 127, ["PE"] = 220, ["PI"] = 220, ["RJ"] = 127, ["RN"] = 220,
            ["RS"] = 220, ["RO"] = 127, ["RR"] = 127, ["SC"] = 220, ["SP"] = 127,
            ["TO"] = 220,
        };

        /// <summary>
        /// Posição do logo da incorporadora entre os tipos de carimbo que não são CA_Formato (ordenados pelo nome).
        /// -1: sem logo.
        /// </summary>
        private static readonly Dictionary<string, int> LogoPorIncorporadora = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["RIVA INCORPORADORA"] = 0,
            ["PATRIMAR"] = 1,
            ["DIRECIONAL"] = 2,
            ["ABYTÁ INCORPORADORA"] = 2, // mesmo logo da Direcional
            ["VALE"] = 3,
            ["NOVOLAR - GRUPO PATRIMAR"] = 4,
            ["EMCCAMP"] = 5,
            ["MRV ENGENHARIA"] = 6,
            ["MAC MINAS"] = 7,
            ["GRUPO LAGUNA"] = 8,
        };

        private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

        /// <summary>A disciplina do projeto (CA_Disciplina) pede ART e o responsável com CREA.</summary>
        public static bool UsaArt(string caDisciplina)
        {
            var d = Maiusculas(caDisciplina);
            return d.Length > 0 && DisciplinasComArt.Any(p => d.Contains(p));
        }

        /// <summary>Responsável técnico pela disciplina.</summary>
        public static ResponsavelTecnico Responsavel(string caDisciplina) => UsaArt(caDisciplina) ? ResponsavelCrea : ResponsavelCau;

        /// <summary>Tensão em V pela UF; 0 se a UF não for conhecida.</summary>
        public static int Tensao(string uf) => TensaoPorUf.TryGetValue((uf ?? "").Trim(), out var v) ? v : 0;

        /// <summary>Posição do logo da incorporadora (-1 se não tiver).</summary>
        public static int IndiceLogo(string cliente) => LogoPorIncorporadora.TryGetValue(Maiusculas(cliente), out var i) ? i : -1;

        /// <summary>Nomes de incorporadora com logo (para procurar o tipo de carimbo pelo nome).</summary>
        public static IEnumerable<string> Incorporadoras => LogoPorIncorporadora.Keys;

        /// <summary>"Rua X, 10" + "Belo Horizonte" + "MG" → "RUA X, 10, BELO HORIZONTE - MG".</summary>
        public static string Endereco(LinhaRelacao l) => Maiusculas($"{l.Endereco}, {l.Cidade} - {l.Estado}");

        /// <summary>Maiúsculas como na rotina (String.ToUpper), sem espaços nas pontas.</summary>
        public static string Maiusculas(string texto) => (texto ?? "").Trim().ToUpper(PtBr);

        /// <summary>
        /// Valores das Informações do projeto, na ordem da rotina, já em maiúsculas. Valor vazio na planilha fica
        /// vazio aqui (a gravação pula, para não apagar o que já está no modelo).
        /// </summary>
        public static List<KeyValuePair<CampoInformacao, string>> Valores(LinhaRelacao l, string caDisciplina)
        {
            var usaArt = UsaArt(caDisciplina);
            var tensao = Tensao(l.Estado);
            return new List<KeyValuePair<CampoInformacao, string>>
            {
                Par(CampoInformacao.NomeProjeto, Maiusculas(l.Nome)),
                Par(CampoInformacao.NomeCliente, Maiusculas(l.Cliente)),
                Par(CampoInformacao.Estado, Maiusculas(l.Estado)),
                Par(CampoInformacao.Endereco, Endereco(l)),
                Par(CampoInformacao.ArtRrt, SemZerosDecimais(Maiusculas(usaArt ? l.Art : l.Rrt))),
                Par(CampoInformacao.Cliente, Maiusculas(l.Proprietario)),
                Par(CampoInformacao.Cnpj, Maiusculas(l.Cnpj)),
                Par(CampoInformacao.Tensao, tensao > 0 ? tensao.ToString(CultureInfo.InvariantCulture) : ""),
            };
        }

        /// <summary>Tira o ",000000" que o Dynamo deixava em números (ex.: ART lida como número).</summary>
        public static string SemZerosDecimais(string texto) =>
            texto != null && texto.EndsWith(",000000", StringComparison.Ordinal) ? texto.Substring(0, texto.Length - 7) : texto;

        /// <summary>Texto sem acento e em maiúsculas, para comparar nomes.</summary>
        public static string Comparavel(string texto)
        {
            var d = Maiusculas(texto).Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (var c in d)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString();
        }

        private static KeyValuePair<CampoInformacao, string> Par(CampoInformacao c, string v) => new KeyValuePair<CampoInformacao, string>(c, v ?? "");
    }

    /// <summary>Campos das Informações do projeto preenchidos pela ferramenta, na ordem da rotina.</summary>
    public enum CampoInformacao
    {
        /// <summary>Nome do projeto (Project Name).</summary>
        NomeProjeto,
        /// <summary>Nome do cliente (Client Name).</summary>
        NomeCliente,
        /// <summary>CA_Estado.</summary>
        Estado,
        /// <summary>Endereço do projeto (Project Address).</summary>
        Endereco,
        /// <summary>CA_Nº da RRT/ART.</summary>
        ArtRrt,
        /// <summary>CA_Cliente (proprietário).</summary>
        Cliente,
        /// <summary>CA_CNPJ / CPF - Proprietário.</summary>
        Cnpj,
        /// <summary>CA_Tensão.</summary>
        Tensao,
    }
}
