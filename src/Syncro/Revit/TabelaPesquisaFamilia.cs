using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Syncro.Nucleo.Hierarquia;
using Syncro.Nucleo.TabelaPesquisa;

namespace Syncro.Revit
{
    /// <summary>Parâmetro da família, do ponto de vista da tabela de pesquisa.</summary>
    public sealed class InfoParametroTabela
    {
        /// <summary>Nome.</summary>
        public string Nome { get; set; }

        /// <summary>Guarda texto (a busca devolve "NF" quando não acha).</summary>
        public bool EhTexto { get; set; }

        /// <summary>Parâmetro de instância.</summary>
        public bool Instancia { get; set; }

        /// <summary>Fórmula atual (vazio se não tiver).</summary>
        public string Formula { get; set; }
    }

    /// <summary>Estado da família aberta para a ferramenta Adicionar tabela de pesquisa.</summary>
    public sealed class EstadoFamiliaTabela
    {
        /// <summary>O documento é uma família no editor de famílias.</summary>
        public bool EhFamilia { get; set; }

        /// <summary>Nome da família.</summary>
        public string Nome { get; set; }

        /// <summary>Categoria da família.</summary>
        public string Categoria { get; set; }

        /// <summary>Parâmetros da família por nome.</summary>
        public Dictionary<string, InfoParametroTabela> Parametros { get; } = new Dictionary<string, InfoParametroTabela>(StringComparer.Ordinal);

        /// <summary>Tipos que a família já tem.</summary>
        public HashSet<string> Tipos { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Tabelas de pesquisa já carregadas na família.</summary>
        public List<string> Tabelas { get; } = new List<string>();

        /// <summary>Valor de CA_Ordem (fórmula ou valor do tipo atual).</summary>
        public string Ordem { get; set; }
    }

    /// <summary>O que fazer ao adicionar a tabela.</summary>
    public sealed class OpcoesTabelaPesquisa
    {
        /// <summary>Criar um tipo para cada nome da coluna 0.</summary>
        public bool CriarTipos { get; set; } = true;

        /// <summary>Gravar em cada tipo o valor da chave (coluna 1).</summary>
        public bool PreencherChave { get; set; } = true;

        /// <summary>Parâmetros que recebem a fórmula size_lookup.</summary>
        public List<string> Formulas { get; set; } = new List<string>();

        /// <summary>Gravar a fórmula de CA_Alimentação (quando a regra vale).</summary>
        public bool Alimentacao { get; set; }
    }

    /// <summary>Uma linha do resultado (tabela, tipo ou parâmetro).</summary>
    public sealed class ResultadoTabela
    {
        /// <summary>"tabela", "tipo" ou "parametro".</summary>
        public string Alvo { get; set; }

        /// <summary>Nome do tipo ou do parâmetro.</summary>
        public string Nome { get; set; }

        /// <summary>O que aconteceu.</summary>
        public string Situacao { get; set; }

        /// <summary>Falso quando deu problema.</summary>
        public bool Ok { get; set; }
    }

    /// <summary>
    /// Adiciona uma tabela de pesquisa (lookup table) à família aberta, como a rotina Dynamo ADD LOOKUP TABLE:
    /// importa o CSV, cria os tipos, grava a chave em cada tipo e as fórmulas size_lookup nos parâmetros.
    /// </summary>
    public static class TabelaPesquisaFamilia
    {
        /// <summary>Lê o estado da família (sem transação).</summary>
        public static EstadoFamiliaTabela Ler(Document doc)
        {
            var e = new EstadoFamiliaTabela { Nome = doc?.Title ?? "" };
            if (doc == null || !doc.IsFamilyDocument) return e;
            e.EhFamilia = true;
            try { e.Categoria = doc.OwnerFamily?.FamilyCategory?.Name ?? ""; } catch { e.Categoria = ""; }

            var fm = doc.FamilyManager;
            foreach (FamilyParameter p in fm.Parameters)
            {
                var info = new InfoParametroTabela
                {
                    Nome = p.Definition.Name,
                    EhTexto = EhTexto(p),
                    Instancia = p.IsInstance,
                    Formula = p.Formula ?? "",
                };
                if (!e.Parametros.ContainsKey(info.Nome)) e.Parametros[info.Nome] = info;
                if (info.Nome == "CA_Ordem")
                    e.Ordem = info.Formula.Length > 0 ? FormulasHierarquia.ValorDaFormula(info.Formula) : ValorTexto(fm, p);
            }
            foreach (FamilyType t in fm.Types) e.Tipos.Add(t.Name);

            try
            {
                var gestor = FamilySizeTableManager.GetFamilySizeTableManager(doc, doc.OwnerFamily.Id);
                if (gestor != null) e.Tabelas.AddRange(gestor.GetAllSizeTableNames());
            }
            catch { /* família sem gerenciador de tabelas */ }
            return e;
        }

        /// <summary>
        /// Importa a tabela e aplica o que as opções pedem, numa transação só ("Syncro: Adicionar tabela de pesquisa").
        /// Se a importação falhar, nada é alterado. Problemas em tipos e parâmetros não impedem os outros.
        /// </summary>
        public static List<ResultadoTabela> Aplicar(Document doc, string caminhoCsv, TabelaPesquisaCsv tabela, OpcoesTabelaPesquisa opcoes, RegraAlimentacao alimentacao)
        {
            if (doc == null || !doc.IsFamilyDocument) throw new InvalidOperationException("Abra a família no editor de famílias do Revit.");
            var resultados = new List<ResultadoTabela>();
            var fm = doc.FamilyManager;

            using (var t = new TransacaoSyncro(doc, "Syncro: Adicionar tabela de pesquisa"))
            {
                t.Start();

                // 1. Tabela
                var familia = doc.OwnerFamily.Id;
                FamilySizeTableManager.CreateFamilySizeTableManager(doc, familia);
                var gestor = FamilySizeTableManager.GetFamilySizeTableManager(doc, familia)
                             ?? throw new InvalidOperationException("O Revit não liberou o gerenciador de tabelas de pesquisa desta família.");
                var substituiu = gestor.HasSizeTable(tabela.Nome);
                var erro = new FamilySizeTableErrorInfo();
                if (!gestor.ImportSizeTable(doc, caminhoCsv, erro))
                {
                    t.RollBack();
                    throw new InvalidOperationException("O Revit recusou o CSV: " + DescreverErro(erro));
                }
                resultados.Add(new ResultadoTabela { Alvo = "tabela", Nome = tabela.Nome, Ok = true, Situacao = substituiu ? "Tabela substituída" : "Tabela importada" });

                var parametros = new Dictionary<string, FamilyParameter>(StringComparer.Ordinal);
                foreach (FamilyParameter p in fm.Parameters)
                    if (!parametros.ContainsKey(p.Definition.Name)) parametros[p.Definition.Name] = p;

                // 2. Tipos e valor da chave
                var tiposTabela = tabela.Tipos();
                var tiposFamilia = new Dictionary<string, FamilyType>(StringComparer.Ordinal);
                foreach (FamilyType ft in fm.Types) tiposFamilia[ft.Name] = ft;
                var chave = tabela.Chave;
                parametros.TryGetValue(chave.Nome, out var paramChave);
                FamilyType ultimo = null;

                foreach (var tipo in tiposTabela)
                {
                    var r = new ResultadoTabela { Alvo = "tipo", Nome = tipo.Nome, Ok = true };
                    resultados.Add(r);
                    if (!tiposFamilia.TryGetValue(tipo.Nome, out var ft))
                    {
                        if (!opcoes.CriarTipos)
                        {
                            r.Situacao = "Não criado (opção desligada)";
                            continue;
                        }
                        try
                        {
                            ft = fm.NewType(tipo.Nome);
                            tiposFamilia[tipo.Nome] = ft;
                            r.Situacao = "Criado";
                        }
                        catch (Exception ex)
                        {
                            r.Ok = false;
                            r.Situacao = "Não criado: " + ex.Message;
                            continue;
                        }
                    }
                    else r.Situacao = "Já existia";

                    ultimo = ft;
                    if (!opcoes.PreencherChave) continue;
                    if (paramChave == null)
                    {
                        r.Situacao += $"; {chave.Nome} não existe na família";
                        continue;
                    }
                    if (!string.IsNullOrEmpty(paramChave.Formula))
                    {
                        r.Ok = false;
                        r.Situacao += $"; {chave.Nome} tem fórmula, chave não gravada";
                        continue;
                    }
                    try
                    {
                        fm.CurrentType = ft;
                        Gravar(fm, paramChave, tipo.ValorChave, chave.Unidade);
                        r.Situacao += $"; {chave.Nome} = {tipo.ValorChave}";
                    }
                    catch (Exception ex)
                    {
                        r.Ok = false;
                        r.Situacao += $"; chave não gravada: {ex.Message}";
                    }
                }
                if (ultimo != null) fm.CurrentType = ultimo;

                // 3. Fórmulas size_lookup
                foreach (var nome in opcoes.Formulas ?? new List<string>())
                {
                    var col = tabela.Colunas.FirstOrDefault(c => c.Nome == nome);
                    var r = new ResultadoTabela { Alvo = "parametro", Nome = nome, Ok = true };
                    resultados.Add(r);
                    if (col == null || col == chave)
                    {
                        r.Ok = false;
                        r.Situacao = col == null ? "Não está na tabela" : "É a chave da busca: não recebe fórmula";
                        continue;
                    }
                    if (!parametros.TryGetValue(nome, out var p))
                    {
                        r.Ok = false;
                        r.Situacao = "Não existe na família";
                        continue;
                    }
                    var formula = FormulasTabela.Busca(tabela.Nome, nome, chave.Nome, EhTexto(p));
                    try
                    {
                        if (!string.Equals(p.Formula ?? "", formula, StringComparison.Ordinal)) fm.SetFormula(p, formula);
                        r.Situacao = "Fórmula gravada";
                    }
                    catch (Exception ex)
                    {
                        r.Ok = false;
                        r.Situacao = "Fórmula recusada: " + ex.Message;
                    }
                }

                // 4. CA_Alimentação
                if (opcoes.Alimentacao && alimentacao != null && alimentacao.Aplica)
                {
                    var r = new ResultadoTabela { Alvo = "parametro", Nome = FormulasTabela.ParametroAlimentacao, Ok = true };
                    resultados.Add(r);
                    if (!parametros.TryGetValue(FormulasTabela.ParametroAlimentacao, out var p))
                    {
                        r.Ok = false;
                        r.Situacao = "Não existe na família";
                    }
                    else
                    {
                        try
                        {
                            fm.SetFormula(p, alimentacao.Formula);
                            r.Situacao = "Fórmula de alimentação gravada";
                        }
                        catch (Exception ex)
                        {
                            r.Ok = false;
                            r.Situacao = "Fórmula recusada: " + ex.Message;
                        }
                    }
                }

                t.Commit();
            }
            return resultados;
        }

        /// <summary>Grava o valor da tabela no parâmetro do tipo atual, convertendo a unidade do cabeçalho.</summary>
        private static void Gravar(FamilyManager fm, FamilyParameter p, string valor, string unidade)
        {
            switch (p.StorageType)
            {
                case StorageType.String:
                    fm.Set(p, valor ?? "");
                    return;
                case StorageType.Integer:
                    if (!int.TryParse((valor ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i))
                        throw new InvalidOperationException($"\"{valor}\" não é número inteiro");
                    fm.Set(p, i);
                    return;
                case StorageType.Double:
                    if (!double.TryParse((valor ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                        throw new InvalidOperationException($"\"{valor}\" não é número");
                    var u = Unidade(unidade);
                    if (u != null) fm.Set(p, UnitUtils.ConvertToInternalUnits(d, u));
                    else fm.SetValueString(p, valor);
                    return;
                default:
                    throw new InvalidOperationException("tipo de parâmetro não suportado para a chave");
            }
        }

        /// <summary>Unidade do Revit a partir do cabeçalho do CSV (null = deixa o Revit interpretar o texto).</summary>
        private static ForgeTypeId Unidade(string unidade)
        {
            switch ((unidade ?? "").Trim().ToLowerInvariant())
            {
                case "millimeters": return UnitTypeId.Millimeters;
                case "centimeters": return UnitTypeId.Centimeters;
                case "meters": return UnitTypeId.Meters;
                case "feet": return UnitTypeId.Feet;
                case "inches": return UnitTypeId.Inches;
                case "degrees": return UnitTypeId.Degrees;
                case "radians": return UnitTypeId.Radians;
                case "general": return UnitTypeId.General;
                default: return null;
            }
        }

        private static string DescreverErro(FamilySizeTableErrorInfo erro)
        {
            var partes = new List<string> { erro.FamilySizeTableErrorType.ToString() };
            if (!string.IsNullOrEmpty(erro.InvalidHeaderText)) partes.Add($"cabeçalho \"{erro.InvalidHeaderText}\"");
            if (erro.InvalidColumnIndex >= 0) partes.Add($"coluna {erro.InvalidColumnIndex + 1}");
            if (erro.InvalidRowIndex >= 0) partes.Add($"linha {erro.InvalidRowIndex + 1}");
            return string.Join(", ", partes) + ". Confira o formato Nome##tipo##unidade no cabeçalho e se o arquivo não está aberto com bloqueio.";
        }

        private static bool EhTexto(FamilyParameter p)
        {
            try
            {
                var tipo = p.Definition.GetDataType();
                return tipo == SpecTypeId.String.Text || tipo == SpecTypeId.String.MultilineText;
            }
            catch
            {
                return p.StorageType == StorageType.String;
            }
        }

        private static string ValorTexto(FamilyManager fm, FamilyParameter p)
        {
            try
            {
                var tipo = fm.CurrentType;
                return tipo != null && tipo.HasValue(p) && p.StorageType == StorageType.String ? tipo.AsString(p) ?? "" : "";
            }
            catch
            {
                return "";
            }
        }
    }
}
