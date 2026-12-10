using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;

namespace Syncro.Revit
{
    /// <summary>Resultado de Aplicar.</summary>
    public sealed class ResultadoGestao
    {
        /// <summary>Parâmetros criados.</summary>
        public int Criados { get; set; }

        /// <summary>Parâmetros alterados.</summary>
        public int Modificados { get; set; }

        /// <summary>Parâmetros apagados.</summary>
        public int Apagados { get; set; }

        /// <summary>Problemas (parâmetro: motivo) e avisos.</summary>
        public List<string> Falhas { get; } = new List<string>();

        /// <summary>Linhas novas que não foram criadas (voltam para a grade com o motivo).</summary>
        public List<LinhaParametro> NovosRecusados { get; } = new List<LinhaParametro>();

        /// <summary>Resumo de uma linha.</summary>
        public string Resumo => $"{Criados} criado(s), {Modificados} alterado(s), {Apagados} apagado(s)" + (Falhas.Count > 0 ? $", {Falhas.Count} aviso(s)" : "");
    }

    /// <summary>
    /// Leitura dos parâmetros do documento (projeto ou família) para a grade do Gerenciar parâmetros e
    /// aplicação das edições pendentes: apagar, alterar e criar, um parâmetro por transação dentro de um grupo
    /// (erro num parâmetro desfaz só ele), tudo num único Desfazer.
    /// </summary>
    public static class GestaoParametros
    {
        /// <summary>Prefixo do nome de parâmetro novo.</summary>
        public const string PrefixoNovo = "CA_Parâmetro ";

        // ================================================================= ler

        /// <summary>Parâmetros do documento como linhas da grade (já fixadas como "lidas do modelo").</summary>
        public static List<LinhaParametro> Ler(Document doc)
        {
            CatalogoParametros.Garantir();
            var lista = doc.IsFamilyDocument ? LerFamilia(doc) : LerProjeto(doc);
            foreach (var l in lista) l.FixarOriginal();
            return lista.OrderBy(l => l.Interno).ThenBy(l => l.Nome, StringComparer.CurrentCulture).ToList();
        }

        private static List<LinhaParametro> LerFamilia(Document doc)
        {
            var fm = doc.FamilyManager;
            var tipoAtual = fm.CurrentType;
            var lista = new List<LinhaParametro>();
            foreach (FamilyParameter p in fm.Parameters)
            {
                var def = p.Definition;
                var interno = IdsRevit.Valor(p.Id) < 0;
                var (rotulo, disciplina) = CatalogoParametros.Descrever(TipoSeguro(def));
                var l = new LinhaParametro
                {
                    EmFamilia = true,
                    Nome = def.Name,
                    Origem = interno ? OrigemParametro.Incorporado : p.IsShared ? OrigemParametro.Compartilhado : OrigemParametro.Familia,
                    Guid = p.IsShared ? p.GUID.ToString() : "",
                    Grupo = CatalogoParametros.RotuloGrupo(CatalogoParametros.IdGrupo(def)),
                    Instancia = p.IsInstance,
                    Formula = p.Formula ?? "",
                    Valor = EdicaoValores.TextoFamilia(tipoAtual, p),
                    SomenteLeitura = p.IsReadOnly,
                    Relatorio = p.IsReporting,
                    IdTipoDado = TipoSeguro(def)?.TypeId ?? "",
                    IdElemento = IdsRevit.Valor(p.Id),
                };
                DefinirTipo(l, disciplina, rotulo);
                lista.Add(l);
            }
            return lista;
        }

        private static List<LinhaParametro> LerProjeto(Document doc)
        {
            var lista = new List<LinhaParametro>();
            var it = doc.ParameterBindings.ForwardIterator();
            while (it.MoveNext())
            {
                if (!(it.Key is InternalDefinition def) || !(it.Current is ElementBinding vinculo)) continue;
                var compartilhado = doc.GetElement(def.Id) as SharedParameterElement;
                var cats = new List<string>();
                foreach (Category c in vinculo.Categories) cats.Add(c.Name);
                var (rotulo, disciplina) = CatalogoParametros.Descrever(TipoSeguro(def));
                var l = new LinhaParametro
                {
                    EmFamilia = false,
                    Nome = def.Name,
                    Origem = compartilhado != null ? OrigemParametro.Compartilhado : OrigemParametro.Projeto,
                    Guid = compartilhado?.GuidValue.ToString() ?? "",
                    Grupo = CatalogoParametros.RotuloGrupo(CatalogoParametros.IdGrupo(def)),
                    Instancia = vinculo is InstanceBinding,
                    Categorias = string.Join("; ", cats.OrderBy(c => c, StringComparer.CurrentCulture)),
                    VariarEntreGrupos = def.VariesAcrossGroups,
                    IdElemento = IdsRevit.Valor(def.Id),
                    UniqueId = doc.GetElement(def.Id)?.UniqueId ?? "",
                    IdTipoDado = TipoSeguro(def)?.TypeId ?? "",
                };
                DefinirTipo(l, disciplina, rotulo);
                lista.Add(l);
            }
            return lista;
        }

        /// <summary>Preenche disciplina e tipo sem disparar a troca automática de tipo da disciplina.</summary>
        private static void DefinirTipo(LinhaParametro l, string disciplina, string rotulo)
        {
            var id = l.IdTipoDado;
            l.Disciplina = disciplina;
            l.TipoDado = rotulo;
            l.IdTipoDado = id;
        }

        private static ForgeTypeId TipoSeguro(Definition d)
        {
            try { return d?.GetDataType(); }
            catch { return null; }
        }

        // ================================================================= linhas novas

        /// <summary>Próximo nome livre "CA_Parâmetro 001", "CA_Parâmetro 002"...</summary>
        public static string NomeNovo(IEnumerable<string> usados)
        {
            var nomes = new HashSet<string>(usados, StringComparer.OrdinalIgnoreCase);
            for (var i = 1; ; i++)
            {
                var nome = PrefixoNovo + i.ToString("000", CultureInfo.InvariantCulture);
                if (!nomes.Contains(nome)) return nome;
            }
        }

        /// <summary>Nome livre para a cópia: "Nome Cópia 01", "Nome Cópia 02"...</summary>
        public static string NomeCopia(string nome, IEnumerable<string> usados)
        {
            var nomes = new HashSet<string>(usados, StringComparer.OrdinalIgnoreCase);
            for (var k = 1; ; k++)
            {
                var novo = $"{nome} Cópia {k:00}";
                if (!nomes.Contains(novo)) return novo;
            }
        }

        /// <summary>Nome livre a partir de um nome que já existe: "Nome 001", "Nome 002"...</summary>
        public static string NomeLivre(string nome, IEnumerable<string> usados)
        {
            var nomes = new HashSet<string>(usados, StringComparer.OrdinalIgnoreCase);
            if (!nomes.Contains(nome)) return nome;
            for (var k = 1; ; k++)
            {
                var novo = $"{nome} {k:000}";
                if (!nomes.Contains(novo)) return novo;
            }
        }

        /// <summary>
        /// Grupo sugerido para um tipo de dado (ao importar do arquivo de compartilhados): texto em Texto,
        /// medidas geométricas em Cotas, área e volume em Resultados de análise, URL em Dados de identidade,
        /// material em Materiais e acabamentos, imagem em Gráficos; o resto em Outros.
        /// </summary>
        public static string GrupoSugerido(string idTipo)
        {
            ForgeTypeId g = null;
            if (idTipo == SpecTypeId.String.Text.TypeId || idTipo == SpecTypeId.String.MultilineText.TypeId) g = GroupTypeId.Text;
            else if (idTipo == SpecTypeId.Length.TypeId || idTipo == SpecTypeId.Angle.TypeId || idTipo == SpecTypeId.Slope.TypeId) g = GroupTypeId.Geometry;
            else if (idTipo == SpecTypeId.Area.TypeId || idTipo == SpecTypeId.Volume.TypeId) g = GroupTypeId.AnalysisResults;
            else if (idTipo == SpecTypeId.String.Url.TypeId) g = GroupTypeId.IdentityData;
            else if (idTipo == SpecTypeId.Reference.Material.TypeId) g = GroupTypeId.Materials;
            else if (idTipo == SpecTypeId.Reference.Image.TypeId) g = GroupTypeId.Graphics;
            return CatalogoParametros.RotuloGrupo(g?.TypeId ?? "");
        }

        /// <summary>Linha nova com os padrões: texto, comum, grupo Outros, instância.</summary>
        public static LinhaParametro LinhaNova(bool familia, string nome)
        {
            CatalogoParametros.Garantir();
            var l = new LinhaParametro
            {
                EmFamilia = familia,
                Novo = true,
                Nome = nome,
                Origem = familia ? OrigemParametro.Familia : OrigemParametro.Compartilhado,
                Grupo = CatalogoParametros.RotuloOutros,
                Instancia = true,
            };
            var texto = CatalogoParametros.Descrever(SpecTypeId.String.Text);
            l.Disciplina = texto.disciplina;
            l.TipoDado = texto.rotulo;
            l.IdTipoDado = SpecTypeId.String.Text.TypeId;
            return l;
        }

        /// <summary>Linha nova a partir de uma definição do arquivo de compartilhados (Importar parâmetros compartilhados).</summary>
        public static LinhaParametro LinhaDeDefinicao(bool familia, InfoDefinicaoCompartilhada d)
        {
            var l = LinhaNova(familia, d.Nome);
            l.Origem = OrigemParametro.Compartilhado;
            l.Guid = d.Definicao.GUID.ToString();
            l.GrupoArquivo = d.GrupoArquivo;
            var (rotulo, disciplina) = CatalogoParametros.Descrever(TipoSeguro(d.Definicao));
            l.IdTipoDado = TipoSeguro(d.Definicao)?.TypeId ?? l.IdTipoDado;
            DefinirTipo(l, disciplina, rotulo);
            l.Grupo = GrupoSugerido(l.IdTipoDado);
            l.Situacao = "Do arquivo de compartilhados (" + d.GrupoArquivo + ")";
            return l;
        }

        /// <summary>Confere as linhas antes de aplicar; devolve os problemas (vazio = pode aplicar).</summary>
        public static List<string> Validar(IList<LinhaParametro> linhas)
        {
            var problemas = new List<string>();
            var ativos = linhas.Where(l => !l.Apagar).ToList();
            foreach (var g in ativos.GroupBy(l => l.Nome, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1 && g.Any(x => x.Novo || x.NomeMudou)))
                problemas.Add($"\"{g.Key}\" aparece {g.Count()} vezes");
            foreach (var l in ativos.Where(l => l.Novo || l.NomeMudou))
            {
                if (l.Nome.Length == 0) problemas.Add("Há parâmetro sem nome");
                else if (l.Nome.IndexOfAny(new[] { '{', '}', '[', ']', ':', '|', ';', '<', '>', '?', '`', '~' }) >= 0)
                    problemas.Add($"\"{l.Nome}\": caractere não aceito pelo Revit");
            }
            foreach (var l in ativos.Where(l => l.Novo && string.IsNullOrEmpty(l.IdTipoDado)))
                problemas.Add($"\"{l.Nome}\": escolha o tipo de parâmetro");
            return problemas;
        }

        // ================================================================= aplicar

        /// <summary>
        /// Aplica as edições pendentes: apaga, altera e cria. Uma transação por parâmetro dentro de um grupo e um
        /// único Desfazer. Definições compartilhadas novas vêm do arquivo da empresa (mesmo GUID ou mesmo nome e tipo)
        /// ou de um arquivo temporário, e o arquivo de compartilhados configurado no Revit volta no fim.
        /// Não chamar com transação aberta.
        /// </summary>
        public static ResultadoGestao Aplicar(Document doc, IList<LinhaParametro> linhas)
        {
            var r = new ResultadoGestao();
            var familia = doc.IsFamilyDocument;
            var apagar = linhas.Where(l => l.Apagar && !l.Novo && l.PodeApagar).ToList();
            var alterar = linhas.Where(l => !l.Novo && !l.Apagar && l.Modificado).ToList();
            var criar = linhas.Where(l => l.Novo && !l.Apagar).ToList();
            if (apagar.Count + alterar.Count + criar.Count == 0) return r;

            var app = doc.Application;
            var arquivoOriginal = app.SharedParametersFilename;
            var definicoes = new FonteDefinicoes(app);
            using (var g = new GrupoTransacaoSyncro(doc, "Syncro: Gerenciar parâmetros"))
            {
                try
                {
                    foreach (var l in apagar)
                    {
                        var ok = g.Item("Syncro: Apagar " + l.NomeOriginal, () => familia ? ApagarFamilia(doc, l) : doc.Delete(IdsRevit.Criar(l.IdElemento)).Count > 0, out var erro);
                        if (ok) r.Apagados++;
                        else r.Falhas.Add($"{l.NomeOriginal}: não apagado ({erro ?? "o Revit não deixou"})");
                    }

                    foreach (var l in alterar)
                    {
                        string aviso = null;
                        var ok = g.Item("Syncro: Alterar " + l.NomeOriginal, () =>
                        {
                            aviso = familia ? AlterarFamilia(doc, l) : AlterarProjeto(doc, l);
                            return true;
                        }, out var erro);
                        if (ok) r.Modificados++;
                        else r.Falhas.Add($"{l.NomeOriginal}: não alterado ({erro})");
                        if (ok && !string.IsNullOrEmpty(aviso)) r.Falhas.Add($"{l.Nome}: {aviso}");
                    }

                    // Primeiro as que usam o arquivo da empresa (ou não são compartilhadas); depois as que precisam do temporário.
                    var ordem = criar.OrderBy(l => definicoes.PrecisaTemporario(l, familia)).ToList();
                    foreach (var l in ordem)
                    {
                        string aviso = null;
                        var ok = g.Item("Syncro: Criar " + l.Nome, () =>
                        {
                            aviso = familia ? CriarFamilia(doc, l, definicoes) : CriarProjeto(doc, l, definicoes);
                            return true;
                        }, out var erro);
                        if (ok)
                        {
                            r.Criados++;
                            if (!string.IsNullOrEmpty(aviso)) r.Falhas.Add($"{l.Nome}: {aviso}");
                        }
                        else
                        {
                            l.Situacao = "Erro: " + erro;
                            r.NovosRecusados.Add(l);
                            r.Falhas.Add($"{l.Nome}: não criado ({erro})");
                        }
                    }
                    g.Assimilar();
                }
                finally
                {
                    if (definicoes.UsouTemporario)
                    {
                        try { app.SharedParametersFilename = arquivoOriginal ?? ""; } catch { /* caminho antigo inválido */ }
                        definicoes.ApagarTemporario();
                    }
                }
            }
            if (definicoes.CriadasNoTemporario > 0)
                r.Falhas.Add($"Aviso: {definicoes.CriadasNoTemporario} parâmetro(s) compartilhado(s) não estavam no arquivo de compartilhados configurado e ganharam GUID novo.");
            return r;
        }

        // ------------------------------------------------------------------ família

        private static bool ApagarFamilia(Document doc, LinhaParametro l)
        {
            var fm = doc.FamilyManager;
            var p = fm.get_Parameter(l.NomeOriginal);
            if (p == null) return false;
            fm.RemoveParameter(p);
            return true;
        }

        private static string AlterarFamilia(Document doc, LinhaParametro l)
        {
            var fm = doc.FamilyManager;
            var p = fm.get_Parameter(l.NomeOriginal) ?? throw new InvalidOperationException("parâmetro não existe mais");
            if (l.NomeMudou)
            {
                if (p.IsShared) throw new InvalidOperationException("compartilhado não pode ser renomeado");
                fm.RenameParameter(p, l.Nome);
            }
            if (l.GrupoMudou && p.Definition is InternalDefinition def)
                def.SetGroupTypeId(CatalogoParametros.Grupo(CatalogoParametros.GrupoPorRotulo(l.Grupo).Id));
            if (l.VinculoMudou)
            {
                if (l.Instancia) fm.MakeInstance(p);
                else fm.MakeType(p);
            }
            if (l.FormulaMudou) fm.SetFormula(p, l.Formula.Length == 0 ? null : l.Formula);
            return l.ValorMudou ? GravarValorEmTodosOsTipos(doc, p, l.Valor) : null;
        }

        private static string CriarFamilia(Document doc, LinhaParametro l, FonteDefinicoes definicoes)
        {
            var fm = doc.FamilyManager;
            var grupo = CatalogoParametros.Grupo(CatalogoParametros.GrupoPorRotulo(l.Grupo).Id);
            if (fm.get_Parameter(l.Nome) != null) throw new InvalidOperationException("já existe um parâmetro com esse nome");
            FamilyParameter p;
            if (l.Origem == OrigemParametro.Compartilhado)
                p = fm.AddParameter(definicoes.Obter(l), grupo, l.Instancia);
            else
                p = fm.AddParameter(l.Nome, grupo, new ForgeTypeId(l.IdTipoDado), l.Instancia);

            if (l.Formula.Length > 0)
            {
                try { fm.SetFormula(p, l.Formula); }
                catch (Exception ex) { return "criado, mas a fórmula foi recusada (" + ex.Message + ")"; }
                return null;
            }
            return l.Valor.Length > 0 ? GravarValorEmTodosOsTipos(doc, p, l.Valor) : null;
        }

        /// <summary>Grava o mesmo valor em cada tipo da família (tipo atual = cada tipo) e volta o tipo ativo. Devolve aviso ou nulo.</summary>
        private static string GravarValorEmTodosOsTipos(Document doc, FamilyParameter p, string valor)
        {
            var fm = doc.FamilyManager;
            var atual = fm.CurrentType;
            if (fm.Types.Size == 0 && atual == null) return "valor não gravado (a família não tem tipos)";
            var recusados = 0;
            foreach (FamilyType t in fm.Types)
            {
                try
                {
                    fm.CurrentType = t;
                    if (!EdicaoValores.GravarFamilia(doc, fm, p, valor)) recusados++;
                }
                catch { recusados++; }
            }
            if (atual != null) fm.CurrentType = atual;
            return recusados > 0 ? $"valor \"{valor}\" recusado em {recusados} tipo(s)" : null;
        }

        // ------------------------------------------------------------------ projeto

        private static string AlterarProjeto(Document doc, LinhaParametro l)
        {
            var def = DefinicaoProjeto(doc, l) ?? throw new InvalidOperationException("parâmetro não existe mais");
            string aviso = null;
            if (l.GrupoMudou || l.VinculoMudou || l.CategoriasMudaram)
            {
                var conjunto = ConjuntoCategorias(doc, l.Categorias, out var desconhecidas);
                if (desconhecidas.Count > 0) throw new InvalidOperationException("categoria não encontrada: " + string.Join(", ", desconhecidas));
                if (conjunto.IsEmpty) throw new InvalidOperationException("o parâmetro precisa de ao menos uma categoria");
                var app = doc.Application;
                ElementBinding vinculo = l.Instancia ? (ElementBinding)app.Create.NewInstanceBinding(conjunto) : app.Create.NewTypeBinding(conjunto);
                var grupo = CatalogoParametros.Grupo(CatalogoParametros.GrupoPorRotulo(l.Grupo).Id);
                if (!doc.ParameterBindings.ReInsert(def, vinculo, grupo)) throw new InvalidOperationException("o Revit recusou o novo vínculo");
            }
            if (l.Instancia && (l.VariacaoMudou || l.VinculoMudou)) aviso = ParametrosProjeto.AjustarVariacaoEntreGrupos(doc, def.Name, l.VariarEntreGrupos);
            return aviso;
        }

        private static string CriarProjeto(Document doc, LinhaParametro l, FonteDefinicoes definicoes)
        {
            var conjunto = ConjuntoCategorias(doc, l.Categorias, out var desconhecidas);
            if (desconhecidas.Count > 0) throw new InvalidOperationException("categoria não encontrada: " + string.Join(", ", desconhecidas));
            var aviso = new List<string>();
            if (conjunto.IsEmpty)
            {
                // Sem categorias: vai para Modelo genérico (o vínculo exige ao menos uma).
                var generico = Category.GetCategory(doc, CriacaoParametros.CategoriaPadrao)
                               ?? throw new InvalidOperationException("categoria Modelo genérico não encontrada");
                conjunto.Insert(generico);
                aviso.Add("sem categorias: vinculado a " + generico.Name);
            }
            var def = definicoes.Obter(l);
            var app = doc.Application;
            ElementBinding vinculo = l.Instancia ? (ElementBinding)app.Create.NewInstanceBinding(conjunto) : app.Create.NewTypeBinding(conjunto);
            var grupo = CatalogoParametros.Grupo(CatalogoParametros.GrupoPorRotulo(l.Grupo).Id);
            if (!doc.ParameterBindings.Insert(def, vinculo, grupo)) throw new InvalidOperationException("o Revit recusou o vínculo (já existe parâmetro com esse nome?)");
            if (l.Instancia)
            {
                var v = ParametrosProjeto.AjustarVariacaoEntreGrupos(doc, def.Name, l.VariarEntreGrupos);
                if (v != null) aviso.Add(v);
            }
            return aviso.Count == 0 ? null : string.Join(", ", aviso);
        }

        private static InternalDefinition DefinicaoProjeto(Document doc, LinhaParametro l)
        {
            if (l.IdElemento != 0 && doc.GetElement(IdsRevit.Criar(l.IdElemento)) is ParameterElement pe) return pe.GetDefinition();
            var it = doc.ParameterBindings.ForwardIterator();
            while (it.MoveNext())
                if (it.Key is InternalDefinition d && d.Name == l.NomeOriginal) return d;
            return null;
        }

        /// <summary>Categorias vinculáveis do projeto pelo nome ("; " entre nomes).</summary>
        public static CategorySet ConjuntoCategorias(Document doc, string nomes, out List<string> desconhecidas)
        {
            var porNome = Revit.Categorias.Vinculaveis(doc).GroupBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First(), StringComparer.CurrentCultureIgnoreCase);
            var conjunto = doc.Application.Create.NewCategorySet();
            desconhecidas = new List<string>();
            foreach (var nome in (nomes ?? "").Split(';').Select(s => s.Trim()).Where(s => s.Length > 0))
            {
                if (porNome.TryGetValue(nome, out var c)) conjunto.Insert(c);
                else desconhecidas.Add(nome);
            }
            return conjunto;
        }

        // ------------------------------------------------------------------ definições compartilhadas

        /// <summary>
        /// De onde vêm as definições compartilhadas das linhas novas: do arquivo configurado (pelo GUID, ou pelo nome
        /// com o mesmo tipo de dado) ou, se não houver, de um arquivo temporário aberto só para esta aplicação.
        /// </summary>
        private sealed class FonteDefinicoes
        {
            private readonly Autodesk.Revit.ApplicationServices.Application _app;
            private readonly List<ExternalDefinition> _daEmpresa = new List<ExternalDefinition>();
            private string _temporario;
            private DefinitionGroup _grupoTemporario;

            public FonteDefinicoes(Autodesk.Revit.ApplicationServices.Application app)
            {
                _app = app;
                if (!CriacaoParametros.TemArquivoCompartilhado(app)) return;
                try
                {
                    var arquivo = app.OpenSharedParameterFile();
                    if (arquivo == null) return;
                    foreach (DefinitionGroup g in arquivo.Groups)
                        foreach (Definition d in g.Definitions)
                            if (d is ExternalDefinition ed) _daEmpresa.Add(ed);
                }
                catch { /* arquivo inválido: tudo vai para o temporário */ }
            }

            public bool UsouTemporario => _temporario != null;

            public int CriadasNoTemporario { get; private set; }

            public bool PrecisaTemporario(LinhaParametro l, bool familia) =>
                (l.Origem == OrigemParametro.Compartilhado || !familia) && DaEmpresa(l) == null;

            private ExternalDefinition DaEmpresa(LinhaParametro l)
            {
                if (System.Guid.TryParse(l.Guid, out var guid))
                {
                    var porGuid = _daEmpresa.FirstOrDefault(d => d.GUID == guid);
                    if (porGuid != null) return porGuid;
                }
                return _daEmpresa.FirstOrDefault(d => string.Equals(d.Name, l.Nome, StringComparison.OrdinalIgnoreCase)
                                                      && TipoSeguro(d)?.TypeId == l.IdTipoDado);
            }

            public ExternalDefinition Obter(LinhaParametro l)
            {
                var daEmpresa = _temporario == null ? DaEmpresa(l) : null;
                if (daEmpresa != null)
                {
                    if (!string.Equals(daEmpresa.Name, l.Nome, StringComparison.Ordinal))
                        throw new InvalidOperationException($"no arquivo de compartilhados o nome é \"{daEmpresa.Name}\"");
                    return daEmpresa;
                }

                if (_grupoTemporario == null)
                {
                    _temporario = Path.Combine(Path.GetTempPath(), "Syncro_" + Path.GetRandomFileName() + ".txt");
                    File.Create(_temporario).Close();
                    _app.SharedParametersFilename = _temporario;
                    var arquivo = _app.OpenSharedParameterFile() ?? throw new InvalidOperationException("o Revit não abriu o arquivo temporário de compartilhados");
                    _grupoTemporario = arquivo.Groups.Create("Syncro");
                }
                var opcoes = new ExternalDefinitionCreationOptions(l.Nome, new ForgeTypeId(l.IdTipoDado)) { Visible = true, UserModifiable = true };
                if (System.Guid.TryParse(l.Guid, out var guid)) opcoes.GUID = guid;
                var def = (ExternalDefinition)_grupoTemporario.Definitions.Create(opcoes);
                CriadasNoTemporario++;
                return def;
            }

            public void ApagarTemporario()
            {
                try { if (_temporario != null) File.Delete(_temporario); } catch { /* em uso */ }
            }
        }
    }
}
