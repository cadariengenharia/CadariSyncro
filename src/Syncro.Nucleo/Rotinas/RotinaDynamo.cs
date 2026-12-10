using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Syncro.Nucleo.Rotinas
{
    /// <summary>
    /// Uma rotina Dynamo com botão no Revit (decisão 0007): da equipe (catálogo da publicação, aba Sy-*)
    /// ou da própria pessoa (aba Personalização). O <see cref="Id"/> é a chave do log e do atalho de teclado:
    /// nunca muda depois de criado.
    /// </summary>
    public sealed class RotinaDynamo
    {
        private static readonly Regex FormatoId = new Regex("^[a-z0-9]+(-[a-z0-9]+)*$");

        /// <summary>Identificador estável (minúsculas, números e hífen).</summary>
        public string Id { get; set; }

        /// <summary>Texto do botão.</summary>
        public string Nome { get; set; }

        /// <summary>Disciplina da rotina da equipe (BIM, HID, PCI, MEC, ADI): escolhe a aba Sy-*. Vazia nas próprias.</summary>
        public string Disciplina { get; set; }

        /// <summary>Painel dentro da aba.</summary>
        public string Painel { get; set; }

        /// <summary>Rotinas do mesmo painel com a mesma pilha ficam empilhadas (2 ou 3 botões pequenos). Opcional.</summary>
        public string Pilha { get; set; }

        /// <summary>Arquivo .dyn. Na equipe, relativo à pasta do catálogo; nas próprias, caminho completo.</summary>
        public string Arquivo { get; set; }

        /// <summary>Uma frase sobre o que a rotina faz (tooltip).</summary>
        public string Descricao { get; set; }

        /// <summary>Quem mantém a rotina.</summary>
        public string Autor { get; set; }

        /// <summary>Versão da rotina (opcional, vai para o log).</summary>
        public string Versao { get; set; }

        /// <summary>Faixa de versões do Revit (ex.: 2025-2026). Vazia: todas.</summary>
        public string VersoesRevit { get; set; }

        /// <summary>Ícone: arquivo .png (relativo à pasta do catálogo ou caminho completo). Vazio: ícone padrão.</summary>
        public string Icone { get; set; }

        /// <summary>Rotina da própria pessoa (aba Personalização).</summary>
        public bool Propria { get; set; }

        /// <summary>Caminho completo do .dyn, já resolvido pelo catálogo.</summary>
        public string CaminhoArquivo { get; set; }

        /// <summary>Caminho completo do ícone, já resolvido pelo catálogo (nulo: padrão).</summary>
        public string CaminhoIcone { get; set; }

        /// <summary>Aba onde o botão fica.</summary>
        public string Aba => Propria ? AbasSyncro.Personalizacao : AbasSyncro.AbaDa(Disciplina);

        /// <summary>Nome interno do botão no Revit. É a ele que o atalho de teclado fica preso.</summary>
        public string NomeBotao => "SyR_" + Id;

        /// <summary>
        /// Confere os campos obrigatórios. Devolve o problema ou nulo se estiver tudo certo.
        /// </summary>
        public string Problema()
        {
            if (string.IsNullOrWhiteSpace(Id)) return "sem Id";
            if (!FormatoId.IsMatch(Id)) return $"Id '{Id}' inválido (use minúsculas, números e hífen)";
            if (string.IsNullOrWhiteSpace(Nome)) return $"'{Id}' sem Nome";
            if (string.IsNullOrWhiteSpace(Arquivo)) return $"'{Id}' sem Arquivo";
            if (!Propria)
            {
                if (!AbasSyncro.Disciplinas.Contains(AbasSyncro.NormalizarDisciplina(Disciplina)))
                    return $"'{Id}': disciplina '{Disciplina}' desconhecida (use {string.Join(", ", AbasSyncro.Disciplinas)})";
                if (string.IsNullOrWhiteSpace(Painel)) return $"'{Id}' sem Painel";
            }
            return null;
        }

        /// <summary>
        /// Cria um Id a partir do nome ("Nº Hidrantes" → "n-hidrantes"), com prefixo opcional.
        /// </summary>
        public static string GerarId(string nome, string prefixo = null)
        {
            var d = (nome ?? "").Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var c in d)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                var l = char.ToLowerInvariant(c);
                sb.Append(l >= 'a' && l <= 'z' || l >= '0' && l <= '9' ? l : '-');
            }
            var id = Regex.Replace(sb.ToString(), "-+", "-").Trim('-');
            if (id.Length > 48) id = id.Substring(0, 48).Trim('-');
            if (id.Length == 0) id = "rotina";
            return string.IsNullOrEmpty(prefixo) ? id : prefixo + "-" + id;
        }
    }

    /// <summary>Faixas de versão do Revit escritas nos manifestos e catálogos ("2022-2026", "2025+", "2024").</summary>
    public static class FaixaVersoes
    {
        /// <summary>
        /// Verdadeiro se a versão do Revit está na faixa. Faixa vazia ou ilegível vale para todas.
        /// Aceita "2022-2026", "2025+", "2024" e listas separadas por vírgula ("2022, 2025-2026").
        /// </summary>
        public static bool Contem(string faixa, string versaoRevit)
        {
            if (string.IsNullOrWhiteSpace(faixa)) return true;
            if (!int.TryParse((versaoRevit ?? "").Trim(), out var v)) return true;
            var algumaLida = false;
            foreach (var parte in faixa.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = parte.Trim();
                if (p.EndsWith("+") && int.TryParse(p.TrimEnd('+'), out var min))
                {
                    algumaLida = true;
                    if (v >= min) return true;
                    continue;
                }
                var traco = p.IndexOf('-');
                if (traco > 0 && int.TryParse(p.Substring(0, traco), out var de) && int.TryParse(p.Substring(traco + 1), out var ate))
                {
                    algumaLida = true;
                    if (v >= de && v <= ate) return true;
                    continue;
                }
                if (int.TryParse(p, out var unica))
                {
                    algumaLida = true;
                    if (v == unica) return true;
                }
            }
            return !algumaLida;
        }
    }
}
