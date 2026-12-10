using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;

namespace Syncro.Revit
{
    /// <summary>Uma linha da tabela de criação em massa.</summary>
    public sealed class LinhaParametroNovo : Interface.ModeloNotificavel
    {
        private string _nome = "";
        private string _tipoDado = "Texto";
        private string _grupo;
        private bool _instancia = true;
        private bool _compartilhado = true;
        private string _grupoArquivo = "Cadari";
        private string _categorias = "";
        private string _formula = "";
        private string _valor = "";
        private string _situacao = "";
        private string _descricao = "";
        private bool _visivel = true;
        private bool _editavel = true;
        private bool _variarEntreGrupos;

        /// <summary>
        /// Projeto, parâmetro de instância: o valor pode variar entre instâncias do mesmo grupo de modelo
        /// (no Revit: "Os valores podem variar por instância de grupo"). Desmarcado = alinhado por tipo de grupo.
        /// </summary>
        public bool VariarEntreGrupos { get => _variarEntreGrupos; set => Definir(ref _variarEntreGrupos, value); }

        /// <summary>Descrição (dica no Revit; só parâmetro compartilhado novo).</summary>
        public string Descricao { get => _descricao; set => Definir(ref _descricao, value ?? ""); }

        /// <summary>Visível nas Propriedades (só compartilhado novo).</summary>
        public bool Visivel { get => _visivel; set => Definir(ref _visivel, value); }

        /// <summary>Usuário pode editar o valor (só compartilhado novo).</summary>
        public bool Editavel { get => _editavel; set => Definir(ref _editavel, value); }

        /// <summary>Tipo de dado pelo identificador (ForgeTypeId.TypeId); quando preenchido, vale mais que <see cref="TipoDado"/>.</summary>
        public string IdTipoDado { get; set; }

        /// <summary>Grupo pelo identificador ("" = Outros); quando preenchido (não nulo), vale mais que <see cref="Grupo"/>.</summary>
        public string IdGrupo { get; set; }

        /// <summary>Nome exato do parâmetro.</summary>
        public string Nome { get => _nome; set => Definir(ref _nome, (value ?? "").Trim()); }

        /// <summary>Tipo de dado (rótulo de <see cref="ParametrosProjeto.TiposDado"/>).</summary>
        public string TipoDado { get => _tipoDado; set => Definir(ref _tipoDado, value); }

        /// <summary>Grupo nas Propriedades (rótulo).</summary>
        public string Grupo { get => _grupo; set => Definir(ref _grupo, value); }

        /// <summary>Instância (verdadeiro) ou Tipo.</summary>
        public bool Instancia { get => _instancia; set => Definir(ref _instancia, value); }

        /// <summary>Compartilhado (obrigatório em projeto; opcional em família).</summary>
        public bool Compartilhado { get => _compartilhado; set => Definir(ref _compartilhado, value); }

        /// <summary>Grupo dentro do arquivo de compartilhados.</summary>
        public string GrupoArquivo { get => _grupoArquivo; set => Definir(ref _grupoArquivo, value); }

        /// <summary>Categorias (projeto), separadas por ";".</summary>
        public string Categorias { get => _categorias; set => Definir(ref _categorias, value ?? ""); }

        /// <summary>Fórmula (família).</summary>
        public string Formula { get => _formula; set => Definir(ref _formula, value ?? ""); }

        /// <summary>Valor inicial (família: no tipo atual).</summary>
        public string Valor { get => _valor; set => Definir(ref _valor, value ?? ""); }

        /// <summary>Resultado da última tentativa.</summary>
        public string Situacao { get => _situacao; set => Definir(ref _situacao, value ?? ""); }
    }

    /// <summary>Um parâmetro de família na lista.</summary>
    public sealed class InfoParametroFamilia
    {
        /// <summary>Nome.</summary>
        public string Nome { get; set; }

        /// <summary>Tipo de dado (rótulo).</summary>
        public string TipoDado { get; set; }

        /// <summary>Grupo nas Propriedades (rótulo).</summary>
        public string Grupo { get; set; }

        /// <summary>Instância ou Tipo.</summary>
        public string Vinculo { get; set; }

        /// <summary>É compartilhado.</summary>
        public bool Compartilhado { get; set; }

        /// <summary>Fórmula.</summary>
        public string Formula { get; set; }

        /// <summary>Parâmetro do Revit (não pode ser removido).</summary>
        public bool Interno { get; set; }
    }

    /// <summary>
    /// Criação de parâmetros em massa, em projeto (compartilhado + vínculo a categorias) e em família
    /// (FamilyManager), inclusive aplicando a lista em vários arquivos .rfa ou nas famílias carregadas no projeto.
    /// Toda operação em lote usa uma transação por item dentro de um grupo (erro num item desfaz só ele)
    /// e termina num único Desfazer.
    /// </summary>
    public static class CriacaoParametros
    {
        /// <summary>Colunas da planilha / da área de transferência, nesta ordem.</summary>
        public static readonly string[] Colunas =
        {
            "Nome", "Tipo de dado", "Grupo nas Propriedades", "Vínculo", "Compartilhado",
            "Grupo no arquivo", "Categorias", "Fórmula", "Valor", "Descrição", "Visível", "Editável", "Variar entre grupos",
        };

        /// <summary>Categoria usada quando a linha de projeto não informa categorias (mesmo padrão do Revit: Modelo genérico).</summary>
        public const BuiltInCategory CategoriaPadrao = BuiltInCategory.OST_GenericModel;

        // ------------------------------------------------------------------ linhas

        /// <summary>Converte uma linha de texto (planilha ou Excel colado) em parâmetro novo.</summary>
        public static LinhaParametroNovo DeCelulas(IList<string> c, string grupoPadrao)
        {
            string C(int i) => i < c.Count ? (c[i] ?? "").Trim() : "";
            var tipo = ParametrosProjeto.TiposDado.FirstOrDefault(t => string.Equals(t.Key, C(1), StringComparison.OrdinalIgnoreCase)).Key;
            var grupo = ParametrosProjeto.Grupos.Select(ParametrosProjeto.RotuloGrupo)
                .FirstOrDefault(g => string.Equals(g, C(2), StringComparison.OrdinalIgnoreCase));
            return new LinhaParametroNovo
            {
                Nome = C(0),
                TipoDado = tipo ?? "Texto",
                Grupo = grupo ?? grupoPadrao,
                Instancia = !C(3).StartsWith("Tipo", StringComparison.OrdinalIgnoreCase),
                Compartilhado = !(C(4).StartsWith("N", StringComparison.OrdinalIgnoreCase) || C(4) == "0" || C(4).StartsWith("F", StringComparison.OrdinalIgnoreCase)),
                GrupoArquivo = C(5).Length > 0 ? C(5) : "Cadari",
                Categorias = C(6),
                Formula = C(7),
                Valor = C(8),
                Descricao = C(9),
                Visivel = !Nao(C(10)),
                Editavel = !Nao(C(11)),
                VariarEntreGrupos = Sim(C(12)),
            };
        }

        private static bool Nao(string v) =>
            v.StartsWith("N", StringComparison.OrdinalIgnoreCase) || v == "0" || v.StartsWith("F", StringComparison.OrdinalIgnoreCase);

        private static bool Sim(string v) =>
            v.StartsWith("S", StringComparison.OrdinalIgnoreCase) || v.StartsWith("Y", StringComparison.OrdinalIgnoreCase)
            || v == "1" || v.StartsWith("V", StringComparison.OrdinalIgnoreCase) || v.StartsWith("T", StringComparison.OrdinalIgnoreCase);

        /// <summary>Lê texto copiado do Excel (colunas separadas por tabulação). Ignora a linha de cabeçalho.</summary>
        public static IList<LinhaParametroNovo> DeTextoColado(string texto, string grupoPadrao)
        {
            var lista = new List<LinhaParametroNovo>();
            foreach (var linha in (texto ?? "").Replace("\r", "").Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(linha)) continue;
                var celulas = linha.Split('\t');
                if (string.Equals(celulas[0].Trim(), "Nome", StringComparison.OrdinalIgnoreCase)) continue;
                var p = DeCelulas(celulas, grupoPadrao);
                if (p.Nome.Length > 0) lista.Add(p);
            }
            return lista;
        }

        /// <summary>Confere as linhas antes de criar; preenche Situacao e devolve quantas têm problema.</summary>
        public static int Validar(IList<LinhaParametroNovo> linhas, bool familia, ICollection<string> existentes)
        {
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var problemas = 0;
            foreach (var l in linhas)
            {
                var problema =
                    l.Nome.Length == 0 ? "Sem nome"
                    : l.Nome.IndexOfAny(new[] { '{', '}', '[', ']', ':', '|', ';', '<', '>', '?', '`', '~' }) >= 0 ? "Nome com caractere não aceito pelo Revit"
                    : !vistos.Add(l.Nome) ? "Nome repetido na lista"
                    : null;
                if (problema != null)
                {
                    l.Situacao = problema;
                    problemas++;
                    continue;
                }
                // Avisos (não impedem a criação).
                l.Situacao =
                    existentes.Contains(l.Nome) ? (familia ? "Já existe (será ignorado)" : "Já existe (categorias somadas)")
                    : !familia && l.Categorias.Trim().Length == 0 ? "Sem categorias: vai para Modelo genérico"
                    : "";
            }
            return problemas;
        }

        // ------------------------------------------------------------------ arquivo de compartilhados

        /// <summary>Há arquivo de compartilhados configurado e existente.</summary>
        public static bool TemArquivoCompartilhado(Application app) =>
            !string.IsNullOrWhiteSpace(app.SharedParametersFilename) && File.Exists(app.SharedParametersFilename);

        /// <summary>Cria um arquivo de compartilhados vazio (formato do Revit) e o configura no Revit.</summary>
        public static void CriarArquivoCompartilhado(Application app, string caminho)
        {
            var sb = new StringBuilder();
            sb.Append("# This is a Revit shared parameter file.\r\n");
            sb.Append("# Do not edit manually.\r\n");
            sb.Append("*META\tVERSION\tMINVERSION\r\n");
            sb.Append("META\t2\t1\r\n");
            sb.Append("*GROUP\tID\tNAME\r\n");
            sb.Append("*PARAM\tGUID\tNAME\tDATATYPE\tDATACATEGORY\tGROUP\tVISIBLE\tDESCRIPTION\tUSERMODIFIABLE\tHIDEWHENNOVALUE\r\n");
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));
            File.WriteAllText(caminho, sb.ToString(), new UnicodeEncoding(false, true));
            app.SharedParametersFilename = caminho;
        }

        // ------------------------------------------------------------------ família

        /// <summary>Parâmetros da família aberta.</summary>
        public static IList<InfoParametroFamilia> ListarFamilia(Document doc)
        {
            var fm = doc.FamilyManager;
            var lista = new List<InfoParametroFamilia>();
            foreach (FamilyParameter p in fm.Parameters)
            {
                lista.Add(new InfoParametroFamilia
                {
                    Nome = p.Definition.Name,
                    TipoDado = RotuloTipo(p.Definition.GetDataType()),
                    Grupo = ParametrosProjeto.RotuloGrupo(p.Definition),
                    Vinculo = p.IsInstance ? "Instância" : "Tipo",
                    Compartilhado = p.IsShared,
                    Formula = p.Formula ?? "",
                    Interno = IdsRevit.Valor(p.Id) < 0,
                });
            }
            return lista.OrderBy(p => p.Interno).ThenBy(p => p.Nome, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>
        /// Remove parâmetros da família pelo nome, um por transação (erro num não desfaz os outros),
        /// tudo num único Desfazer. Não chamar com transação aberta.
        /// </summary>
        public static (int, List<string>) RemoverDaFamilia(Document doc, IEnumerable<string> nomes)
        {
            var fm = doc.FamilyManager;
            var falhas = new List<string>();
            using (var g = new GrupoTransacaoSyncro(doc, "Syncro: Remover parâmetros"))
            {
                foreach (var nome in nomes)
                {
                    if (!g.Item("Syncro: Remover " + nome, () =>
                        {
                            var p = fm.get_Parameter(nome);
                            if (p == null) return false;
                            fm.RemoveParameter(p);
                            return true;
                        }, out var erro) && erro != null)
                        falhas.Add($"{nome}: {erro}");
                }
                g.Assimilar();
                return (g.Confirmados, falhas);
            }
        }

        /// <summary>
        /// Renomeia parâmetros da família (nome atual -> novo), um por transação. Parâmetros compartilhados
        /// não podem ser renomeados (o nome vem do arquivo de compartilhados). Não chamar com transação aberta.
        /// </summary>
        public static (int, List<string>) RenomearNaFamilia(Document doc, IDictionary<string, string> nomes)
        {
            var fm = doc.FamilyManager;
            var falhas = new List<string>();
            using (var g = new GrupoTransacaoSyncro(doc, "Syncro: Renomear parâmetros"))
            {
                foreach (var kv in nomes)
                {
                    var p = fm.get_Parameter(kv.Key);
                    if (p == null || kv.Key == kv.Value) continue;
                    if (p.IsShared) { falhas.Add($"{kv.Key}: compartilhado não pode ser renomeado (use Tornar da família, ou troque no arquivo de compartilhados)"); continue; }
                    if (!g.Item("Syncro: Renomear " + kv.Key, () => fm.RenameParameter(fm.get_Parameter(kv.Key), kv.Value), out var erro))
                        falhas.Add($"{kv.Key}: {erro}");
                }
                g.Assimilar();
                return (g.Confirmados, falhas);
            }
        }

        /// <summary>
        /// Duplica parâmetros da família: mesmo tipo de dado, grupo, instância/tipo e fórmula; sem fórmula,
        /// copia o valor de cada tipo da família. O nome novo ganha " (cópia)". A cópia é sempre parâmetro
        /// da família (não compartilhado). Um parâmetro por transação. Não chamar com transação aberta.
        /// </summary>
        public static (int, List<string>) DuplicarNaFamilia(Document doc, IEnumerable<string> nomes)
        {
            var fm = doc.FamilyManager;
            var existentes = NomesExistentes(doc);
            var falhas = new List<string>();
            using (var g = new GrupoTransacaoSyncro(doc, "Syncro: Duplicar parâmetros"))
            {
                foreach (var nome in nomes)
                {
                    var p = fm.get_Parameter(nome);
                    if (p == null) continue;
                    var novo = nome + " (cópia)";
                    for (var k = 2; existentes.Contains(novo); k++) novo = $"{nome} (cópia {k})";
                    var nomeNovo = novo;
                    if (g.Item("Syncro: Duplicar " + nome, () =>
                        {
                            var copia = fm.AddParameter(nomeNovo, ParametrosProjeto.GrupoSeguro(p.Definition) ?? GroupTypeId.Data, p.Definition.GetDataType(), p.IsInstance);
                            if (!string.IsNullOrEmpty(p.Formula)) fm.SetFormula(copia, p.Formula);
                            else CopiarValoresPorTipo(fm, p, copia);
                        }, out var erro))
                        existentes.Add(nomeNovo);
                    else falhas.Add($"{nome}: {erro}");
                }
                g.Assimilar();
                return (g.Confirmados, falhas);
            }
        }

        /// <summary>Copia o valor de <paramref name="origem"/> para <paramref name="destino"/> em cada tipo da família.</summary>
        private static void CopiarValoresPorTipo(FamilyManager fm, FamilyParameter origem, FamilyParameter destino)
        {
            var atual = fm.CurrentType;
            foreach (FamilyType tipo in fm.Types)
            {
                if (!tipo.HasValue(origem)) continue;
                fm.CurrentType = tipo;
                switch (origem.StorageType)
                {
                    case StorageType.String: fm.Set(destino, tipo.AsString(origem) ?? ""); break;
                    case StorageType.Integer: fm.Set(destino, tipo.AsInteger(origem) ?? 0); break;
                    case StorageType.Double: fm.Set(destino, tipo.AsDouble(origem) ?? 0); break;
                    case StorageType.ElementId: fm.Set(destino, tipo.AsElementId(origem)); break;
                }
            }
            if (atual != null) fm.CurrentType = atual;
        }

        /// <summary>
        /// Troca parâmetros compartilhados da família por parâmetros da família com o mesmo nome, grupo,
        /// instância/tipo, valores e fórmulas (FamilyManager.ReplaceParameter). Para não esbarrar no nome que
        /// ainda está em uso, troca primeiro para um nome provisório e depois renomeia. Não chamar com transação aberta.
        /// </summary>
        public static (int, List<string>) TornarDaFamilia(Document doc, IEnumerable<string> nomes)
        {
            var fm = doc.FamilyManager;
            var falhas = new List<string>();
            using (var g = new GrupoTransacaoSyncro(doc, "Syncro: Tornar parâmetros da família"))
            {
                foreach (var nome in nomes)
                {
                    var p = fm.get_Parameter(nome);
                    if (p == null) continue;
                    if (!p.IsShared) { falhas.Add($"{nome}: já é parâmetro da família"); continue; }
                    if (!g.Item("Syncro: Tornar da família " + nome, () =>
                        {
                            var provisorio = NomeProvisorio(fm, nome);
                            var novo = fm.ReplaceParameter(p, provisorio, ParametrosProjeto.GrupoSeguro(p.Definition) ?? GroupTypeId.Data, p.IsInstance);
                            fm.RenameParameter(novo, nome);
                        }, out var erro))
                        falhas.Add($"{nome}: {erro}");
                }
                g.Assimilar();
                return (g.Confirmados, falhas);
            }
        }

        /// <summary>
        /// Troca parâmetros da família por compartilhados com o mesmo nome (FamilyManager.ReplaceParameter),
        /// mantendo grupo, instância/tipo, valores e fórmulas. A definição vem do arquivo de compartilhados
        /// configurado, se ele tiver um parâmetro com o mesmo nome e tipo de dado (mantém o GUID da empresa);
        /// senão, de um arquivo temporário criado só para a troca (GUID novo), sem tocar no arquivo da empresa.
        /// O arquivo configurado no Revit é sempre restaurado no fim. Não chamar com transação aberta.
        /// </summary>
        public static (int, List<string>) TornarCompartilhado(Document doc, IEnumerable<string> nomes)
        {
            var app = doc.Application;
            var fm = doc.FamilyManager;
            var falhas = new List<string>();
            var pendentes = new List<FamilyParameter>();
            foreach (var nome in nomes)
            {
                var p = fm.get_Parameter(nome);
                if (p == null) continue;
                if (p.IsShared) { falhas.Add($"{nome}: já é compartilhado"); continue; }
                if (IdsRevit.Valor(p.Id) < 0) { falhas.Add($"{nome}: parâmetro interno do Revit"); continue; }
                pendentes.Add(p);
            }
            if (pendentes.Count == 0) return (0, falhas);

            var arquivoOriginal = app.SharedParametersFilename;
            string temporario = null;
            using (var g = new GrupoTransacaoSyncro(doc, "Syncro: Tornar parâmetros compartilhados"))
            {
                try
                {
                    // 1) Do arquivo da empresa, quando houver definição com o mesmo nome e tipo de dado.
                    var daEmpresa = TemArquivoCompartilhado(app)
                        ? ParametrosProjeto.DefinicoesDoArquivo(app).GroupBy(d => d.Nome, StringComparer.OrdinalIgnoreCase)
                            .ToDictionary(x => x.Key, x => x.First().Definicao, StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, ExternalDefinition>(StringComparer.OrdinalIgnoreCase);
                    var restantes = new List<FamilyParameter>();
                    foreach (var p in pendentes)
                    {
                        var nome = p.Definition.Name;
                        if (daEmpresa.TryGetValue(nome, out var def) && def.GetDataType() == p.Definition.GetDataType())
                            Substituir(g, fm, p, def, falhas);
                        else restantes.Add(p);
                    }
                    if (restantes.Count == 0) { g.Assimilar(); return (g.Confirmados, falhas); }

                    // 2) Os outros, de um arquivo temporário (o Revit só cria compartilhado a partir de um arquivo).
                    temporario = Path.Combine(Path.GetTempPath(), "Syncro_" + Path.GetRandomFileName() + ".txt");
                    File.WriteAllText(temporario, "");
                    app.SharedParametersFilename = temporario;
                    var arquivo = app.OpenSharedParameterFile()
                                  ?? throw new InvalidOperationException("O Revit não abriu o arquivo temporário de compartilhados.");
                    var grupoArquivo = arquivo.Groups.Create("Syncro");
                    foreach (var p in restantes)
                    {
                        ExternalDefinition def;
                        try
                        {
                            var opcoes = new ExternalDefinitionCreationOptions(p.Definition.Name, p.Definition.GetDataType()) { Visible = true, UserModifiable = true };
                            def = (ExternalDefinition)grupoArquivo.Definitions.Create(opcoes);
                        }
                        catch (Exception ex) { falhas.Add($"{p.Definition.Name}: {ex.Message}"); continue; }
                        Substituir(g, fm, p, def, falhas);
                    }
                    g.Assimilar();
                    if (g.Confirmados > 0 && restantes.Count > 0)
                        falhas.Add($"Aviso: {restantes.Count} parâmetro(s) não estavam no arquivo de compartilhados configurado e ganharam GUID novo. Para usar em tabelas e etiquetas de outros projetos, inclua no arquivo da empresa.");
                    return (g.Confirmados, falhas);
                }
                finally
                {
                    // Sempre volta para o arquivo de compartilhados da pessoa e apaga o temporário.
                    try { app.SharedParametersFilename = arquivoOriginal ?? ""; } catch { /* caminho antigo inválido */ }
                    if (temporario != null) { try { File.Delete(temporario); } catch { /* em uso */ } }
                }
            }
        }

        /// <summary>Renomeia para um nome provisório e troca pela definição compartilhada de mesmo nome, numa transação.</summary>
        private static void Substituir(GrupoTransacaoSyncro g, FamilyManager fm, FamilyParameter p, ExternalDefinition def, List<string> falhas)
        {
            var nome = p.Definition.Name;
            if (!g.Item("Syncro: Tornar compartilhado " + nome, () =>
                {
                    var grupo = ParametrosProjeto.GrupoSeguro(p.Definition) ?? GroupTypeId.Data;
                    var instancia = p.IsInstance;
                    fm.RenameParameter(p, NomeProvisorio(fm, nome));
                    fm.ReplaceParameter(p, def, grupo, instancia);
                }, out var erro))
                falhas.Add($"{nome}: {erro}");
        }

        private static string NomeProvisorio(FamilyManager fm, string nome)
        {
            var provisorio = nome + "_SyncroTemp";
            for (var k = 2; fm.get_Parameter(provisorio) != null; k++) provisorio = $"{nome}_SyncroTemp{k}";
            return provisorio;
        }

        /// <summary>Nomes de parâmetros que já existem no documento (família ou projeto).</summary>
        public static HashSet<string> NomesExistentes(Document doc)
        {
            var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (doc.IsFamilyDocument)
            {
                foreach (FamilyParameter p in doc.FamilyManager.Parameters) nomes.Add(p.Definition.Name);
            }
            else
            {
                var it = doc.ParameterBindings.ForwardIterator();
                while (it.MoveNext()) if (it.Key is Definition d) nomes.Add(d.Name);
            }
            return nomes;
        }

        // ------------------------------------------------------------------ criar

        /// <summary>
        /// Cria os parâmetros no documento (projeto ou família). Cada parâmetro numa transação própria:
        /// se um falha, só ele é desfeito e os outros continuam; no fim tudo vira um único Desfazer.
        /// Não chamar com transação aberta. Preenche Situacao de cada linha e devolve quantas foram criadas.
        /// </summary>
        public static int Criar(Document doc, IList<LinhaParametroNovo> linhas)
        {
            var existentes = NomesExistentes(doc);
            var categorias = doc.IsFamilyDocument ? null
                : Revit.Categorias.Vinculaveis(doc).GroupBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.CurrentCultureIgnoreCase);
            var ok = 0;

            using (var grupo = new GrupoTransacaoSyncro(doc, "Syncro: Criar parâmetros"))
            {
                foreach (var l in linhas)
                {
                    if (l.Nome.Length == 0) continue;
                    var jaExiste = existentes.Contains(l.Nome);
                    if (jaExiste && doc.IsFamilyDocument)
                    {
                        l.Situacao = "Já existe";
                        continue;
                    }

                    string situacao = null;
                    var confirmado = grupo.Item("Syncro: Criar " + l.Nome, () =>
                    {
                        situacao = doc.IsFamilyDocument ? CriarNaFamilia(doc, l) : CriarNoProjeto(doc, l, categorias, jaExiste);
                        return !situacao.StartsWith("Erro", StringComparison.Ordinal)
                               && !situacao.StartsWith("Categoria", StringComparison.Ordinal)
                               && !situacao.StartsWith("O Revit", StringComparison.Ordinal);
                    }, out var erro);

                    l.Situacao = confirmado ? situacao : situacao ?? ("Erro: " + erro);
                    if (!confirmado) continue;
                    existentes.Add(l.Nome);
                    ok++;
                }
                grupo.Assimilar();
            }
            return ok;
        }

        /// <summary>Cria um parâmetro na família (dentro da transação do item) e devolve a situação.</summary>
        private static string CriarNaFamilia(Document doc, LinhaParametroNovo l)
        {
            var fm = doc.FamilyManager;
            var tipo = string.IsNullOrEmpty(l.IdTipoDado) ? ParametrosProjeto.TipoPorRotulo(l.TipoDado) : new ForgeTypeId(l.IdTipoDado);
            var grupo = l.IdGrupo != null ? new ForgeTypeId(l.IdGrupo) : ParametrosProjeto.GrupoPorRotulo(l.Grupo);
            FamilyParameter fp;
            if (l.Compartilhado)
            {
                var def = ParametrosProjeto.CriarDefinicao(doc.Application, l.GrupoArquivo, l.Nome, tipo, l.Descricao, l.Visivel, l.Editavel);
                fp = fm.AddParameter(def, grupo, l.Instancia);
            }
            else
            {
                fp = fm.AddParameter(l.Nome, grupo, tipo, l.Instancia);
            }
            return "Criado" + AplicarFormulaEValor(fm, fp, l);
        }

        /// <summary>Cria (ou soma categorias a) um parâmetro de projeto, dentro da transação do item.</summary>
        private static string CriarNoProjeto(Document doc, LinhaParametroNovo l, IDictionary<string, Category> categorias, bool jaExiste)
        {
            var tipo = ParametrosProjeto.TipoPorRotulo(l.TipoDado);
            var grupo = ParametrosProjeto.GrupoPorRotulo(l.Grupo);
            var nomesCat = l.Categorias.Split(';').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            var desconhecidas = nomesCat.Where(c => !categorias.ContainsKey(c)).ToList();
            if (desconhecidas.Count > 0) return "Categoria não encontrada: " + string.Join(", ", desconhecidas);

            var cats = nomesCat.Select(c => categorias[c]).ToList();
            var padrao = false;
            if (cats.Count == 0)
            {
                // Sem categorias: o parâmetro vai para Modelo genérico (o vínculo exige ao menos uma).
                var generico = Category.GetCategory(doc, CategoriaPadrao);
                if (generico == null) return "Categoria não encontrada: Modelo genérico";
                cats.Add(generico);
                padrao = true;
            }

            var def = ParametrosProjeto.CriarDefinicao(doc.Application, l.GrupoArquivo, l.Nome, tipo, l.Descricao, l.Visivel, l.Editavel);
            if (!ParametrosProjeto.Vincular(doc, def, cats, l.Instancia, grupo))
                return "O Revit recusou o vínculo";
            var avisoVariacao = l.Instancia ? ParametrosProjeto.AjustarVariacaoEntreGrupos(doc, def.Name, l.VariarEntreGrupos) : null;

            var situacao = jaExiste ? "Já existe: categorias somadas" : "Criado";
            if (padrao) situacao += " (Modelo genérico)";
            if (avisoVariacao != null) situacao += ", " + avisoVariacao;
            return situacao;
        }

        /// <summary>
        /// Fórmula (vale para todos os tipos) ou valor inicial gravado em cada tipo da família.
        /// Devolve avisos (vazio se tudo certo); o parâmetro continua criado mesmo com aviso.
        /// </summary>
        private static string AplicarFormulaEValor(FamilyManager fm, FamilyParameter fp, LinhaParametroNovo l)
        {
            var avisos = new List<string>();
            if (l.Formula.Length > 0)
            {
                try { fm.SetFormula(fp, l.Formula); }
                catch (Exception ex) { avisos.Add("fórmula recusada (" + ex.Message + ")"); }
            }
            else if (l.Valor.Length > 0)
            {
                var atual = fm.CurrentType;
                if (fm.Types.Size == 0 && atual == null)
                {
                    // Família sem tipos: não cria tipo sozinho; o parâmetro fica criado, sem valor.
                    avisos.Add("valor não gravado (a família não tem tipos)");
                    return ", " + string.Join(", ", avisos);
                }
                var recusados = 0;
                string motivo = null;
                foreach (FamilyType t in fm.Types)
                {
                    try
                    {
                        fm.CurrentType = t;
                        if (fp.StorageType == StorageType.String) fm.Set(fp, l.Valor);
                        else fm.SetValueString(fp, l.Valor);
                    }
                    catch (Exception ex)
                    {
                        recusados++;
                        motivo = ex.Message;
                    }
                }
                if (atual != null) fm.CurrentType = atual;
                if (recusados > 0) avisos.Add($"valor recusado em {recusados} tipo(s) ({motivo})");
            }
            return avisos.Count == 0 ? "" : ", " + string.Join(", ", avisos);
        }

        // ------------------------------------------------------------------ vários .rfa

        /// <summary>
        /// Abre cada .rfa, cria os parâmetros, salva e fecha. Se pedido, recarrega a família no projeto.
        /// Não pode ser chamado com transação aberta.
        /// </summary>
        /// <param name="app">Aplicação do Revit.</param>
        /// <param name="arquivos">Caminhos dos .rfa.</param>
        /// <param name="linhas">Parâmetros a criar.</param>
        /// <param name="recarregarEm">Projeto onde recarregar a família (nulo = não recarregar).</param>
        /// <param name="progresso">Chamado a cada arquivo.</param>
        /// <returns>Uma linha de resultado por arquivo.</returns>
        public static IList<string> AplicarEmArquivos(Application app, IList<string> arquivos, IList<LinhaParametroNovo> linhas,
            Document recarregarEm, Action<int, string> progresso = null)
        {
            var resultado = new List<string>();
            using (new SupressaoAvisosAplicacao(app))
            {
                for (var i = 0; i < arquivos.Count; i++)
                {
                    var caminho = arquivos[i];
                    var nome = Path.GetFileName(caminho);
                    progresso?.Invoke(i + 1, nome);
                    Document fam = null;
                    try
                    {
                        fam = app.OpenDocumentFile(caminho);
                        if (!fam.IsFamilyDocument) { resultado.Add($"{nome}: não é uma família"); continue; }
                        var copia = linhas.Select(Copiar).ToList();
                        var criados = Criar(fam, copia);
                        if (criados > 0) fam.Save();

                        if (recarregarEm != null && criados > 0)
                            fam.LoadFamily(recarregarEm, new OpcoesRecarregar());

                        resultado.Add(ResumoFamilia(nome, criados, copia));
                    }
                    catch (Exception ex)
                    {
                        resultado.Add($"{nome}: erro ao abrir/salvar ({ex.Message})");
                    }
                    finally
                    {
                        try { fam?.Close(false); } catch { /* já fechado */ }
                    }
                }
            }
            return resultado;
        }

        // ------------------------------------------------------------------ famílias do projeto

        /// <summary>Famílias carregáveis do projeto que podem ser editadas (sem as no local e as protegidas).</summary>
        public static IList<Family> FamiliasEditaveis(Document projeto) =>
            new FilteredElementCollector(projeto).OfClass(typeof(Family)).Cast<Family>()
                .Where(f => !f.IsInPlace && f.IsEditable && f.FamilyCategory != null)
                .OrderBy(f => f.FamilyCategory.Name, StringComparer.CurrentCulture).ThenBy(f => f.Name, StringComparer.CurrentCulture)
                .ToList();

        /// <summary>
        /// Cria os parâmetros em famílias carregadas no projeto, sem salvar arquivo: para cada família, abre o
        /// editor (EditFamily), cria os parâmetros, recarrega no projeto sobrescrevendo os valores e fecha sem salvar.
        /// Tudo dentro de um grupo de transações no projeto (um único Desfazer) e com avisos descartados.
        /// Famílias no local e não editáveis são puladas. Não pode ser chamado com transação aberta.
        /// </summary>
        public static IList<string> AplicarEmFamiliasDoProjeto(Document projeto, IList<Family> familias, IList<LinhaParametroNovo> linhas,
            Action<int, string> progresso = null)
        {
            var resultado = new List<string>();
            var recarregadas = 0;
            using (new SupressaoAvisosAplicacao(projeto.Application))
            using (var grupo = new TransactionGroup(projeto, "Syncro: Parâmetros em famílias do projeto"))
            {
                grupo.Start();
                try
                {
                    for (var i = 0; i < familias.Count; i++)
                    {
                        var f = familias[i];
                        var nome = f.Name;
                        progresso?.Invoke(i + 1, nome);
                        if (f.IsInPlace || !f.IsEditable) { resultado.Add($"{nome}: pulada (família no local ou não editável)"); continue; }

                        Document fam = null;
                        try
                        {
                            fam = projeto.EditFamily(f);
                            var copia = linhas.Select(Copiar).ToList();
                            var criados = Criar(fam, copia);
                            if (criados > 0)
                            {
                                fam.LoadFamily(projeto, new OpcoesRecarregar());
                                recarregadas++;
                            }
                            resultado.Add(ResumoFamilia(nome, criados, copia));
                        }
                        catch (Autodesk.Revit.Exceptions.OperationCanceledException)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            resultado.Add($"{nome}: erro ({ex.Message})");
                        }
                        finally
                        {
                            try { fam?.Close(false); } catch { /* já fechado */ }
                        }
                    }
                }
                finally
                {
                    if (grupo.HasStarted() && !grupo.HasEnded())
                    {
                        if (recarregadas > 0) grupo.Assimilate();
                        else grupo.RollBack();
                    }
                }
            }
            return resultado;
        }

        private static string ResumoFamilia(string nome, int criados, IList<LinhaParametroNovo> copia)
        {
            var falhas = copia.Where(c => c.Situacao.StartsWith("Erro", StringComparison.Ordinal)).Select(c => $"{c.Nome}: {c.Situacao}").ToList();
            var existentes = copia.Count(c => c.Situacao.StartsWith("Já existe", StringComparison.Ordinal));
            return $"{nome}: {criados} criado(s)" + (existentes > 0 ? $", {existentes} já existia(m)" : "")
                   + (falhas.Count > 0 ? " · " + string.Join("; ", falhas) : "");
        }

        private static LinhaParametroNovo Copiar(LinhaParametroNovo l) => new LinhaParametroNovo
        {
            Nome = l.Nome, TipoDado = l.TipoDado, Grupo = l.Grupo, Instancia = l.Instancia, Compartilhado = l.Compartilhado,
            GrupoArquivo = l.GrupoArquivo, Categorias = l.Categorias, Formula = l.Formula, Valor = l.Valor,
            Descricao = l.Descricao, Visivel = l.Visivel, Editavel = l.Editavel, VariarEntreGrupos = l.VariarEntreGrupos,
            IdTipoDado = l.IdTipoDado, IdGrupo = l.IdGrupo,
        };

        /// <summary>Ao recarregar: sobrescreve a família e os valores dos parâmetros.</summary>
        private sealed class OpcoesRecarregar : IFamilyLoadOptions
        {
            public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
            {
                overwriteParameterValues = true;
                return true;
            }

            public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
            {
                source = FamilySource.Family;
                overwriteParameterValues = true;
                return true;
            }
        }

        private static string RotuloTipo(ForgeTypeId tipo)
        {
            if (tipo == null || string.IsNullOrEmpty(tipo.TypeId)) return "";
            var conhecido = ParametrosProjeto.TiposDado.FirstOrDefault(t => t.Value == tipo);
            if (conhecido.Key != null) return conhecido.Key;
            try { return LabelUtils.GetLabelForSpec(tipo); }
            catch { return tipo.TypeId; }
        }
    }
}
