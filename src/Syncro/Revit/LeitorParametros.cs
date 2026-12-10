using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;

namespace Syncro.Revit
{
    /// <summary>Leitura e escrita de valores de parâmetro como texto, nas duas versões da API.</summary>
    public static class LeitorParametros
    {
        /// <summary>Valor como a pessoa vê no Revit (com unidade, quando houver).</summary>
        public static string Texto(Parameter p)
        {
            if (p == null || !p.HasValue) return "";
            switch (p.StorageType)
            {
                case StorageType.String: return p.AsString() ?? "";
                case StorageType.ElementId:
                    var vs = p.AsValueString();
                    return string.IsNullOrEmpty(vs) ? IdsRevit.Valor(p.AsElementId()).ToString(CultureInfo.InvariantCulture) : vs;
                default: return p.AsValueString() ?? "";
            }
        }

        /// <summary>Todos os parâmetros de um elemento (instância), por nome, sem repetir.</summary>
        public static Dictionary<string, string> Valores(Element e)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Parameter p in e.Parameters)
            {
                var nome = p.Definition?.Name;
                if (!string.IsNullOrEmpty(nome) && !d.ContainsKey(nome)) d[nome] = Texto(p);
            }
            return d;
        }

        /// <summary>Parâmetro pelo nome (instância primeiro, depois o tipo, se pedido).</summary>
        public static Parameter Buscar(Element e, string nome, bool incluirTipo = false)
        {
            var p = e.LookupParameter(nome);
            if (p != null || !incluirTipo) return p;
            var tipoId = e.GetTypeId();
            if (tipoId == null || tipoId == ElementId.InvalidElementId) return null;
            return e.Document.GetElement(tipoId)?.LookupParameter(nome);
        }

        /// <summary>
        /// Grava um texto no parâmetro, convertendo conforme o tipo. Números aceitam vírgula ou ponto
        /// e são interpretados nas unidades do projeto (SetValueString).
        /// </summary>
        /// <returns>Falso se o parâmetro é somente leitura ou o valor não pôde ser convertido.</returns>
        public static bool Gravar(Parameter p, string valor)
        {
            if (p == null || p.IsReadOnly) return false;
            valor = valor ?? "";
            if (Texto(p) == valor) return true; // nada a fazer
            if (valor.Trim().Length == 0 && p.StorageType != StorageType.String) return Limpar(p);

            switch (p.StorageType)
            {
                case StorageType.String:
                    return p.Set(valor);
                case StorageType.Integer:
                    if (EhSubprojeto(p)) return GravarSubprojeto(p, valor);
                    if (EhSimNao(p))
                    {
                        var v = valor.Trim().ToLowerInvariant();
                        if (v == "sim" || v == "yes" || v == "1" || v == "verdadeiro" || v == "true") return p.Set(1);
                        if (v == "não" || v == "nao" || v == "no" || v == "0" || v == "falso" || v == "false" || v == "") return p.Set(0);
                        return false;
                    }
                    if (int.TryParse(valor.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)) return p.Set(i);
                    return TentarValueString(p, valor);
                case StorageType.Double:
                    if (valor.Trim().Length == 0) return false;
                    return TentarValueString(p, valor) || TentarValueString(p, valor.Replace(',', '.')) || TentarValueString(p, valor.Replace('.', ','));
                case StorageType.ElementId:
                    return GravarReferencia(p, valor);
                default:
                    return false;
            }
        }

        /// <summary>
        /// Deixa o parâmetro sem valor. Texto vira vazio; número e Sim/Não usam ClearValue
        /// (só parâmetros compartilhados/de projeto aceitam ficar sem valor).
        /// </summary>
        public static bool Limpar(Parameter p)
        {
            if (p == null || p.IsReadOnly) return false;
            if (!p.HasValue) return true;
            if (p.StorageType == StorageType.String) return p.Set("");
            try
            {
                p.ClearValue();
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Nomes aceitos por um parâmetro de referência (níveis, fases, materiais ou subprojetos),
        /// para listas suspensas. Nulo quando o parâmetro não é desse tipo.
        /// </summary>
        public static IList<string> OpcoesReferencia(Parameter p)
        {
            if (p == null) return null;
            var doc = p.Element.Document;
            if (EhSubprojeto(p))
                return doc.IsWorkshared ? Subprojetos(doc).Select(w => w.Name).OrderBy(n => n).ToList() : null;
            if (p.StorageType != StorageType.ElementId) return null;
            var classe = ClasseReferencia(p);
            if (classe == null) return null;
            var nomes = new FilteredElementCollector(doc).OfClass(classe).ToElements()
                .Where(e => !(e is View v && v.IsTemplate)).Select(e => e.Name).Distinct().ToList();
            if (classe != typeof(Phase)) nomes.Sort(StringComparer.CurrentCulture);
            return nomes;
        }

        private static bool GravarReferencia(Parameter p, string nome)
        {
            var doc = p.Element.Document;
            nome = (nome ?? "").Trim();
            if (nome.Length == 0)
            {
                try { return p.Set(ElementId.InvalidElementId); }
                catch { return false; }
            }
            var classe = ClasseReferencia(p);
            if (classe == null) return false;
            var alvo = new FilteredElementCollector(doc).OfClass(classe).ToElements()
                .FirstOrDefault(e => string.Equals(e.Name, nome, StringComparison.CurrentCultureIgnoreCase));
            if (alvo == null) return false;
            try { return p.Set(alvo.Id); }
            catch { return false; }
        }

        /// <summary>Classe dos elementos referenciados: pelo valor atual ou pelo tipo do parâmetro.</summary>
        private static Type ClasseReferencia(Parameter p)
        {
            var bip = (p.Definition as InternalDefinition)?.BuiltInParameter ?? BuiltInParameter.INVALID;
            if (bip == BuiltInParameter.PHASE_CREATED || bip == BuiltInParameter.PHASE_DEMOLISHED) return typeof(Phase);
            var atual = p.Element.Document.GetElement(p.AsElementId());
            if (atual is Level) return typeof(Level);
            if (atual is Phase) return typeof(Phase);
            if (atual is Material) return typeof(Material);
            try { if (p.Definition.GetDataType() == SpecTypeId.Reference.Material) return typeof(Material); } catch { }
            return null;
        }

        private static bool EhSubprojeto(Parameter p) =>
            (p.Definition as InternalDefinition)?.BuiltInParameter == BuiltInParameter.ELEM_PARTITION_PARAM;

        private static IList<Workset> Subprojetos(Document doc) =>
            new FilteredWorksetCollector(doc).OfKind(WorksetKind.UserWorkset).ToWorksets();

        private static bool GravarSubprojeto(Parameter p, string nome)
        {
            var doc = p.Element.Document;
            if (!doc.IsWorkshared) return false;
            var ws = Subprojetos(doc).FirstOrDefault(w => string.Equals(w.Name, (nome ?? "").Trim(), StringComparison.CurrentCultureIgnoreCase));
            if (ws == null) return false;
            try { return p.Set(ws.Id.IntegerValue); }
            catch { return false; }
        }

        private static bool TentarValueString(Parameter p, string valor)
        {
            try { return p.SetValueString(valor.Trim()); }
            catch { return false; }
        }

        private static bool EhSimNao(Parameter p)
        {
#if REVIT2025_OR_GREATER
            return p.Definition.GetDataType() == SpecTypeId.Boolean.YesNo;
#else
            try { return p.Definition.GetDataType() == SpecTypeId.Boolean.YesNo; }
            catch { return false; }
#endif
        }
    }
}
