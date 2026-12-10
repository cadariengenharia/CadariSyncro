using System;
using System.Collections.Generic;
using System.Linq;

namespace Syncro.Nucleo.Rotinas
{
    /// <summary>
    /// Abas do Syncro no Revit e quem vê cada uma (decisão 0007). A regra disciplina → abas fica só aqui.
    /// </summary>
    public static class AbasSyncro
    {
        /// <summary>Aba geral, que todos veem.</summary>
        public const string Syncro = "Syncro";

        /// <summary>Aba das rotinas que a própria pessoa adicionou.</summary>
        public const string Personalizacao = "Personalização";

        /// <summary>Prefixo das abas por disciplina (Sy-BIM, Sy-PCI...).</summary>
        public const string Prefixo = "Sy-";

        /// <summary>Disciplinas conhecidas, na ordem em que as abas aparecem.</summary>
        public static readonly string[] Disciplinas = { "BIM", "HID", "PCI", "MEC", "ADI" };

        /// <summary>Abas que cada disciplina abre. Quem é de HID também vê a de PCI.</summary>
        private static readonly Dictionary<string, string[]> AbasPorDisciplina = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["BIM"] = new[] { "BIM" },
            ["HID"] = new[] { "HID", "PCI" },
            ["PCI"] = new[] { "PCI" },
            ["MEC"] = new[] { "MEC" },
            ["ADI"] = new[] { "ADI" },
        };

        /// <summary>Nomes que também valem na lista da equipe (HIS é a pasta antiga da hidráulica).</summary>
        private static readonly Dictionary<string, string> Sinonimos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["HIS"] = "HID",
        };

        /// <summary>Nome da aba de uma disciplina: "PCI" → "Sy-PCI".</summary>
        public static string AbaDa(string disciplina) => Prefixo + NormalizarDisciplina(disciplina);

        /// <summary>Disciplina em maiúsculas, com sinônimos resolvidos ("his" → "HID"). Vazio se não houver.</summary>
        public static string NormalizarDisciplina(string disciplina)
        {
            var d = (disciplina ?? "").Trim().ToUpperInvariant();
            if (d.StartsWith(Prefixo.ToUpperInvariant(), StringComparison.Ordinal)) d = d.Substring(Prefixo.Length);
            return Sinonimos.TryGetValue(d, out var s) ? s : d;
        }

        /// <summary>
        /// Lê as disciplinas de um campo da lista da equipe: "MEC/BIM", "MEC;BIM", "MEC, BIM" ou "MEC BIM".
        /// Só ficam as conhecidas, sem repetir.
        /// </summary>
        public static List<string> LerDisciplinas(string texto)
        {
            return (texto ?? "")
                .Split(new[] { '/', ';', ',', '|', '+', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(NormalizarDisciplina)
                .Where(d => Disciplinas.Contains(d))
                .Distinct()
                .ToList();
        }

        /// <summary>
        /// Abas Sy-* que a pessoa vê, na ordem de <see cref="Disciplinas"/>.
        /// </summary>
        /// <param name="disciplinas">Disciplinas da pessoa na lista da equipe.</param>
        /// <param name="mostrarSyBim">A pessoa ligou a Sy-BIM na Personalização de Rotinas.</param>
        public static List<string> AbasDaPessoa(IEnumerable<string> disciplinas, bool mostrarSyBim)
        {
            var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in disciplinas ?? Enumerable.Empty<string>())
                if (AbasPorDisciplina.TryGetValue(NormalizarDisciplina(d), out var abas))
                    foreach (var a in abas) vistas.Add(a);
            if (mostrarSyBim) vistas.Add("BIM");
            return Disciplinas.Where(vistas.Contains).Select(AbaDa).ToList();
        }

        /// <summary>Verdadeiro se a pessoa vê a Sy-BIM só pela lista da equipe (sem precisar ligar).</summary>
        public static bool SyBimPelaEquipe(IEnumerable<string> disciplinas) =>
            AbasDaPessoa(disciplinas, false).Contains(AbaDa("BIM"));
    }
}
