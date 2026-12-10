using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Syncro.Nucleo.Planilhas;

namespace Syncro.Revit
{
    /// <summary>
    /// Excel do Gerenciar parâmetros: exporta a grade (uma linha por parâmetro, com listas suspensas para
    /// origem, disciplina, tipo, grupo e instância/tipo) e importa de volta. Na importação, a linha é ligada ao
    /// parâmetro pelo nome: nome que já existe altera o parâmetro, nome novo vira linha nova. Nada vai para o
    /// modelo até Aplicar.
    /// </summary>
    public static class PlanilhaParametros
    {
        private const string AbaParametros = "Parâmetros";
        private const string AbaListas = "Listas";

        /// <summary>Colunas da planilha, nesta ordem.</summary>
        public static string[] Colunas(bool familia) => familia
            ? new[] { "GUID", "Id", "Nome do parâmetro", "Origem", "Disciplina", "Tipo de parâmetro", "Agrupar sob", "Instância/Tipo", "Valor", "Fórmula" }
            : new[] { "GUID", "UniqueId", "Nome do parâmetro", "Origem", "Disciplina", "Tipo de parâmetro", "Agrupar sob", "Instância/Tipo", "Categorias", "Varia em grupo" };

        /// <summary>Grava as linhas numa planilha .xlsx (linhas marcadas para apagar ficam de fora).</summary>
        public static void Exportar(string caminho, IList<LinhaParametro> linhas, bool familia)
        {
            var aba = new AbaPlanilha { Nome = AbaParametros };
            var colunas = Colunas(familia);
            aba.Linhas.Add(colunas.ToList());
            for (var c = 0; c < colunas.Length; c++) aba.DefinirEstilo(0, c, EstiloCelula.Cabecalho);
            foreach (var l in linhas.Where(x => !x.Apagar))
            {
                var id = l.Novo ? "" : familia ? l.IdElemento.ToString(System.Globalization.CultureInfo.InvariantCulture) : l.UniqueId;
                aba.Linhas.Add(familia
                    ? new List<string> { l.Guid, id, l.Nome, l.OrigemTexto, l.Disciplina, l.TipoDado, l.Grupo, l.VinculoTexto, l.Valor, l.Formula }
                    : new List<string> { l.Guid, id, l.Nome, l.OrigemTexto, l.Disciplina, l.TipoDado, l.Grupo, l.VinculoTexto, l.Categorias, l.VariarEntreGrupos ? "Sim" : "Não" });
                var i = aba.Linhas.Count - 1;
                // Cinza = não é alterado pela importação.
                aba.DefinirEstilo(i, 0, EstiloCelula.SomenteLeitura);
                aba.DefinirEstilo(i, 1, EstiloCelula.SomenteLeitura);
                if (!l.PodeEditarNome) aba.DefinirEstilo(i, 2, EstiloCelula.SomenteLeitura);
                if (!l.Novo) for (var c = 3; c <= 5; c++) aba.DefinirEstilo(i, c, EstiloCelula.SomenteLeitura);
                if (!l.PodeEditarVinculo) for (var c = 6; c < colunas.Length; c++) aba.DefinirEstilo(i, c, EstiloCelula.SomenteLeitura);
                if (familia && !l.PodeEditarValor) aba.DefinirEstilo(i, 8, EstiloCelula.SomenteLeitura);
                if (familia && !l.PodeEditarFormula) aba.DefinirEstilo(i, 9, EstiloCelula.SomenteLeitura);
            }
            aba.LargurasColunas.AddRange(familia ? new double[] { 38, 10, 40, 24, 18, 24, 26, 14, 24, 40 } : new double[] { 38, 30, 40, 24, 18, 24, 26, 14, 60, 14 });

            // Listas suspensas (aba oculta).
            var listas = new AbaPlanilha { Nome = AbaListas, Oculta = true };
            var origens = familia ? new[] { LinhaParametro.RotulosOrigem[0], LinhaParametro.RotulosOrigem[1] } : new[] { LinhaParametro.RotulosOrigem[0] };
            var tipos = CatalogoParametros.Disciplinas.SelectMany(CatalogoParametros.Tipos).Distinct().OrderBy(t => t, StringComparer.CurrentCulture).ToList();
            var colunasListas = new List<IList<string>>
            {
                origens, CatalogoParametros.Disciplinas, tipos, CatalogoParametros.RotulosGrupos, LinhaParametro.RotulosVinculo, new[] { "Sim", "Não" },
            };
            var max = colunasListas.Max(c => c.Count);
            for (var r = 0; r < max; r++) listas.Linhas.Add(colunasListas.Select(c => r < c.Count ? c[r] : "").ToList());
            var ultima = Math.Max(linhas.Count + 200, 500);
            void Lista(int coluna, int colunaLista, int quantidade) => aba.Validacoes.Add(new ValidacaoLista
            {
                Coluna = coluna,
                LinhaInicial = 2,
                LinhaFinal = ultima,
                Origem = $"'{AbaListas}'!${PlanilhaXlsx.Coluna(colunaLista)}$1:${PlanilhaXlsx.Coluna(colunaLista)}${Math.Max(1, quantidade)}",
            });
            for (var k = 0; k < 5; k++) Lista(k + 3, k, colunasListas[k].Count);
            if (!familia) Lista(9, 5, 2);

            var leiame = new AbaPlanilha { Nome = "Leia-me" };
            leiame.Linhas.Add(new List<string> { "Gerenciar parâmetros (Syncro)" });
            leiame.DefinirEstilo(0, 0, EstiloCelula.Titulo);
            leiame.Linhas.Add(new List<string> { "Uma linha por parâmetro. Ao importar, a linha é ligada ao parâmetro pelo GUID, depois pelo " + (familia ? "Id" : "UniqueId") + " e por fim pelo nome; sem correspondência, vira parâmetro novo." });
            leiame.Linhas.Add(new List<string> { "Para criar parâmetros novos, acrescente linhas com GUID e " + (familia ? "Id" : "UniqueId") + " vazios. Nome repetido ganha um número no fim (Nome 001)." });
            leiame.Linhas.Add(new List<string> { "Células cinza não são alteradas pela importação. Linha nova com disciplina, tipo de parâmetro ou grupo desconhecido é ignorada e aparece no relatório." });
            leiame.Linhas.Add(new List<string> { familia
                ? "Valor: gravado em todos os tipos da família ao aplicar. Fórmula sem o sinal de igual; com fórmula, o valor é ignorado."
                : "Categorias separadas por ponto e vírgula, com o nome igual ao do Revit. Sem categorias, o parâmetro novo vai para Modelo genérico." });
            leiame.Linhas.Add(new List<string> { "Nada vai para o modelo ao importar: confira a lista no Syncro e clique Aplicar." });
            leiame.LargurasColunas.Add(150);
            PlanilhaXlsx.Escrever(caminho, new[] { aba, leiame, listas });
        }

        /// <summary>
        /// Lê a planilha e aplica nas linhas da grade: altera as existentes (por GUID, Id/UniqueId ou nome) e devolve
        /// as novas. <paramref name="avisos"/> recebe as linhas ignoradas e os ajustes feitos.
        /// </summary>
        public static List<LinhaParametro> Importar(string caminho, IList<LinhaParametro> linhas, bool familia, List<string> avisos, out int alteradas)
        {
            alteradas = 0;
            var abas = PlanilhaXlsx.Ler(caminho);
            var aba = abas.FirstOrDefault(a => string.Equals(a.Nome, AbaParametros, StringComparison.OrdinalIgnoreCase)) ?? abas.FirstOrDefault();
            if (aba == null || aba.Linhas.Count < 2) throw new InvalidOperationException("A planilha não tem parâmetros.");

            // Colunas pelo cabeçalho (aceita outra ordem e colunas a menos).
            var cab = aba.Linhas[0].Select(c => (c ?? "").Trim()).ToList();
            int Col(params string[] nomes) => cab.FindIndex(c => nomes.Any(n => string.Equals(c, n, StringComparison.CurrentCultureIgnoreCase)));
            var iNome = Col("Nome do parâmetro", "Nome");
            if (iNome < 0) throw new InvalidOperationException("A planilha não tem a coluna \"Nome do parâmetro\". Use Exportar para Excel para ter o modelo.");
            int iGuid = Col("GUID"), iId = Col("Id", "UniqueId"), iOrigem = Col("Origem"), iDisc = Col("Disciplina"), iTipo = Col("Tipo de parâmetro"),
                iGrupo = Col("Agrupar sob"), iVinc = Col("Instância/Tipo"), iValor = Col("Valor"), iForm = Col("Fórmula"), iCat = Col("Categorias"), iVar = Col("Varia em grupo");

            var ativas = linhas.Where(l => !l.Apagar).ToList();
            var usados = new HashSet<string>(linhas.Select(l => l.Nome), StringComparer.OrdinalIgnoreCase);
            var tocadas = new HashSet<LinhaParametro>();
            var novas = new List<LinhaParametro>();
            for (var r = 1; r < aba.Linhas.Count; r++)
            {
                var c = aba.Linhas[r];
                string C(int i) => i >= 0 && i < c.Count ? (c[i] ?? "").Trim() : null;
                var nome = C(iNome);
                if (string.IsNullOrEmpty(nome)) continue;
                var ref_ = $"Linha {r + 1} ({nome})";

                // Correspondência: GUID, depois Id/UniqueId, depois nome.
                var guid = C(iGuid);
                var id = C(iId);
                LinhaParametro l = null;
                if (!string.IsNullOrEmpty(guid) && Guid.TryParse(guid, out var g)) l = ativas.FirstOrDefault(x => !x.Novo && Guid.TryParse(x.Guid, out var gx) && gx == g);
                if (l == null && !string.IsNullOrEmpty(id))
                    l = ativas.FirstOrDefault(x => !x.Novo && (familia ? x.IdElemento.ToString(System.Globalization.CultureInfo.InvariantCulture) == id : x.UniqueId == id));
                if (l == null) l = ativas.FirstOrDefault(x => string.Equals(x.Nome, nome, StringComparison.OrdinalIgnoreCase) && !tocadas.Contains(x));
                if (l != null && !tocadas.Add(l)) { avisos.Add($"{ref_}: o parâmetro já apareceu em outra linha; ignorada"); continue; }

                if (l == null)
                {
                    var tipoTexto = C(iTipo);
                    var tipo = string.IsNullOrEmpty(tipoTexto) ? CatalogoParametros.TipoPorId(SpecTypeId.String.Text.TypeId)
                        : CatalogoParametros.TipoPorRotulo(C(iDisc), tipoTexto) ?? CatalogoParametros.TipoPorId(tipoTexto);
                    if (tipo == null) { avisos.Add($"{ref_}: tipo de parâmetro \"{tipoTexto}\" não encontrado; linha ignorada"); continue; }
                    var disc = C(iDisc);
                    if (!string.IsNullOrEmpty(disc) && !CatalogoParametros.Disciplinas.Contains(disc)) { avisos.Add($"{ref_}: disciplina \"{disc}\" não encontrada; linha ignorada"); continue; }
                    var grupoNovo = C(iGrupo);
                    if (!string.IsNullOrEmpty(grupoNovo) && !CatalogoParametros.RotulosGrupos.Any(x => string.Equals(x, grupoNovo, StringComparison.CurrentCultureIgnoreCase)))
                    { avisos.Add($"{ref_}: grupo \"{grupoNovo}\" não encontrado; linha ignorada"); continue; }

                    var livre = GestaoParametros.NomeLivre(nome, usados);
                    if (livre != nome) avisos.Add($"{ref_}: nome já usado, criado como \"{livre}\"");
                    l = GestaoParametros.LinhaNova(familia, livre);
                    usados.Add(livre);
                    var origem = C(iOrigem);
                    if (familia && origem != null && origem.StartsWith("Parâmetro c", StringComparison.CurrentCultureIgnoreCase)) l.Origem = OrigemParametro.Compartilhado;
                    if (!string.IsNullOrEmpty(guid) && Guid.TryParse(guid, out _)) { l.Guid = guid; l.Origem = OrigemParametro.Compartilhado; }
                    l.Disciplina = tipo.Disciplina;
                    l.TipoDado = tipo.Rotulo;
                    l.IdTipoDado = tipo.Id;
                    l.Situacao = "Do Excel";
                    novas.Add(l);
                    tocadas.Add(l);
                }
                else if (l.Interno) continue;
                else if (!string.Equals(l.Nome, nome, StringComparison.Ordinal))
                {
                    if (l.PodeEditarNome && !usados.Contains(nome)) { usados.Add(nome); l.Nome = nome; }
                    else if (!string.Equals(l.Nome, nome, StringComparison.OrdinalIgnoreCase)) avisos.Add($"{ref_}: nome não alterado (compartilhado ou nome já usado)");
                }

                var antes = l.Estado;
                var grupo = C(iGrupo);
                if (!string.IsNullOrEmpty(grupo) && l.PodeEditarVinculo)
                {
                    var gr = CatalogoParametros.RotulosGrupos.FirstOrDefault(x => string.Equals(x, grupo, StringComparison.CurrentCultureIgnoreCase));
                    if (gr == null) avisos.Add($"{ref_}: grupo \"{grupo}\" não encontrado; mantido \"{l.Grupo}\"");
                    else l.Grupo = gr;
                }
                var vinc = C(iVinc);
                if (!string.IsNullOrEmpty(vinc) && l.PodeEditarVinculo) l.Instancia = !vinc.StartsWith("T", StringComparison.CurrentCultureIgnoreCase);
                if (familia)
                {
                    if (iForm >= 0 && l.PodeEditarFormula) l.Formula = C(iForm) ?? "";
                    if (iValor >= 0 && l.PodeEditarValor && C(iValor) != null) l.Valor = C(iValor);
                }
                else if (l.PodeEditarVinculo)
                {
                    if (iCat >= 0 && C(iCat) != null) l.Categorias = string.Join("; ", C(iCat).Split(';').Select(x => x.Trim()).Where(x => x.Length > 0).OrderBy(x => x, StringComparer.CurrentCulture));
                    var v = C(iVar);
                    if (!string.IsNullOrEmpty(v)) l.VariarEntreGrupos = v.StartsWith("S", StringComparison.CurrentCultureIgnoreCase) || v == "1";
                }
                if (!l.Novo && antes == EstadoParametro.Existente && l.Estado == EstadoParametro.Modificado) alteradas++;
            }
            return novas;
        }

        // ------------------------------------------------------------------ arquivo de compartilhados

        /// <summary>
        /// Grava parâmetros num arquivo de parâmetros compartilhados (novo ou existente), num grupo do arquivo.
        /// Compartilhados mantêm o GUID; os da família e de projeto ganham GUID novo. Usa o próprio Revit para
        /// escrever o arquivo e volta o arquivo configurado no fim. Devolve (gravados, avisos).
        /// </summary>
        public static (int, List<string>) ExportarCompartilhados(Autodesk.Revit.ApplicationServices.Application app, string caminho, string grupoArquivo, IList<LinhaParametro> linhas)
        {
            var avisos = new List<string>();
            var original = app.SharedParametersFilename;
            var gravados = 0;
            try
            {
                if (!File.Exists(caminho)) File.Create(caminho).Close();
                app.SharedParametersFilename = caminho;
                var arquivo = app.OpenSharedParameterFile() ?? throw new InvalidOperationException("O Revit não conseguiu abrir o arquivo escolhido.");
                var existentes = new Dictionary<string, ExternalDefinition>(StringComparer.OrdinalIgnoreCase);
                var guids = new HashSet<Guid>();
                foreach (DefinitionGroup g in arquivo.Groups)
                    foreach (Definition d in g.Definitions)
                        if (d is ExternalDefinition ed) { existentes[ed.Name] = ed; guids.Add(ed.GUID); }
                var grupo = arquivo.Groups.get_Item(grupoArquivo) ?? arquivo.Groups.Create(grupoArquivo);

                foreach (var l in linhas)
                {
                    if (l.Interno) { avisos.Add($"{l.Nome}: parâmetro interno do Revit, não exportado"); continue; }
                    if (string.IsNullOrEmpty(l.IdTipoDado)) { avisos.Add($"{l.Nome}: sem tipo de parâmetro"); continue; }
                    Guid.TryParse(l.Guid, out var guid);
                    if (guid != Guid.Empty && guids.Contains(guid)) { avisos.Add($"{l.Nome}: já está no arquivo (mesmo GUID)"); continue; }
                    if (existentes.ContainsKey(l.Nome)) { avisos.Add($"{l.Nome}: já existe no arquivo um parâmetro com esse nome"); continue; }
                    try
                    {
                        var opcoes = new ExternalDefinitionCreationOptions(l.Nome, new ForgeTypeId(l.IdTipoDado)) { Visible = true, UserModifiable = true };
                        if (guid != Guid.Empty) opcoes.GUID = guid;
                        var def = (ExternalDefinition)grupo.Definitions.Create(opcoes);
                        existentes[l.Nome] = def;
                        guids.Add(def.GUID);
                        gravados++;
                    }
                    catch (Exception ex) { avisos.Add($"{l.Nome}: {ex.Message}"); }
                }
            }
            finally
            {
                try { app.SharedParametersFilename = original ?? ""; } catch { /* caminho antigo inválido */ }
            }
            return (gravados, avisos);
        }
    }
}
