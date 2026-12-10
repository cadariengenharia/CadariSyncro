using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace Syncro.Revit
{
    /// <summary>Uma célula desenhada: posição do texto e a nota de texto (se houver).</summary>
    public sealed class CelulaTabela
    {
        /// <summary>Linha (0 = primeira).</summary>
        public int Linha { get; set; }

        /// <summary>Coluna (0 = primeira).</summary>
        public int Coluna { get; set; }

        /// <summary>Id da nota de texto, ou -1 quando a célula estava vazia.</summary>
        public long Nota { get; set; } = -1;

        /// <summary>Posição do texto (pés, coordenadas da vista).</summary>
        public double X { get; set; }

        /// <summary>Posição do texto (pés, coordenadas da vista).</summary>
        public double Y { get; set; }
    }

    /// <summary>
    /// Vínculo de uma vista de desenho com a planilha de origem, gravado na própria vista
    /// (Extensible Storage). Permite saber se o Excel mudou e atualizar só os textos.
    /// </summary>
    public sealed class VinculoTabela
    {
        private static readonly Guid IdSchema = new Guid("6f2b8f2e-6d1c-4b8e-9a51-5b3f7c0d2a11");

        /// <summary>Caminho da planilha.</summary>
        public string Arquivo { get; set; }

        /// <summary>Nome da aba.</summary>
        public string Aba { get; set; }

        /// <summary>Primeira linha é cabeçalho.</summary>
        public bool Cabecalho { get; set; }

        /// <summary>Tipo de texto do corpo.</summary>
        public ElementId TipoTexto { get; set; } = ElementId.InvalidElementId;

        /// <summary>Tipo de texto do cabeçalho.</summary>
        public ElementId TipoCabecalho { get; set; } = ElementId.InvalidElementId;

        /// <summary>Data de alteração do arquivo quando a tabela foi gerada/atualizada (ticks UTC).</summary>
        public long DataArquivo { get; set; }

        /// <summary>Atualizar sozinho ao abrir o projeto.</summary>
        public bool Automatico { get; set; }

        /// <summary>Quantidade de linhas desenhadas.</summary>
        public int Linhas { get; set; }

        /// <summary>Quantidade de colunas desenhadas.</summary>
        public int Colunas { get; set; }

        /// <summary>Células desenhadas.</summary>
        public List<CelulaTabela> Celulas { get; set; } = new List<CelulaTabela>();

        /// <summary>Situação comparando com o arquivo no disco.</summary>
        public string Situacao
        {
            get
            {
                if (string.IsNullOrEmpty(Arquivo) || !File.Exists(Arquivo)) return "Arquivo não encontrado";
                return File.GetLastWriteTimeUtc(Arquivo).Ticks > DataArquivo ? "Planilha mudou" : "Atualizada";
            }
        }

        /// <summary>A planilha foi alterada depois da última atualização.</summary>
        public bool Desatualizada => !string.IsNullOrEmpty(Arquivo) && File.Exists(Arquivo) && File.GetLastWriteTimeUtc(Arquivo).Ticks > DataArquivo;

        // ------------------------------------------------------------------ gravação

        private static Schema Esquema()
        {
            var s = Schema.Lookup(IdSchema);
            if (s != null) return s;
            var b = new SchemaBuilder(IdSchema);
            b.SetSchemaName("SyncroTabelaExcel");
            b.SetDocumentation("Vínculo da Tabela do Excel do Syncro (Cadari Engenharia).");
            b.SetReadAccessLevel(AccessLevel.Public);
            b.SetWriteAccessLevel(AccessLevel.Public);
            b.AddSimpleField("Arquivo", typeof(string));
            b.AddSimpleField("Aba", typeof(string));
            b.AddSimpleField("Cabecalho", typeof(bool));
            b.AddSimpleField("TipoTexto", typeof(ElementId));
            b.AddSimpleField("TipoCabecalho", typeof(ElementId));
            b.AddSimpleField("DataArquivo", typeof(string));
            b.AddSimpleField("Automatico", typeof(bool));
            b.AddSimpleField("Linhas", typeof(int));
            b.AddSimpleField("Colunas", typeof(int));
            b.AddSimpleField("Celulas", typeof(string));
            return b.Finish();
        }

        /// <summary>Lê o vínculo da vista, ou nulo se a vista não tiver.</summary>
        public static VinculoTabela Ler(View vista)
        {
            var s = Schema.Lookup(IdSchema);
            if (s == null) return null;
            Entity e;
            try { e = vista.GetEntity(s); }
            catch { return null; }
            if (e == null || !e.IsValid()) return null;

            long.TryParse(e.Get<string>("DataArquivo"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var data);
            return new VinculoTabela
            {
                Arquivo = e.Get<string>("Arquivo"),
                Aba = e.Get<string>("Aba"),
                Cabecalho = e.Get<bool>("Cabecalho"),
                TipoTexto = e.Get<ElementId>("TipoTexto"),
                TipoCabecalho = e.Get<ElementId>("TipoCabecalho"),
                DataArquivo = data,
                Automatico = e.Get<bool>("Automatico"),
                Linhas = e.Get<int>("Linhas"),
                Colunas = e.Get<int>("Colunas"),
                Celulas = LerCelulas(e.Get<string>("Celulas")),
            };
        }

        /// <summary>Grava o vínculo na vista. Chamar dentro de Transaction.</summary>
        public void Gravar(View vista)
        {
            var s = Esquema();
            var e = new Entity(s);
            e.Set("Arquivo", Arquivo ?? "");
            e.Set("Aba", Aba ?? "");
            e.Set("Cabecalho", Cabecalho);
            e.Set("TipoTexto", TipoTexto ?? ElementId.InvalidElementId);
            e.Set("TipoCabecalho", TipoCabecalho ?? ElementId.InvalidElementId);
            e.Set("DataArquivo", DataArquivo.ToString(CultureInfo.InvariantCulture));
            e.Set("Automatico", Automatico);
            e.Set("Linhas", Linhas);
            e.Set("Colunas", Colunas);
            e.Set("Celulas", string.Join(";", Celulas.Select(c => string.Join(",",
                c.Linha.ToString(CultureInfo.InvariantCulture), c.Coluna.ToString(CultureInfo.InvariantCulture),
                c.Nota.ToString(CultureInfo.InvariantCulture), c.X.ToString("R", CultureInfo.InvariantCulture), c.Y.ToString("R", CultureInfo.InvariantCulture)))));
            vista.SetEntity(e);
        }

        /// <summary>Remove o vínculo (a vista e o desenho ficam). Chamar dentro de Transaction.</summary>
        public static void Remover(View vista)
        {
            var s = Schema.Lookup(IdSchema);
            if (s != null) vista.DeleteEntity(s);
        }

        /// <summary>Vistas de desenho com vínculo.</summary>
        public static IList<(ViewDrafting vista, VinculoTabela vinculo)> Todas(Document doc)
        {
            if (Schema.Lookup(IdSchema) == null) return new List<(ViewDrafting, VinculoTabela)>();
            return new FilteredElementCollector(doc).OfClass(typeof(ViewDrafting)).Cast<ViewDrafting>()
                .Where(v => !v.IsTemplate)
                .Select(v => (v, Ler(v)))
                .Where(x => x.Item2 != null)
                .OrderBy(x => x.v.Name, StringComparer.CurrentCulture)
                .ToList();
        }

        private static List<CelulaTabela> LerCelulas(string texto)
        {
            var lista = new List<CelulaTabela>();
            foreach (var parte in (texto ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var c = parte.Split(',');
                if (c.Length < 5) continue;
                lista.Add(new CelulaTabela
                {
                    Linha = int.Parse(c[0], CultureInfo.InvariantCulture),
                    Coluna = int.Parse(c[1], CultureInfo.InvariantCulture),
                    Nota = long.Parse(c[2], CultureInfo.InvariantCulture),
                    X = double.Parse(c[3], CultureInfo.InvariantCulture),
                    Y = double.Parse(c[4], CultureInfo.InvariantCulture),
                });
            }
            return lista;
        }
    }
}
