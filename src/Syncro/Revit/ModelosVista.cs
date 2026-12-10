using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;

namespace Syncro.Revit
{
    /// <summary>Um modelo de vista (view template) na lista.</summary>
    public sealed class InfoModelo : Interface.ModeloNotificavel
    {
        private bool _marcado;
        private string _novoNome;

        /// <summary>Id do modelo.</summary>
        public long Id { get; set; }

        /// <summary>Nome atual.</summary>
        public string Nome { get; set; }

        /// <summary>Tipo de vista do modelo.</summary>
        public string Tipo { get; set; }

        /// <summary>Quantas vistas usam o modelo.</summary>
        public int Vistas { get; set; }

        /// <summary>Marcado.</summary>
        public bool Marcado { get => _marcado; set => Definir(ref _marcado, value); }

        /// <summary>Prévia do nome ao renomear.</summary>
        public string NovoNome { get => _novoNome; set => Definir(ref _novoNome, value); }

        /// <inheritdoc />
        public override string ToString() => $"{Nome} ({Tipo})";
    }

    /// <summary>Uma propriedade que pode ser transferida entre modelos.</summary>
    public sealed class PropriedadeModelo
    {
        /// <summary>Id do parâmetro (ou valor especial negativo).</summary>
        public long Id { get; set; }

        /// <summary>Nome mostrado.</summary>
        public string Nome { get; set; }

        /// <summary>Sobreposições de categorias (Visibilidade/Gráficos).</summary>
        public const long Categorias = -1_000_001;

        /// <summary>Filtros de vista e suas sobreposições.</summary>
        public const long Filtros = -1_000_002;
    }

    /// <summary>Uma planta na aba Faixa de vista.</summary>
    public sealed class InfoFaixa : Interface.ModeloNotificavel
    {
        private bool _marcada;
        private string _situacao = "";

        /// <summary>Id da vista.</summary>
        public long Id { get; set; }

        /// <summary>Nome.</summary>
        public string Nome { get; set; }

        /// <summary>Nível associado.</summary>
        public string Nivel { get; set; }

        /// <summary>Plano superior (nível + deslocamento em mm).</summary>
        public string Superior { get; set; }

        /// <summary>Plano de corte.</summary>
        public string Corte { get; set; }

        /// <summary>Plano inferior.</summary>
        public string Inferior { get; set; }

        /// <summary>Profundidade da vista.</summary>
        public string Profundidade { get; set; }

        /// <summary>A faixa é controlada pelo modelo de vista.</summary>
        public bool PeloModelo { get; set; }

        /// <summary>Marcada.</summary>
        public bool Marcada { get => _marcada; set => Definir(ref _marcada, value); }

        /// <summary>Resultado da última alteração.</summary>
        public string Situacao { get => _situacao; set => Definir(ref _situacao, value ?? ""); }
    }

    /// <summary>Modelos de vista, transferência de propriedades e faixa de vista em lote.</summary>
    public static class ModelosVista
    {
        // ------------------------------------------------------------------ modelos

        /// <summary>Modelos de vista com a quantidade de vistas que usam cada um.</summary>
        public static IList<InfoModelo> Listar(Document doc)
        {
            var vistas = new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>().ToList();
            var uso = vistas.Where(v => !v.IsTemplate && v.ViewTemplateId != ElementId.InvalidElementId)
                .GroupBy(v => IdsRevit.Valor(v.ViewTemplateId)).ToDictionary(g => g.Key, g => g.Count());
            return vistas.Where(v => v.IsTemplate)
                .Select(v => new InfoModelo
                {
                    Id = IdsRevit.Valor(v.Id),
                    Nome = v.Name,
                    Tipo = GestaoVistas.Rotulo(v.ViewType),
                    Vistas = uso.TryGetValue(IdsRevit.Valor(v.Id), out var n) ? n : 0,
                })
                .OrderBy(m => m.Tipo).ThenBy(m => m.Nome, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>Duplica modelos (o Revit dá o nome "Cópia"). Chamar dentro de Transaction.</summary>
        public static (int, List<string>) Duplicar(Document doc, IEnumerable<long> ids)
        {
            var ok = 0;
            var falhas = new List<string>();
            foreach (var id in ids)
            {
                if (!(doc.GetElement(IdsRevit.Criar(id)) is View v)) continue;
                try { v.Duplicate(ViewDuplicateOption.Duplicate); ok++; }
                catch (Exception ex) { falhas.Add($"{v.Name}: {ex.Message}"); }
            }
            return (ok, falhas);
        }

        // ------------------------------------------------------------------ transferir

        /// <summary>Propriedades do modelo que podem ser copiadas: parâmetros do modelo + categorias + filtros.</summary>
        public static IList<PropriedadeModelo> Propriedades(View modelo)
        {
            var lista = new List<PropriedadeModelo>
            {
                new PropriedadeModelo { Id = PropriedadeModelo.Categorias, Nome = "Visibilidade/Gráficos: categorias (visível e sobreposições)" },
                new PropriedadeModelo { Id = PropriedadeModelo.Filtros, Nome = "Visibilidade/Gráficos: filtros (visível e sobreposições)" },
            };
            foreach (var id in modelo.GetTemplateParameterIds())
            {
                var p = ParametroPorId(modelo, id);
                if (p == null) continue;
                lista.Add(new PropriedadeModelo { Id = IdsRevit.Valor(id), Nome = p.Definition.Name });
            }
            return lista.GroupBy(p => p.Nome).Select(g => g.First()).ToList();
        }

        /// <summary>Copia as propriedades escolhidas do modelo de origem para os destinos. Chamar dentro de Transaction.</summary>
        public static (int, List<string>) Transferir(Document doc, long origem, IEnumerable<long> destinos, IList<long> propriedades)
        {
            var fonte = (View)doc.GetElement(IdsRevit.Criar(origem));
            var ok = 0;
            var falhas = new List<string>();
            foreach (var idDestino in destinos)
            {
                if (idDestino == origem || !(doc.GetElement(IdsRevit.Criar(idDestino)) is View alvo)) continue;
                var erros = new List<string>();
                foreach (var prop in propriedades)
                {
                    try
                    {
                        if (prop == PropriedadeModelo.Categorias) CopiarCategorias(doc, fonte, alvo);
                        else if (prop == PropriedadeModelo.Filtros) CopiarFiltros(fonte, alvo);
                        else CopiarParametro(fonte, alvo, IdsRevit.Criar(prop), erros);
                    }
                    catch (Exception ex) { erros.Add(ex.Message); }
                }
                if (erros.Count == 0) ok++;
                else falhas.Add($"{alvo.Name}: {string.Join("; ", erros.Distinct().Take(5))}");
            }
            return (ok, falhas);
        }

        private static Parameter ParametroPorId(View v, ElementId id)
        {
            foreach (Parameter p in v.Parameters)
                if (p.Id == id) return p;
            return null;
        }

        private static void CopiarParametro(View fonte, View alvo, ElementId id, List<string> erros)
        {
            var de = ParametroPorId(fonte, id);
            var para = ParametroPorId(alvo, id);
            if (de == null || para == null) { erros.Add($"{de?.Definition.Name ?? "parâmetro"} não existe no destino"); return; }
            if (para.IsReadOnly) { erros.Add($"{para.Definition.Name} é somente leitura"); return; }
            switch (de.StorageType)
            {
                case StorageType.Integer: para.Set(de.AsInteger()); break;
                case StorageType.Double: para.Set(de.AsDouble()); break;
                case StorageType.String: para.Set(de.AsString() ?? ""); break;
                case StorageType.ElementId: para.Set(de.AsElementId()); break;
            }
        }

        private static void CopiarCategorias(Document doc, View fonte, View alvo)
        {
            foreach (Category c in doc.Settings.Categories)
            {
                CopiarCategoria(fonte, alvo, c);
                foreach (Category sub in c.SubCategories) CopiarCategoria(fonte, alvo, sub);
            }
        }

        private static void CopiarCategoria(View fonte, View alvo, Category c)
        {
            try
            {
                if (!fonte.CanCategoryBeHidden(c.Id) || !alvo.CanCategoryBeHidden(c.Id)) return;
                alvo.SetCategoryHidden(c.Id, fonte.GetCategoryHidden(c.Id));
                alvo.SetCategoryOverrides(c.Id, fonte.GetCategoryOverrides(c.Id));
            }
            catch { /* categoria não aplicável a este tipo de vista */ }
        }

        private static void CopiarFiltros(View fonte, View alvo)
        {
            foreach (var f in fonte.GetFilters())
            {
                if (!alvo.IsFilterApplied(f)) alvo.AddFilter(f);
                alvo.SetFilterOverrides(f, fonte.GetFilterOverrides(f));
                alvo.SetFilterVisibility(f, fonte.GetFilterVisibility(f));
            }
        }

        // ------------------------------------------------------------------ faixa de vista

        private static readonly (PlanViewPlane plano, string nome)[] Planos =
        {
            (PlanViewPlane.TopClipPlane, "Superior"),
            (PlanViewPlane.CutPlane, "Corte"),
            (PlanViewPlane.BottomClipPlane, "Inferior"),
            (PlanViewPlane.ViewDepthPlane, "Profundidade"),
        };

        /// <summary>Plantas (sem modelos) com a faixa de vista atual.</summary>
        public static IList<InfoFaixa> Plantas(Document doc)
        {
            return new FilteredElementCollector(doc).OfClass(typeof(ViewPlan)).Cast<ViewPlan>()
                .Where(v => !v.IsTemplate)
                .Select(v =>
                {
                    var faixa = v.GetViewRange();
                    string T(PlanViewPlane p) => Descrever(doc, faixa, p);
                    return new InfoFaixa
                    {
                        Id = IdsRevit.Valor(v.Id),
                        Nome = v.Name,
                        Nivel = v.GenLevel?.Name ?? "",
                        Superior = T(PlanViewPlane.TopClipPlane),
                        Corte = T(PlanViewPlane.CutPlane),
                        Inferior = T(PlanViewPlane.BottomClipPlane),
                        Profundidade = T(PlanViewPlane.ViewDepthPlane),
                        PeloModelo = ControladaPeloModelo(doc, v),
                    };
                })
                .OrderBy(v => v.Nivel).ThenBy(v => v.Nome, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>
        /// Muda o deslocamento (em mm) dos planos informados, mantendo os níveis. Plano com valor nulo não muda.
        /// O Revit recusa faixas inválidas (ex.: corte abaixo do inferior); a vista fica como estava e o motivo volta na lista.
        /// Chamar dentro de Transaction.
        /// </summary>
        public static (int, List<string>) AlterarFaixa(Document doc, IEnumerable<InfoFaixa> plantas, double? superior, double? corte, double? inferior, double? profundidade)
        {
            var ok = 0;
            var falhas = new List<string>();
            var novos = new[] { superior, corte, inferior, profundidade };
            foreach (var info in plantas)
            {
                if (!(doc.GetElement(IdsRevit.Criar(info.Id)) is ViewPlan v)) continue;
                if (ControladaPeloModelo(doc, v))
                {
                    info.Situacao = "Controlada pelo modelo de vista";
                    falhas.Add($"{v.Name}: faixa controlada pelo modelo de vista");
                    continue;
                }
                try
                {
                    var faixa = v.GetViewRange();
                    for (var i = 0; i < Planos.Length; i++)
                        if (novos[i].HasValue)
                            faixa.SetOffset(Planos[i].plano, UnitUtils.ConvertToInternalUnits(novos[i].Value, UnitTypeId.Millimeters));
                    v.SetViewRange(faixa);
                    info.Situacao = "Alterada";
                    ok++;
                }
                catch (Exception ex)
                {
                    info.Situacao = "Recusada: " + ex.Message;
                    falhas.Add($"{v.Name}: {ex.Message}");
                }
            }
            return (ok, falhas);
        }

        private static bool ControladaPeloModelo(Document doc, View v)
        {
            if (v.ViewTemplateId == ElementId.InvalidElementId) return false;
            if (!(doc.GetElement(v.ViewTemplateId) is View modelo)) return false;
            var faixaId = new ElementId(BuiltInParameter.PLAN_VIEW_RANGE);
            return modelo.GetTemplateParameterIds().Contains(faixaId) && !modelo.GetNonControlledTemplateParameterIds().Contains(faixaId);
        }

        private static string Descrever(Document doc, PlanViewRange faixa, PlanViewPlane plano)
        {
            var nivelId = faixa.GetLevelId(plano);
            string nivel;
            if (nivelId == PlanViewRange.Unlimited) return "Ilimitado";
            if (nivelId == PlanViewRange.LevelAbove) nivel = "Nível acima";
            else if (nivelId == PlanViewRange.LevelBelow) nivel = "Nível abaixo";
            else if (nivelId == PlanViewRange.Current) nivel = "Nível associado";
            else nivel = doc.GetElement(nivelId)?.Name ?? "?";
            var mm = UnitUtils.ConvertFromInternalUnits(faixa.GetOffset(plano), UnitTypeId.Millimeters);
            return $"{nivel} {(mm >= 0 ? "+" : "")}{mm.ToString("0", CultureInfo.GetCultureInfo("pt-BR"))}";
        }
    }
}
