using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Syncro.Nucleo.Parametros
{
    /// <summary>Um grupo do arquivo de parâmetros compartilhados.</summary>
    public sealed class GrupoCompartilhado
    {
        /// <summary>Id numérico do grupo no arquivo.</summary>
        public int Id { get; set; }

        /// <summary>Nome do grupo.</summary>
        public string Nome { get; set; }

        /// <inheritdoc />
        public override string ToString() => Nome;
    }

    /// <summary>
    /// Um parâmetro do arquivo de compartilhados. Guarda todas as colunas pelo nome do cabeçalho,
    /// para não perder colunas de versões novas do Revit ao regravar.
    /// </summary>
    public sealed class ParametroCompartilhado
    {
        /// <summary>Colunas da linha PARAM (cabeçalho -> valor).</summary>
        public Dictionary<string, string> Colunas { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private string C(string nome) => Colunas.TryGetValue(nome, out var v) ? v ?? "" : "";

        /// <summary>GUID (identidade do parâmetro em todos os projetos e famílias).</summary>
        public string Guid { get => C("GUID"); set => Colunas["GUID"] = value; }

        /// <summary>Nome.</summary>
        public string Nome { get => C("NAME"); set => Colunas["NAME"] = value; }

        /// <summary>Tipo de dado, como o Revit gravou (TEXT, LENGTH ou um id de especificação).</summary>
        public string TipoDado => C("DATATYPE");

        /// <summary>Id do grupo.</summary>
        public int Grupo
        {
            get => int.TryParse(C("GROUP"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var g) ? g : 0;
            set => Colunas["GROUP"] = value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Visível nas Propriedades.</summary>
        public bool Visivel { get => C("VISIBLE") != "0"; set => Colunas["VISIBLE"] = value ? "1" : "0"; }

        /// <summary>Descrição (aparece como dica no Revit).</summary>
        public string Descricao { get => C("DESCRIPTION"); set => Colunas["DESCRIPTION"] = value ?? ""; }

        /// <summary>Usuário pode editar o valor.</summary>
        public bool EditavelPeloUsuario { get => C("USERMODIFIABLE") != "0"; set => Colunas["USERMODIFIABLE"] = value ? "1" : "0"; }

        /// <summary>Ocultar quando não tem valor.</summary>
        public bool OcultarSemValor { get => C("HIDEWHENNOVALUE") == "1"; set => Colunas["HIDEWHENNOVALUE"] = value ? "1" : "0"; }
    }

    /// <summary>
    /// Leitura e gravação do arquivo de parâmetros compartilhados do Revit (texto separado por tabulação,
    /// com seções *META, *GROUP e *PARAM). Mantém a codificação, as linhas de comentário e as colunas desconhecidas.
    /// </summary>
    public sealed class ArquivoCompartilhados
    {
        private static readonly string[] CabecalhoPadrao =
            { "GUID", "NAME", "DATATYPE", "DATACATEGORY", "GROUP", "VISIBLE", "DESCRIPTION", "USERMODIFIABLE", "HIDEWHENNOVALUE" };

        private readonly List<string> _antes = new List<string>();
        private string[] _cabecalhoParam = CabecalhoPadrao;
        private Encoding _codificacao = new UnicodeEncoding(false, true);

        /// <summary>Grupos.</summary>
        public List<GrupoCompartilhado> Grupos { get; } = new List<GrupoCompartilhado>();

        /// <summary>Parâmetros.</summary>
        public List<ParametroCompartilhado> Parametros { get; } = new List<ParametroCompartilhado>();

        /// <summary>Lê o arquivo.</summary>
        public static ArquivoCompartilhados Ler(string caminho)
        {
            var bytes = File.ReadAllBytes(caminho);
            var a = new ArquivoCompartilhados { _codificacao = Detectar(bytes) };
            var texto = a._codificacao.GetString(bytes);
            if (texto.Length > 0 && texto[0] == '﻿') texto = texto.Substring(1);
            a.Interpretar(texto);
            return a;
        }

        /// <summary>Interpreta o conteúdo (usado também pelos testes).</summary>
        public static ArquivoCompartilhados DeTexto(string texto)
        {
            var a = new ArquivoCompartilhados();
            a.Interpretar(texto);
            return a;
        }

        private void Interpretar(string texto)
        {
            string[] cabecalhoGrupo = { "ID", "NAME" };
            foreach (var bruta in texto.Replace("\r\n", "\n").Split('\n'))
            {
                if (bruta.Length == 0) continue;
                var c = bruta.Split('\t');
                switch (c[0])
                {
                    case "*GROUP": cabecalhoGrupo = c.Skip(1).ToArray(); break;
                    case "*PARAM": _cabecalhoParam = c.Skip(1).ToArray(); break;
                    case "GROUP":
                        var id = Array.IndexOf(cabecalhoGrupo, "ID");
                        var nome = Array.IndexOf(cabecalhoGrupo, "NAME");
                        Grupos.Add(new GrupoCompartilhado
                        {
                            Id = int.Parse(c[1 + Math.Max(0, id)], CultureInfo.InvariantCulture),
                            Nome = 1 + nome < c.Length ? c[1 + nome] : "",
                        });
                        break;
                    case "PARAM":
                        var p = new ParametroCompartilhado();
                        for (var i = 0; i < _cabecalhoParam.Length; i++)
                            p.Colunas[_cabecalhoParam[i]] = i + 1 < c.Length ? c[i + 1] : "";
                        Parametros.Add(p);
                        break;
                    default:
                        // Comentários e META ficam como estavam (antes dos grupos).
                        if (c[0] != "*META" && c[0] != "META" && !bruta.StartsWith("#", StringComparison.Ordinal)) continue;
                        _antes.Add(bruta);
                        break;
                }
            }
            if (!_antes.Any(l => l.StartsWith("*META", StringComparison.Ordinal)))
            {
                _antes.Add("*META\tVERSION\tMINVERSION");
                _antes.Add("META\t2\t1");
            }
        }

        /// <summary>Gera o texto do arquivo.</summary>
        public string ParaTexto()
        {
            var sb = new StringBuilder();
            foreach (var l in _antes) sb.Append(l).Append("\r\n");
            sb.Append("*GROUP\tID\tNAME\r\n");
            foreach (var g in Grupos.OrderBy(g => g.Id))
                sb.Append("GROUP\t").Append(g.Id.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(Limpo(g.Nome)).Append("\r\n");
            sb.Append("*PARAM\t").Append(string.Join("\t", _cabecalhoParam)).Append("\r\n");
            foreach (var p in Parametros)
                sb.Append("PARAM\t").Append(string.Join("\t", _cabecalhoParam.Select(h => Limpo(p.Colunas.TryGetValue(h, out var v) ? v : "")))).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>Grava o arquivo, guardando antes uma cópia .bak do original.</summary>
        public void Salvar(string caminho)
        {
            if (File.Exists(caminho)) File.Copy(caminho, caminho + ".bak", true);
            File.WriteAllText(caminho, ParaTexto(), _codificacao);
        }

        /// <summary>Confere nomes vazios ou repetidos e grupos inexistentes. Devolve a lista de problemas.</summary>
        public List<string> Validar()
        {
            var problemas = new List<string>();
            var ids = new HashSet<int>(Grupos.Select(g => g.Id));
            foreach (var dup in Parametros.GroupBy(p => p.Nome, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                problemas.Add($"Nome repetido: {dup.Key}");
            foreach (var dup in Parametros.GroupBy(p => p.Guid, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                problemas.Add($"GUID repetido: {dup.Key}");
            foreach (var p in Parametros)
            {
                if (string.IsNullOrWhiteSpace(p.Nome)) problemas.Add($"Parâmetro sem nome ({p.Guid})");
                if (!ids.Contains(p.Grupo)) problemas.Add($"{p.Nome}: grupo {p.Grupo} não existe");
            }
            foreach (var dup in Grupos.GroupBy(g => g.Nome, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                problemas.Add($"Grupo repetido: {dup.Key}");
            return problemas;
        }

        /// <summary>Cria um grupo novo (ou devolve o existente com o mesmo nome).</summary>
        public GrupoCompartilhado NovoGrupo(string nome)
        {
            var existente = Grupos.FirstOrDefault(g => string.Equals(g.Nome, nome, StringComparison.OrdinalIgnoreCase));
            if (existente != null) return existente;
            var g = new GrupoCompartilhado { Id = Grupos.Count == 0 ? 1 : Grupos.Max(x => x.Id) + 1, Nome = nome };
            Grupos.Add(g);
            return g;
        }

        /// <summary>Gera GUID novo para o parâmetro (vira outro parâmetro para o Revit).</summary>
        public static void NovoGuid(ParametroCompartilhado p) => p.Guid = System.Guid.NewGuid().ToString();

        // Tabulação e quebra de linha quebrariam o arquivo.
        private static string Limpo(string s) => (s ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");

        private static Encoding Detectar(byte[] b)
        {
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return new UnicodeEncoding(false, true);
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return new UnicodeEncoding(true, true);
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return new UTF8Encoding(true);
            return new UTF8Encoding(false);
        }
    }
}
