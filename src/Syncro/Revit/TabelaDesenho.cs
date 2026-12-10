using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;

namespace Syncro.Revit
{
    /// <summary>Opções de desenho da tabela.</summary>
    public sealed class OpcoesTabela
    {
        /// <summary>Nome da vista de desenho (se existir, é atualizada).</summary>
        public string NomeVista { get; set; }

        /// <summary>Tipo de texto do corpo.</summary>
        public ElementId TipoTexto { get; set; }

        /// <summary>Tipo de texto do cabeçalho (pode ser igual ao do corpo).</summary>
        public ElementId TipoTextoCabecalho { get; set; }

        /// <summary>A primeira linha é cabeçalho.</summary>
        public bool PrimeiraLinhaCabecalho { get; set; } = true;

        /// <summary>Planilha de origem (grava o vínculo; vazio = sem vínculo).</summary>
        public string Arquivo { get; set; }

        /// <summary>Aba de origem.</summary>
        public string Aba { get; set; }

        /// <summary>Atualizar sozinho ao abrir o projeto quando a planilha mudar.</summary>
        public bool Automatico { get; set; }
    }

    /// <summary>
    /// Desenha uma tabela (linhas de detalhe + notas de texto) numa vista de desenho, em escala 1:1,
    /// para ser colocada em folhas. Gerar de novo com o mesmo nome apaga o conteúdo e redesenha.
    /// </summary>
    public static class TabelaDesenho
    {
        /// <summary>Tipos de texto do projeto (nome, id).</summary>
        public static IList<TextNoteType> TiposTexto(Document doc) =>
            new FilteredElementCollector(doc).OfClass(typeof(TextNoteType)).Cast<TextNoteType>()
                .OrderBy(t => t.Name, StringComparer.CurrentCulture).ToList();

        /// <summary>Gera ou atualiza a vista. Chamar dentro de Transaction.</summary>
        public static ViewDrafting Gerar(Document doc, IList<List<string>> linhas, OpcoesTabela opcoes)
        {
            linhas = linhas.Where(l => l.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
            if (linhas.Count == 0) throw new InvalidOperationException("A aba escolhida está vazia.");
            var colunas = linhas.Max(l => l.Count);

            var vista = ObterVista(doc, opcoes.NomeVista);
            var tipo = (TextNoteType)doc.GetElement(opcoes.TipoTexto);
            var alturaTexto = tipo.get_Parameter(BuiltInParameter.TEXT_SIZE)?.AsDouble() ?? (2.5 / 304.8);
            var fatorLargura = tipo.get_Parameter(BuiltInParameter.TEXT_WIDTH_SCALE)?.AsDouble() ?? 1.0;
            var larguraCaractere = alturaTexto * 0.62 * fatorLargura;
            var folga = alturaTexto * 0.7;

            // Larguras de coluna pelo maior texto (considerando quebras de linha).
            var larguras = new double[colunas];
            for (var c = 0; c < colunas; c++)
            {
                var maior = linhas.Max(l => c < l.Count ? Linhas(l[c]).Max(x => x.Length) : 0);
                larguras[c] = Math.Max(4 * alturaTexto, maior * larguraCaractere + 2 * folga);
            }
            var alturas = linhas.Select(l => Math.Max(1, l.Max(c => Linhas(c).Length)) * alturaTexto * 1.6 + 2 * folga).ToArray();
            var larguraTotal = larguras.Sum();
            var alturaTotal = alturas.Sum();

            // Linhas horizontais e verticais.
            var y = 0.0;
            Linha(doc, vista, 0, 0, larguraTotal, 0);
            foreach (var h in alturas)
            {
                y -= h;
                Linha(doc, vista, 0, y, larguraTotal, y);
            }
            var x = 0.0;
            Linha(doc, vista, 0, 0, 0, -alturaTotal);
            foreach (var w in larguras)
            {
                x += w;
                Linha(doc, vista, x, 0, x, -alturaTotal);
            }

            // Textos (e o mapa das células, para "atualizar só dados" depois).
            var celulas = new List<CelulaTabela>();
            y = 0;
            for (var r = 0; r < linhas.Count; r++)
            {
                x = 0;
                var tipoLinha = r == 0 && opcoes.PrimeiraLinhaCabecalho ? opcoes.TipoTextoCabecalho ?? opcoes.TipoTexto : opcoes.TipoTexto;
                for (var c = 0; c < colunas; c++)
                {
                    var texto = c < linhas[r].Count ? (linhas[r][c] ?? "").Trim() : "";
                    var celula = new CelulaTabela { Linha = r, Coluna = c, X = x + folga, Y = y - alturas[r] / 2 };
                    if (texto.Length > 0)
                        celula.Nota = IdsRevit.Valor(CriarNota(doc, vista, celula, texto, tipoLinha).Id);
                    celulas.Add(celula);
                    x += larguras[c];
                }
                y -= alturas[r];
            }

            if (!string.IsNullOrEmpty(opcoes.Arquivo))
            {
                new VinculoTabela
                {
                    Arquivo = opcoes.Arquivo,
                    Aba = opcoes.Aba,
                    Cabecalho = opcoes.PrimeiraLinhaCabecalho,
                    TipoTexto = opcoes.TipoTexto,
                    TipoCabecalho = opcoes.TipoTextoCabecalho ?? opcoes.TipoTexto,
                    DataArquivo = File.Exists(opcoes.Arquivo) ? File.GetLastWriteTimeUtc(opcoes.Arquivo).Ticks : 0,
                    Automatico = opcoes.Automatico,
                    Linhas = linhas.Count,
                    Colunas = colunas,
                    Celulas = celulas,
                }.Gravar(vista);
            }
            return vista;
        }

        private static TextNote CriarNota(Document doc, View vista, CelulaTabela c, string texto, ElementId tipo)
        {
            var op = new TextNoteOptions(tipo)
            {
                HorizontalAlignment = HorizontalTextAlignment.Left,
                VerticalAlignment = VerticalTextAlignment.Middle,
            };
            return TextNote.Create(doc, vista.Id, new XYZ(c.X, c.Y, 0), texto, op);
        }

        /// <summary>Lê a aba da planilha (só linhas com algum valor).</summary>
        public static List<List<string>> LerAba(string arquivo, string aba)
        {
            var abas = Nucleo.Planilhas.PlanilhaXlsx.Ler(arquivo);
            var escolhida = abas.FirstOrDefault(a => string.Equals(a.Nome, aba, StringComparison.OrdinalIgnoreCase))
                            ?? throw new InvalidOperationException($"A aba \"{aba}\" não existe mais na planilha.");
            return escolhida.Linhas.Where(l => l.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        }

        /// <summary>
        /// Atualiza só os textos, mantendo linhas, posições e tipos de texto ajustados no Revit.
        /// Se a quantidade de linhas ou colunas mudou, recria a tabela inteira.
        /// Chamar dentro de Transaction. Devolve "dados" ou "recriada".
        /// </summary>
        public static string AtualizarDados(Document doc, ViewDrafting vista, VinculoTabela v)
        {
            var linhas = LerAba(v.Arquivo, v.Aba);
            var colunas = linhas.Count == 0 ? 0 : linhas.Max(l => l.Count);
            if (linhas.Count != v.Linhas || colunas != v.Colunas || v.Celulas.Count == 0)
            {
                Recriar(doc, vista, v);
                return "recriada";
            }

            foreach (var c in v.Celulas)
            {
                var texto = c.Coluna < linhas[c.Linha].Count ? (linhas[c.Linha][c.Coluna] ?? "").Trim() : "";
                var nota = c.Nota >= 0 ? doc.GetElement(IdsRevit.Criar(c.Nota)) as TextNote : null;
                if (nota != null)
                {
                    if (texto.Length == 0) { doc.Delete(nota.Id); c.Nota = -1; }
                    else if (nota.Text.TrimEnd('\r', '\n') != texto) nota.Text = texto;
                }
                else if (texto.Length > 0)
                {
                    var tipo = c.Linha == 0 && v.Cabecalho ? v.TipoCabecalho : v.TipoTexto;
                    if (doc.GetElement(tipo) == null) tipo = doc.GetDefaultElementTypeId(ElementTypeGroup.TextNoteType);
                    c.Nota = IdsRevit.Valor(CriarNota(doc, vista, c, texto, tipo).Id);
                }
            }
            v.DataArquivo = File.GetLastWriteTimeUtc(v.Arquivo).Ticks;
            v.Gravar(vista);
            return "dados";
        }

        /// <summary>Apaga o conteúdo da vista e desenha de novo a partir da planilha. Chamar dentro de Transaction.</summary>
        public static void Recriar(Document doc, ViewDrafting vista, VinculoTabela v)
        {
            var tipo = doc.GetElement(v.TipoTexto) != null ? v.TipoTexto : doc.GetDefaultElementTypeId(ElementTypeGroup.TextNoteType);
            var tipoCab = doc.GetElement(v.TipoCabecalho) != null ? v.TipoCabecalho : tipo;
            Gerar(doc, LerAba(v.Arquivo, v.Aba), new OpcoesTabela
            {
                NomeVista = vista.Name,
                TipoTexto = tipo,
                TipoTextoCabecalho = tipoCab,
                PrimeiraLinhaCabecalho = v.Cabecalho,
                Arquivo = v.Arquivo,
                Aba = v.Aba,
                Automatico = v.Automatico,
            });
        }

        private static string[] Linhas(string texto) => (texto ?? "").Replace("\r", "").Split('\n');

        private static void Linha(Document doc, View vista, double x1, double y1, double x2, double y2) =>
            doc.Create.NewDetailCurve(vista, Line.CreateBound(new XYZ(x1, y1, 0), new XYZ(x2, y2, 0)));

        private static ViewDrafting ObterVista(Document doc, string nome)
        {
            var existente = new FilteredElementCollector(doc).OfClass(typeof(ViewDrafting)).Cast<ViewDrafting>()
                .FirstOrDefault(v => !v.IsTemplate && v.Name == nome);
            if (existente != null)
            {
                var conteudo = new FilteredElementCollector(doc, existente.Id).WhereElementIsNotElementType()
                    .Where(e => e.OwnerViewId == existente.Id).Select(e => e.Id).ToList();
                if (conteudo.Count > 0) doc.Delete(conteudo);
                return existente;
            }

            var tipoVista = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
                .First(t => t.ViewFamily == ViewFamily.Drafting);
            var vista = ViewDrafting.Create(doc, tipoVista.Id);
            vista.Name = nome;
            vista.Scale = 1;
            return vista;
        }
    }
}
