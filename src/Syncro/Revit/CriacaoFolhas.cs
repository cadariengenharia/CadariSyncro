using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace Syncro.Revit
{
    /// <summary>Uma folha a criar.</summary>
    public sealed class LinhaFolhaNova : Interface.ModeloNotificavel
    {
        private string _numero = "";
        private string _nome = "";
        private string _situacao = "";

        /// <summary>Número da folha.</summary>
        public string Numero { get => _numero; set => Definir(ref _numero, value ?? ""); }

        /// <summary>Nome da folha.</summary>
        public string Nome { get => _nome; set => Definir(ref _nome, value ?? ""); }

        /// <summary>Outros parâmetros (vindos da planilha), nome -> valor.</summary>
        public Dictionary<string, string> Parametros { get; set; } = new Dictionary<string, string>();

        /// <summary>Aviso da linha (ex.: número repetido).</summary>
        public string Situacao { get => _situacao; set => Definir(ref _situacao, value ?? ""); }
    }

    /// <summary>Folha existente na lista de duplicar.</summary>
    public sealed class InfoFolha : Interface.ModeloNotificavel
    {
        private bool _marcada;

        /// <summary>Id.</summary>
        public long Id { get; set; }

        /// <summary>Número.</summary>
        public string Numero { get; set; }

        /// <summary>Nome.</summary>
        public string Nome { get; set; }

        /// <summary>Marcada.</summary>
        public bool Marcada { get => _marcada; set => Definir(ref _marcada, value); }
    }

    /// <summary>Criação de folhas em lote e duplicação de folhas com as vistas.</summary>
    public static class CriacaoFolhas
    {
        /// <summary>Tipos de carimbo carregados no projeto.</summary>
        public static IList<FamilySymbol> Carimbos(Document doc) =>
            new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_TitleBlocks).OfClass(typeof(FamilySymbol))
                .Cast<FamilySymbol>().OrderBy(s => s.FamilyName).ThenBy(s => s.Name).ToList();

        /// <summary>Folhas existentes.</summary>
        public static IList<InfoFolha> Folhas(Document doc) =>
            new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Where(s => !s.IsTemplate)
                .Select(s => new InfoFolha { Id = IdsRevit.Valor(s.Id), Numero = s.SheetNumber, Nome = s.Name })
                .OrderBy(s => s.Numero, Comparer<string>.Create(Nucleo.OrdemNatural.Comparar)).ToList();

        /// <summary>Números de folha já usados.</summary>
        public static HashSet<string> NumerosExistentes(Document doc) =>
            new HashSet<string>(new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Select(s => s.SheetNumber),
                StringComparer.OrdinalIgnoreCase);

        /// <summary>Cria as folhas. Chamar dentro de Transaction.</summary>
        public static (int, List<string>) Criar(Document doc, IEnumerable<LinhaFolhaNova> linhas, ElementId carimbo, bool marcador)
        {
            var ok = 0;
            var falhas = new List<string>();
            foreach (var l in linhas)
            {
                try
                {
                    var folha = marcador ? ViewSheet.CreatePlaceholder(doc) : ViewSheet.Create(doc, carimbo ?? ElementId.InvalidElementId);
                    folha.SheetNumber = l.Numero.Trim();
                    if (l.Nome.Trim().Length > 0) folha.Name = l.Nome.Trim();
                    foreach (var p in l.Parametros)
                    {
                        var par = folha.LookupParameter(p.Key);
                        if (par != null && !par.IsReadOnly && !LeitorParametros.Gravar(par, p.Value))
                            falhas.Add($"{l.Numero}: valor \"{p.Value}\" não aceito em {p.Key}");
                    }
                    ok++;
                }
                catch (Exception ex) { falhas.Add($"{l.Numero}: {ex.Message}"); }
            }
            return (ok, falhas);
        }

        /// <summary>
        /// Duplica folhas: mesmo carimbo, nome e parâmetros; vistas duplicadas com detalhamento e colocadas
        /// no mesmo lugar (legendas e tabelas são reaproveitadas). Chamar dentro de Transaction.
        /// </summary>
        public static (int, List<string>) Duplicar(Document doc, IEnumerable<long> folhas, int copias, string sufixo, bool comVistas, bool copiarParametros)
        {
            var ok = 0;
            var falhas = new List<string>();
            var usados = NumerosExistentes(doc);

            foreach (var id in folhas)
            {
                if (!(doc.GetElement(IdsRevit.Criar(id)) is ViewSheet origem)) continue;
                var carimbo = new FilteredElementCollector(doc, origem.Id).OfCategory(BuiltInCategory.OST_TitleBlocks)
                    .WhereElementIsNotElementType().FirstOrDefault();

                for (var i = 1; i <= copias; i++)
                {
                    try
                    {
                        var nova = ViewSheet.Create(doc, carimbo?.GetTypeId() ?? ElementId.InvalidElementId);
                        nova.SheetNumber = NumeroLivre(origem.SheetNumber + sufixo + (copias > 1 ? i.ToString() : ""), usados);
                        nova.Name = origem.Name;
                        if (copiarParametros) CopiarParametros(origem, nova);
                        if (carimbo != null) CopiarParametrosCarimbo(doc, carimbo, nova);
                        ColocarVistas(doc, origem, nova, comVistas, falhas);
                        ok++;
                    }
                    catch (Exception ex) { falhas.Add($"{origem.SheetNumber}: {ex.Message}"); }
                }
            }
            return (ok, falhas);
        }

        private static string NumeroLivre(string desejado, HashSet<string> usados)
        {
            var candidato = desejado;
            for (var k = 2; usados.Contains(candidato); k++) candidato = desejado + "-" + k;
            usados.Add(candidato);
            return candidato;
        }

        private static void CopiarParametros(Element origem, Element destino)
        {
            foreach (Parameter p in origem.Parameters)
            {
                if (p.IsReadOnly || !p.HasValue || p.StorageType == StorageType.ElementId) continue;
                var bip = (p.Definition as InternalDefinition)?.BuiltInParameter ?? BuiltInParameter.INVALID;
                if (bip == BuiltInParameter.SHEET_NUMBER || bip == BuiltInParameter.SHEET_NAME) continue;
                var alvo = destino.LookupParameter(p.Definition.Name);
                if (alvo == null || alvo.IsReadOnly) continue;
                try
                {
                    switch (p.StorageType)
                    {
                        case StorageType.String: alvo.Set(p.AsString() ?? ""); break;
                        case StorageType.Integer: alvo.Set(p.AsInteger()); break;
                        case StorageType.Double: alvo.Set(p.AsDouble()); break;
                    }
                }
                catch { /* parâmetro que não aceita cópia */ }
            }
        }

        private static void CopiarParametrosCarimbo(Document doc, Element carimboOrigem, ViewSheet nova)
        {
            var carimboNovo = new FilteredElementCollector(doc, nova.Id).OfCategory(BuiltInCategory.OST_TitleBlocks)
                .WhereElementIsNotElementType().FirstOrDefault();
            if (carimboNovo != null) CopiarParametros(carimboOrigem, carimboNovo);
        }

        private static void ColocarVistas(Document doc, ViewSheet origem, ViewSheet nova, bool duplicarVistas, List<string> falhas)
        {
            foreach (var vpId in origem.GetAllViewports())
            {
                if (!(doc.GetElement(vpId) is Viewport vp)) continue;
                var vista = doc.GetElement(vp.ViewId) as View;
                if (vista == null) continue;
                try
                {
                    ElementId colocar;
                    if (vista.ViewType == ViewType.Legend) colocar = vista.Id; // legenda pode estar em várias folhas
                    else if (!duplicarVistas) continue;
                    else if (vista.CanViewBeDuplicated(ViewDuplicateOption.WithDetailing)) colocar = vista.Duplicate(ViewDuplicateOption.WithDetailing);
                    else continue;

                    var novoVp = Viewport.Create(doc, nova.Id, colocar, vp.GetBoxCenter());
                    novoVp.ChangeTypeId(vp.GetTypeId());
                }
                catch (Exception ex) { falhas.Add($"{origem.SheetNumber} · {vista.Name}: {ex.Message}"); }
            }

            foreach (ScheduleSheetInstance si in new FilteredElementCollector(doc, origem.Id).OfClass(typeof(ScheduleSheetInstance)))
            {
                if (si.IsTitleblockRevisionSchedule) continue;
                try { ScheduleSheetInstance.Create(doc, nova.Id, si.ScheduleId, si.Point); }
                catch (Exception ex) { falhas.Add($"{origem.SheetNumber} · tabela: {ex.Message}"); }
            }
        }
    }
}
