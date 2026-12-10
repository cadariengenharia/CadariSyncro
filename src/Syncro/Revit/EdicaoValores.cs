using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Syncro.Revit
{
    /// <summary>De onde vêm os elementos.</summary>
    public enum EscopoElementos
    {
        /// <summary>Elementos selecionados no Revit.</summary>
        Selecao,
        /// <summary>Elementos visíveis na vista ativa.</summary>
        VistaAtiva,
        /// <summary>Projeto inteiro.</summary>
        Projeto,
    }

    /// <summary>Uma linha da edição: o elemento (ou tipo) que recebe o valor.</summary>
    public sealed class LinhaValor : Interface.ModeloNotificavel
    {
        private string _novo;

        /// <summary>Elemento que será alterado (instância ou tipo). Nulo no editor de família.</summary>
        public Element Alvo { get; set; }

        /// <summary>No editor de família: o tipo da família que recebe o valor.</summary>
        public FamilyType TipoFamilia { get; set; }

        /// <summary>Id do alvo.</summary>
        public long Id { get; set; }

        /// <summary>Categoria.</summary>
        public string Categoria { get; set; }

        /// <summary>Família e tipo.</summary>
        public string FamiliaTipo { get; set; }

        /// <summary>Valor atual.</summary>
        public string Atual { get; set; }

        /// <summary>Valor novo (pré-visualização).</summary>
        public string Novo { get => _novo; set => Definir(ref _novo, value); }

        /// <summary>Valores dos outros parâmetros do alvo, para campos {Parametro}.</summary>
        public Dictionary<string, string> Campos { get; set; }

        /// <summary>Instâncias ligadas à linha (o próprio elemento, ou todos os do tipo), para selecionar no Revit.</summary>
        public List<ElementId> Instancias { get; } = new List<ElementId>();

        /// <summary>Quantas instâncias a linha representa (tipo: quantos elementos usam o tipo).</summary>
        public int Quantidade => Instancias.Count;

        /// <summary>O valor muda.</summary>
        public bool Muda => Novo != null && Novo != Atual;
    }

    /// <summary>Coleta elementos e grava valores em lote.</summary>
    public static class EdicaoValores
    {
        /// <summary>Elementos do escopo (só instâncias com categoria).</summary>
        public static IList<Element> Elementos(UIDocument uidoc, EscopoElementos escopo)
        {
            var doc = uidoc.Document;
            IEnumerable<Element> fonte;
            switch (escopo)
            {
                case EscopoElementos.Selecao:
                    fonte = uidoc.Selection.GetElementIds().Select(doc.GetElement);
                    break;
                case EscopoElementos.VistaAtiva:
                    fonte = new FilteredElementCollector(doc, doc.ActiveView.Id).WhereElementIsNotElementType().ToElements();
                    break;
                default:
                    fonte = new FilteredElementCollector(doc).WhereElementIsNotElementType().ToElements()
                        .Where(e => e.Category != null && e.Category.CategoryType == CategoryType.Model);
                    break;
            }
            return fonte.Where(e => e != null && e.Category != null && !(e is ElementType)).ToList();
        }

        /// <summary>Monta as linhas para o parâmetro (instância ou tipo). Tipos aparecem uma vez só.</summary>
        public static IList<LinhaValor> Linhas(Document doc, IEnumerable<Element> elementos, InfoParametro parametro)
        {
            var linhas = new List<LinhaValor>();
            var porAlvo = new Dictionary<long, LinhaValor>();
            foreach (var e in elementos)
            {
                var alvo = parametro.DeTipo ? doc.GetElement(e.GetTypeId()) : e;
                if (alvo == null) continue;
                if (porAlvo.TryGetValue(IdsRevit.Valor(alvo.Id), out var existente))
                {
                    existente.Instancias.Add(e.Id);
                    continue;
                }
                var p = alvo.LookupParameter(parametro.Nome);
                if (p == null) continue;

                var linha = new LinhaValor
                {
                    Alvo = alvo,
                    Id = IdsRevit.Valor(alvo.Id),
                    Categoria = e.Category?.Name ?? "",
                    FamiliaTipo = NomeFamiliaTipo(doc, e),
                    Atual = LeitorParametros.Texto(p),
                    Campos = LeitorParametros.Valores(alvo),
                };
                linha.Instancias.Add(e.Id);
                porAlvo[linha.Id] = linha;
                linhas.Add(linha);
            }
            return linhas.OrderBy(l => l.Categoria).ThenBy(l => l.FamiliaTipo).ThenBy(l => l.Id).ToList();
        }

        /// <summary>Grava os valores novos. Chamar dentro de Transaction.</summary>
        /// <returns>(alterados, falhas com motivo)</returns>
        public static (int, List<string>) Aplicar(IEnumerable<LinhaValor> linhas, string parametro)
        {
            var ok = 0;
            var falhas = new List<string>();
            foreach (var l in linhas.Where(x => x.Muda))
            {
                var p = l.Alvo.LookupParameter(parametro);
                try
                {
                    if (LeitorParametros.Gravar(p, l.Novo)) ok++;
                    else falhas.Add($"{l.Id}: valor \"{l.Novo}\" não aceito" + (p != null && p.IsReadOnly ? " (somente leitura)" : ""));
                }
                catch (Exception ex) { falhas.Add($"{l.Id}: {ex.Message}"); }
            }
            return (ok, falhas);
        }

        // ------------------------------------------------------------------ editor de família

        /// <summary>
        /// Parâmetros da família aberta que aceitam valor por tipo: sem fórmula, não somente leitura
        /// e não de relatório (reporting, que é calculado pela geometria).
        /// </summary>
        public static IList<InfoParametro> ParametrosFamilia(Document doc)
        {
            var lista = new List<InfoParametro>();
            foreach (FamilyParameter p in doc.FamilyManager.Parameters)
            {
                if (p.IsReadOnly || p.IsDeterminedByFormula || p.IsReporting) continue;
                lista.Add(new InfoParametro { Nome = p.Definition.Name, DeTipo = !p.IsInstance });
            }
            return lista.OrderBy(p => p.DeTipo).ThenBy(p => p.Nome, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>Uma linha por tipo da família, com o valor do parâmetro naquele tipo.</summary>
        public static IList<LinhaValor> LinhasFamilia(Document doc, InfoParametro parametro)
        {
            var fm = doc.FamilyManager;
            var fp = fm.get_Parameter(parametro.Nome);
            var linhas = new List<LinhaValor>();
            if (fp == null) return linhas;
            var categoria = doc.OwnerFamily?.FamilyCategory?.Name ?? "Família";
            var todos = fm.Parameters.Cast<FamilyParameter>().ToList();
            var n = 0;
            foreach (FamilyType tipo in fm.Types)
            {
                n++;
                var campos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var outro in todos)
                {
                    var nome = outro.Definition?.Name;
                    if (!string.IsNullOrEmpty(nome) && !campos.ContainsKey(nome)) campos[nome] = TextoFamilia(tipo, outro);
                }
                linhas.Add(new LinhaValor
                {
                    TipoFamilia = tipo,
                    Id = n,
                    Categoria = categoria,
                    FamiliaTipo = string.IsNullOrEmpty(tipo.Name) ? "(sem nome)" : tipo.Name,
                    Atual = TextoFamilia(tipo, fp),
                    Campos = campos,
                });
            }
            return linhas.OrderBy(l => l.FamiliaTipo, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>Valor do parâmetro num tipo da família, como a pessoa vê no Revit.</summary>
        public static string TextoFamilia(FamilyType tipo, FamilyParameter p)
        {
            if (tipo == null || p == null || !tipo.HasValue(p)) return "";
            try
            {
                switch (p.StorageType)
                {
                    case StorageType.String: return tipo.AsString(p) ?? "";
                    case StorageType.ElementId:
                        var vs = tipo.AsValueString(p);
                        if (!string.IsNullOrEmpty(vs)) return vs;
                        var id = tipo.AsElementId(p);
                        return id == null || id == ElementId.InvalidElementId ? "" : IdsRevit.Valor(id).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    default: return tipo.AsValueString(p) ?? "";
                }
            }
            catch { return ""; }
        }

        /// <summary>
        /// Grava os valores novos em cada tipo da família: torna o tipo atual (CurrentType) e grava pelo
        /// FamilyManager, um tipo por transação (erro num tipo desfaz só aquele tipo). Tudo vira um Desfazer só.
        /// O tipo que estava ativo volta a ser o atual no fim. Não chamar com transação aberta.
        /// </summary>
        /// <returns>(alterados, falhas com motivo)</returns>
        public static (int, List<string>) AplicarFamilia(Document doc, IEnumerable<LinhaValor> linhas, string parametro, string nomeDesfazer)
        {
            var fm = doc.FamilyManager;
            var ok = 0;
            var falhas = new List<string>();
            var original = fm.CurrentType;
            using (var grupo = new GrupoTransacaoSyncro(doc, nomeDesfazer))
            {
                foreach (var l in linhas.Where(x => x.Muda && x.TipoFamilia != null))
                {
                    string motivo = null;
                    var gravou = grupo.Item("Syncro: " + l.FamiliaTipo, () =>
                    {
                        var fp = fm.get_Parameter(parametro);
                        if (fp == null) { motivo = "parâmetro não existe mais"; return false; }
                        if (!string.IsNullOrEmpty(fp.Formula)) { motivo = "valor definido por fórmula"; return false; }
                        fm.CurrentType = l.TipoFamilia;
                        if (!GravarFamilia(doc, fm, fp, l.Novo)) { motivo = $"valor \"{l.Novo}\" não aceito"; return false; }
                        return true;
                    }, out var erro);
                    if (gravou) ok++;
                    else falhas.Add($"{l.FamiliaTipo}: {motivo ?? erro}");
                }
                if (original != null && ok > 0)
                    grupo.Item("Syncro: Tipo atual", () => { fm.CurrentType = original; }, out _);
                grupo.Assimilar();
            }
            return (ok, falhas);
        }

        /// <summary>Grava o texto no parâmetro da família para o tipo atual, convertendo conforme o tipo de dado.</summary>
        internal static bool GravarFamilia(Document doc, FamilyManager fm, FamilyParameter p, string valor)
        {
            valor = valor ?? "";
            var limpo = valor.Trim();
            switch (p.StorageType)
            {
                case StorageType.String:
                    fm.Set(p, valor);
                    return true;
                case StorageType.Integer:
                    if (EhSimNaoFamilia(p))
                    {
                        var v = limpo.ToLowerInvariant();
                        if (v == "sim" || v == "yes" || v == "1" || v == "verdadeiro" || v == "true") { fm.Set(p, 1); return true; }
                        if (v == "não" || v == "nao" || v == "no" || v == "0" || v == "falso" || v == "false" || v == "") { fm.Set(p, 0); return true; }
                        return false;
                    }
                    if (limpo.Length == 0) return false;
                    if (int.TryParse(limpo, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var i)) { fm.Set(p, i); return true; }
                    return TentarValueStringFamilia(fm, p, limpo);
                case StorageType.Double:
                    if (limpo.Length == 0) return false;
                    return TentarValueStringFamilia(fm, p, limpo) || TentarValueStringFamilia(fm, p, limpo.Replace(',', '.'))
                        || TentarValueStringFamilia(fm, p, limpo.Replace('.', ','));
                case StorageType.ElementId:
                    if (limpo.Length == 0) { fm.Set(p, ElementId.InvalidElementId); return true; }
                    var material = new FilteredElementCollector(doc).OfClass(typeof(Material)).ToElements()
                        .FirstOrDefault(m => string.Equals(m.Name, limpo, StringComparison.CurrentCultureIgnoreCase));
                    if (material == null) return false;
                    fm.Set(p, material.Id);
                    return true;
                default:
                    return false;
            }
        }

        private static bool TentarValueStringFamilia(FamilyManager fm, FamilyParameter p, string valor)
        {
            try { fm.SetValueString(p, valor); return true; }
            catch { return false; }
        }

        private static bool EhSimNaoFamilia(FamilyParameter p)
        {
            try { return p.Definition.GetDataType() == SpecTypeId.Boolean.YesNo; }
            catch { return false; }
        }

        /// <summary>"Família: Tipo" do elemento.</summary>
        public static string NomeFamiliaTipo(Document doc, Element e)
        {
            var tipo = doc.GetElement(e.GetTypeId()) as ElementType;
            if (tipo == null) return e.Name ?? "";
            return string.IsNullOrEmpty(tipo.FamilyName) ? tipo.Name : $"{tipo.FamilyName}: {tipo.Name}";
        }
    }
}
