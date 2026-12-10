using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace Syncro.Revit
{
    /// <summary>Dados de uma vista para a lista de Gerenciar vistas.</summary>
    public sealed class InfoVista : Interface.ModeloNotificavel
    {
        private bool _marcada;
        private string _novoNome;

        /// <summary>Id da vista.</summary>
        public long Id { get; set; }

        /// <summary>Nome atual.</summary>
        public string Nome { get; set; }

        /// <summary>Tipo de vista (rótulo em português).</summary>
        public string Tipo { get; set; }

        /// <summary>Escala (1:N) ou vazio.</summary>
        public string Escala { get; set; }

        /// <summary>Nome do modelo de vista aplicado.</summary>
        public string Modelo { get; set; }

        /// <summary>Folhas onde a vista está (números).</summary>
        public string Folha { get; set; }

        /// <summary>Parâmetros da vista (para campos {Parametro} ao renomear).</summary>
        public Dictionary<string, string> Campos { get; set; }

        /// <summary>Marcada.</summary>
        public bool Marcada { get => _marcada; set => Definir(ref _marcada, value); }

        /// <summary>Nome depois da regra de renomear (prévia).</summary>
        public string NovoNome { get => _novoNome; set => Definir(ref _novoNome, value); }
    }

    /// <summary>Consultas e operações em lote sobre vistas.</summary>
    public static class GestaoVistas
    {
        private static readonly Dictionary<ViewType, string> Rotulos = new Dictionary<ViewType, string>
        {
            [ViewType.FloorPlan] = "Planta de piso",
            [ViewType.CeilingPlan] = "Planta de forro",
            [ViewType.EngineeringPlan] = "Planta estrutural",
            [ViewType.AreaPlan] = "Planta de área",
            [ViewType.Elevation] = "Elevação",
            [ViewType.Section] = "Corte",
            [ViewType.Detail] = "Detalhe",
            [ViewType.ThreeD] = "3D",
            [ViewType.DraftingView] = "Desenho",
            [ViewType.Legend] = "Legenda",
            [ViewType.Schedule] = "Tabela",
            [ViewType.PanelSchedule] = "Quadro de painel",
            [ViewType.Rendering] = "Renderização",
            [ViewType.Walkthrough] = "Percurso",
        };

        /// <summary>Rótulo do tipo de vista.</summary>
        public static string Rotulo(ViewType t) => Rotulos.TryGetValue(t, out var r) ? r : t.ToString();

        /// <summary>Vistas do projeto (sem modelos de vista, folhas e navegadores).</summary>
        public static IList<InfoVista> Listar(Document doc)
        {
            var folhasPorVista = new Dictionary<long, List<string>>();
            void Anotar(ElementId vista, ElementId folha)
            {
                if (!(doc.GetElement(folha) is ViewSheet s)) return;
                var k = IdsRevit.Valor(vista);
                if (!folhasPorVista.TryGetValue(k, out var l)) folhasPorVista[k] = l = new List<string>();
                if (!l.Contains(s.SheetNumber)) l.Add(s.SheetNumber);
            }
            foreach (Viewport vp in new FilteredElementCollector(doc).OfClass(typeof(Viewport))) Anotar(vp.ViewId, vp.SheetId);
            foreach (ScheduleSheetInstance si in new FilteredElementCollector(doc).OfClass(typeof(ScheduleSheetInstance)))
                if (!si.IsTitleblockRevisionSchedule) Anotar(si.ScheduleId, si.OwnerViewId);

            return new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>()
                .Where(Listavel)
                .Select(v => new InfoVista
                {
                    Id = IdsRevit.Valor(v.Id),
                    Nome = v.Name,
                    Tipo = Rotulo(v.ViewType),
                    Escala = TemEscala(v) ? "1:" + v.Scale : "",
                    Modelo = v.ViewTemplateId != ElementId.InvalidElementId ? doc.GetElement(v.ViewTemplateId)?.Name ?? "" : "",
                    Folha = folhasPorVista.TryGetValue(IdsRevit.Valor(v.Id), out var f) ? string.Join(", ", f) : "",
                    Campos = LeitorParametros.Valores(v),
                })
                .OrderBy(v => v.Tipo).ThenBy(v => v.Nome, StringComparer.CurrentCulture)
                .ToList();
        }

        /// <summary>Modelos de vista do projeto.</summary>
        public static IList<View> Modelos(Document doc) =>
            new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>().Where(v => v.IsTemplate)
                .OrderBy(v => v.Name, StringComparer.CurrentCulture).ToList();

        /// <summary>Renomeia (id -> nome novo). Chamar dentro de Transaction.</summary>
        public static (int, List<string>) Renomear(Document doc, IDictionary<long, string> nomes)
        {
            var ok = 0;
            var falhas = new List<string>();
            foreach (var kv in nomes)
            {
                var v = doc.GetElement(IdsRevit.Criar(kv.Key)) as View;
                if (v == null || v.Name == kv.Value) continue;
                try { v.Name = kv.Value; ok++; }
                catch (Exception ex) { falhas.Add($"{v.Name} → {kv.Value}: {ex.Message}"); }
            }
            return (ok, falhas);
        }

        /// <summary>Aplica o modelo de vista. Chamar dentro de Transaction.</summary>
        public static (int, List<string>) AplicarModelo(Document doc, IEnumerable<long> ids, ElementId modelo)
        {
            var ok = 0;
            var falhas = new List<string>();
            foreach (var id in ids)
            {
                var v = doc.GetElement(IdsRevit.Criar(id)) as View;
                if (v == null) continue;
                if (modelo != ElementId.InvalidElementId && !v.IsValidViewTemplate(modelo))
                {
                    falhas.Add($"{v.Name}: modelo não serve para este tipo de vista");
                    continue;
                }
                try { v.ViewTemplateId = modelo; ok++; }
                catch (Exception ex) { falhas.Add($"{v.Name}: {ex.Message}"); }
            }
            return (ok, falhas);
        }

        /// <summary>Duplica as vistas. Chamar dentro de Transaction.</summary>
        public static (int, List<string>) Duplicar(Document doc, IEnumerable<long> ids, ViewDuplicateOption opcao, int copias)
        {
            var ok = 0;
            var falhas = new List<string>();
            foreach (var id in ids)
            {
                var v = doc.GetElement(IdsRevit.Criar(id)) as View;
                if (v == null) continue;
                if (!v.CanViewBeDuplicated(opcao))
                {
                    falhas.Add($"{v.Name}: não pode ser duplicada desse jeito");
                    continue;
                }
                for (var i = 0; i < copias; i++)
                {
                    try { v.Duplicate(opcao); ok++; }
                    catch (Exception ex) { falhas.Add($"{v.Name}: {ex.Message}"); break; }
                }
            }
            return (ok, falhas);
        }

        /// <summary>Exclui as vistas (menos a ativa). Chamar dentro de Transaction.</summary>
        public static (int, List<string>) Excluir(Document doc, IEnumerable<long> ids, ElementId vistaAtiva)
        {
            var ok = 0;
            var falhas = new List<string>();
            foreach (var id in ids)
            {
                var eid = IdsRevit.Criar(id);
                if (eid == vistaAtiva)
                {
                    falhas.Add("A vista ativa não pode ser excluída.");
                    continue;
                }
                try { doc.Delete(eid); ok++; }
                catch (Exception ex) { falhas.Add($"{doc.GetElement(eid)?.Name ?? id.ToString()}: {ex.Message}"); }
            }
            return (ok, falhas);
        }

        private static bool Listavel(View v)
        {
            if (v.IsTemplate || v is ViewSheet) return false;
            switch (v.ViewType)
            {
                case ViewType.ProjectBrowser:
                case ViewType.SystemBrowser:
                case ViewType.Internal:
                case ViewType.Undefined:
                case ViewType.DrawingSheet:
                case ViewType.Report:
                case ViewType.CostReport:
                case ViewType.LoadsReport:
                case ViewType.PresureLossReport:
                case ViewType.ColumnSchedule:
                    return false;
                default:
                    return !(v is ViewSchedule s) || !s.IsTitleblockRevisionSchedule;
            }
        }

        private static bool TemEscala(View v) =>
            v.ViewType != ViewType.Schedule && v.ViewType != ViewType.PanelSchedule && v.ViewType != ViewType.ThreeD;
    }
}
