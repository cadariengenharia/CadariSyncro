using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Syncro.Nucleo.Usuarios
{
    /// <summary>Uma pessoa da equipe: e-mail, nome completo, sigla e disciplinas.</summary>
    public sealed class MembroEquipe
    {
        /// <summary>
        /// Disciplinas da pessoa (BIM, MEC, ADI, PCI, HID), que decidem quais abas Sy-* ela vê (decisão 0007).
        /// Vazia: só as abas Syncro e Personalização.
        /// </summary>
        public List<string> Disciplinas { get; set; } = new List<string>();

        /// <summary>E-mail (minúsculas).</summary>
        public string Email { get; set; }

        /// <summary>Nome completo (vai para CA_Autor da Família e para o log).</summary>
        public string Nome { get; set; }

        /// <summary>Sigla (ex.: HVLO). Vazia na lista: gerada pelo nome.</summary>
        public string Sigla { get; set; }
    }

    /// <summary>Siglas a partir do nome completo: iniciais, sem "de", "da", "do", "das", "dos" e "e".</summary>
    public static class Siglas
    {
        private static readonly HashSet<string> Particulas = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "de", "da", "do", "das", "dos", "e", "d'", "di", "du", "del", "van", "von",
        };

        /// <summary>"Henrique Viana Lima de Oliveira" → "HVLO". Vazio se não houver nome.</summary>
        public static string Gerar(string nomeCompleto)
        {
            var sb = new StringBuilder();
            foreach (var parte in (nomeCompleto ?? "").Split(new[] { ' ', '\t', '-' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (Particulas.Contains(parte)) continue;
                var c = SemAcento(parte).FirstOrDefault(char.IsLetter);
                if (c != default(char)) sb.Append(char.ToUpperInvariant(c));
            }
            return sb.ToString();
        }

        private static string SemAcento(string texto)
        {
            var d = texto.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (var c in d)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString();
        }
    }

    /// <summary>
    /// Lista da equipe num CSV que todos possam ler (caminho em <c>ArquivoEquipe</c> no config.json). Colunas,
    /// em qualquer ordem: Email (ou E-mail), Nome completo (ou Nome, Name), Sigla (opcional, gerada pelo nome) e
    /// Disciplina (opcional; mais de uma separadas por barra, ex.: MEC/BIM).
    /// Aceita vírgula ou ponto e vírgula, com ou sem aspas. Arquivo ausente ou sem permissão = lista vazia
    /// (o Syncro usa o nome da conta).
    /// </summary>
    public static class ArquivoEquipe
    {
        /// <summary>Lê a lista. Nunca lança: problema de leitura volta lista vazia e o motivo em <paramref name="erro"/>.</summary>
        public static List<MembroEquipe> Ler(string caminho, out string erro)
        {
            erro = null;
            var lista = new List<MembroEquipe>();
            if (string.IsNullOrWhiteSpace(caminho)) return lista;
            string[] linhas;
            try { linhas = File.ReadAllLines(caminho, Encoding.UTF8); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException)
            {
                erro = ex is UnauthorizedAccessException ? "sem permissão para ler a lista da equipe" : ex.Message;
                return lista;
            }
            return Interpretar(linhas);
        }

        /// <summary>Interpreta as linhas do CSV (primeira linha = cabeçalho).</summary>
        public static List<MembroEquipe> Interpretar(IList<string> linhas)
        {
            var lista = new List<MembroEquipe>();
            if (linhas == null || linhas.Count == 0) return lista;
            var cab = linhas[0].TrimStart('﻿');
            var separador = cab.Count(c => c == ';') > cab.Count(c => c == ',') ? ';' : ',';
            var colunas = Separar(cab, separador).Select(Normalizar).ToList();
            int Col(params string[] nomes) => colunas.FindIndex(c => nomes.Select(Normalizar).Contains(c));
            var iEmail = Col("Email", "E-mail");
            var iNome = Col("Nome completo", "NomeCompleto", "Nome", "Name");
            var iSigla = Col("Sigla");
            var iDisciplina = Col("Disciplina", "Disciplinas");
            if (iEmail < 0) return lista;

            for (var i = 1; i < linhas.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(linhas[i])) continue;
                var c = Separar(linhas[i], separador);
                string V(int k) => k >= 0 && k < c.Count ? c[k].Trim() : "";
                var email = V(iEmail).ToLowerInvariant();
                if (email.Length == 0) continue;
                var nome = V(iNome);
                var sigla = V(iSigla).ToUpperInvariant();
                lista.Add(new MembroEquipe
                {
                    Email = email,
                    Nome = nome,
                    Sigla = sigla.Length > 0 ? sigla : Siglas.Gerar(nome),
                    Disciplinas = Rotinas.AbasSyncro.LerDisciplinas(V(iDisciplina)),
                });
            }
            return lista;
        }

        private static string Normalizar(string s) => (s ?? "").Trim().Trim('"').Replace(" ", "").Replace("-", "").ToLowerInvariant();

        private static List<string> Separar(string linha, char separador)
        {
            var campos = new List<string>();
            var sb = new StringBuilder();
            var aspas = false;
            for (var i = 0; i < linha.Length; i++)
            {
                var ch = linha[i];
                if (ch == '"')
                {
                    if (aspas && i + 1 < linha.Length && linha[i + 1] == '"') { sb.Append('"'); i++; }
                    else aspas = !aspas;
                }
                else if (ch == separador && !aspas) { campos.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(ch);
            }
            campos.Add(sb.ToString());
            return campos;
        }
    }
}
