using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace Syncro.Revit
{
    /// <summary>Uma opção de lista (tipo de dado ou grupo): rótulo do Revit e identificador (ForgeTypeId.TypeId).</summary>
    public sealed class OpcaoParametro
    {
        /// <summary>Rótulo no idioma do Revit.</summary>
        public string Rotulo { get; set; }

        /// <summary>ForgeTypeId.TypeId ("" = grupo Outros).</summary>
        public string Id { get; set; }

        /// <summary>Disciplina (só tipos de dado).</summary>
        public string Disciplina { get; set; }

        /// <inheritdoc />
        public override string ToString() => Rotulo;
    }

    /// <summary>
    /// Listas de disciplinas, tipos de dado e grupos ("Agrupar sob") lidas da própria API do Revit, no idioma
    /// do Revit. Os modelos guardam só o identificador em texto (ForgeTypeId.TypeId) e convertem para o tipo da
    /// API na hora de gravar. Carregar uma vez dentro do contexto da API (<see cref="Garantir"/>).
    /// </summary>
    public static class CatalogoParametros
    {
        private static List<string> _disciplinas;
        private static Dictionary<string, List<OpcaoParametro>> _tiposPorDisciplina;
        private static Dictionary<string, OpcaoParametro> _tiposPorId;
        private static List<OpcaoParametro> _grupos;

        /// <summary>Rótulo do grupo "Outros" (ForgeTypeId vazio).</summary>
        public const string RotuloOutros = "Outros";

        /// <summary>Disciplinas, "Comum" primeiro.</summary>
        public static IList<string> Disciplinas { get { Garantir(); return _disciplinas; } }

        /// <summary>Grupos de parâmetros (Agrupar sob), em ordem alfabética, com "Outros".</summary>
        public static IList<OpcaoParametro> Grupos { get { Garantir(); return _grupos; } }

        /// <summary>Rótulos dos grupos.</summary>
        public static IList<string> RotulosGrupos => Grupos.Select(g => g.Rotulo).ToList();

        /// <summary>Disciplina "Comum" (texto, inteiro, sim/não...).</summary>
        public static string DisciplinaComum => Disciplinas.FirstOrDefault() ?? "Comum";

        /// <summary>Tipos de dado de uma disciplina.</summary>
        public static IList<string> Tipos(string disciplina)
        {
            Garantir();
            return disciplina != null && _tiposPorDisciplina.TryGetValue(disciplina, out var l)
                ? l.Select(t => t.Rotulo).ToList()
                : new List<string>();
        }

        /// <summary>Tipo de dado pelo rótulo dentro da disciplina (ou em qualquer uma).</summary>
        public static OpcaoParametro TipoPorRotulo(string disciplina, string rotulo)
        {
            Garantir();
            if (disciplina != null && _tiposPorDisciplina.TryGetValue(disciplina, out var l))
            {
                var t = l.FirstOrDefault(x => string.Equals(x.Rotulo, rotulo, StringComparison.CurrentCultureIgnoreCase));
                if (t != null) return t;
            }
            return _tiposPorId.Values.FirstOrDefault(x => string.Equals(x.Rotulo, rotulo, StringComparison.CurrentCultureIgnoreCase));
        }

        /// <summary>Tipo de dado pelo identificador; nulo se não estiver na lista.</summary>
        public static OpcaoParametro TipoPorId(string id)
        {
            Garantir();
            return id != null && _tiposPorId.TryGetValue(id, out var t) ? t : null;
        }

        /// <summary>Grupo pelo rótulo; "Outros" se não reconhecer.</summary>
        public static OpcaoParametro GrupoPorRotulo(string rotulo) =>
            Grupos.FirstOrDefault(g => string.Equals(g.Rotulo, (rotulo ?? "").Trim(), StringComparison.CurrentCultureIgnoreCase))
            ?? Grupos.First(g => g.Id.Length == 0);

        /// <summary>Rótulo do grupo pelo identificador.</summary>
        public static string RotuloGrupo(string id)
        {
            if (string.IsNullOrEmpty(id)) return RotuloOutros;
            return Grupos.FirstOrDefault(g => g.Id == id)?.Rotulo ?? ParametrosProjeto.RotuloGrupo(new ForgeTypeId(id));
        }

        /// <summary>Identificador do grupo de uma definição, sem quebrar com grupo antigo desconhecido ("" = Outros).</summary>
        public static string IdGrupo(Definition d) => ParametrosProjeto.GrupoSeguro(d)?.TypeId ?? "";

        /// <summary>Converte o identificador do grupo para a API ("" = Outros).</summary>
        public static ForgeTypeId Grupo(string id) => new ForgeTypeId(id ?? "");

        /// <summary>Rótulo e disciplina de um tipo de dado (também os que não estão na lista).</summary>
        public static (string rotulo, string disciplina) Descrever(ForgeTypeId tipo)
        {
            if (tipo == null || string.IsNullOrEmpty(tipo.TypeId)) return ("", DisciplinaComum);
            var conhecido = TipoPorId(tipo.TypeId);
            if (conhecido != null) return (conhecido.Rotulo, conhecido.Disciplina);
            string rotulo;
            try { rotulo = LabelUtils.GetLabelForSpec(tipo); }
            catch { rotulo = tipo.TypeId; }
            return (rotulo, DisciplinaComum);
        }

        /// <summary>Monta as listas (uma vez por sessão do Revit).</summary>
        public static void Garantir()
        {
            if (_disciplinas != null) return;
            var porDisciplina = new Dictionary<string, List<OpcaoParametro>>(StringComparer.CurrentCultureIgnoreCase);
            var porId = new Dictionary<string, OpcaoParametro>();
            string comum;
            try { comum = LabelUtils.GetLabelForDiscipline(DisciplineTypeId.Common); }
            catch { comum = "Comum"; }

            void Somar(ForgeTypeId spec, string disciplina)
            {
                if (spec == null || string.IsNullOrEmpty(spec.TypeId) || porId.ContainsKey(spec.TypeId)) return;
                string rotulo;
                try { rotulo = LabelUtils.GetLabelForSpec(spec); }
                catch { return; }
                var op = new OpcaoParametro { Rotulo = rotulo, Id = spec.TypeId, Disciplina = disciplina };
                porId[spec.TypeId] = op;
                if (!porDisciplina.TryGetValue(disciplina, out var lista)) porDisciplina[disciplina] = lista = new List<OpcaoParametro>();
                lista.Add(op);
            }

            // Tipos sem unidade ficam em Comum.
            foreach (var spec in new[]
                     {
                         SpecTypeId.String.Text, SpecTypeId.String.MultilineText, SpecTypeId.Int.Integer, SpecTypeId.Boolean.YesNo,
                         SpecTypeId.String.Url, SpecTypeId.Reference.Material, SpecTypeId.Reference.Image,
                     })
                Somar(spec, comum);

            foreach (var spec in UnitUtils.GetAllMeasurableSpecs())
            {
                string disciplina;
                try { disciplina = LabelUtils.GetLabelForDiscipline(UnitUtils.GetDiscipline(spec)); }
                catch { disciplina = comum; }
                Somar(spec, disciplina);
            }

            foreach (var l in porDisciplina.Values) l.Sort((a, b) => string.Compare(a.Rotulo, b.Rotulo, StringComparison.CurrentCulture));
            _tiposPorDisciplina = porDisciplina;
            _tiposPorId = porId;
            _disciplinas = new[] { comum }.Concat(porDisciplina.Keys.Where(k => k != comum).OrderBy(k => k, StringComparer.CurrentCulture)).ToList();

            var grupos = new List<OpcaoParametro>();
            foreach (var g in ParameterUtils.GetAllBuiltInGroups())
            {
                try { grupos.Add(new OpcaoParametro { Rotulo = LabelUtils.GetLabelForGroup(g), Id = g.TypeId }); }
                catch { /* grupo sem rótulo */ }
            }
            grupos.Add(new OpcaoParametro { Rotulo = RotuloOutros, Id = "" });
            grupos = grupos.Where(g => !string.IsNullOrEmpty(g.Rotulo)).GroupBy(g => g.Rotulo).Select(g => g.First())
                .OrderBy(g => g.Rotulo, StringComparer.CurrentCulture).ToList();
            _grupos = grupos;
        }
    }
}
