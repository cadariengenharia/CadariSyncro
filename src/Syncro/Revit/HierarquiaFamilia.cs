using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Syncro.Nucleo.Hierarquia;

namespace Syncro.Revit
{
    /// <summary>O que aconteceu com um parâmetro ao preencher a hierarquia.</summary>
    public sealed class ResultadoParametroHierarquia
    {
        /// <summary>Nome do parâmetro.</summary>
        public string Parametro { get; set; }

        /// <summary>Texto curto para a tela ("Criado", "Fórmula gravada", motivo do erro...).</summary>
        public string Situacao { get; set; }

        /// <summary>Falso quando algo deu errado com este parâmetro.</summary>
        public bool Ok { get; set; }

        /// <summary>O parâmetro foi criado agora.</summary>
        public bool Criado { get; set; }

        /// <summary>A fórmula foi gravada agora.</summary>
        public bool FormulaGravada { get; set; }

        /// <summary>Instância ou Tipo, como ficou na família.</summary>
        public string Vinculo { get; set; }
    }

    /// <summary>Estado da família aberta: nome, categoria, parâmetros e valores da hierarquia.</summary>
    public sealed class EstadoFamilia
    {
        /// <summary>O documento é uma família aberta no editor de famílias.</summary>
        public bool EhFamilia { get; set; }

        /// <summary>Nome da família (título do documento).</summary>
        public string Nome { get; set; }

        /// <summary>Categoria da família.</summary>
        public string Categoria { get; set; }

        /// <summary>Nomes de todos os parâmetros da família.</summary>
        public HashSet<string> Existentes { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Valor atual (lido da fórmula ou do tipo atual) dos parâmetros da hierarquia e de controle.</summary>
        public Dictionary<string, string> Atual { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Parâmetros da família que são do tipo Texto.</summary>
        public HashSet<string> Textos { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Parâmetros da família que são de instância.</summary>
        public HashSet<string> Instancias { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Número OmniClass atual da família.</summary>
        public string OmniClass { get; set; } = "";
    }

    /// <summary>
    /// Lê e preenche a hierarquia BIM na família aberta (antiga rotina Dynamo PREENCHER HIERARQUIA BIM):
    /// cria os parâmetros compartilhados que faltam e grava os valores como fórmula.
    /// </summary>
    public static class HierarquiaFamilia
    {
        /// <summary>Lê o estado da família (sem transação).</summary>
        public static EstadoFamilia Ler(Document doc)
        {
            var estado = new EstadoFamilia { Nome = doc?.Title ?? "" };
            if (doc == null || !doc.IsFamilyDocument) return estado;
            estado.EhFamilia = true;
            try { estado.Categoria = doc.OwnerFamily?.FamilyCategory?.Name ?? ""; } catch { estado.Categoria = ""; }

            var fm = doc.FamilyManager;
            try { estado.OmniClass = doc.OwnerFamily?.get_Parameter(BuiltInParameter.OMNICLASS_CODE)?.AsString() ?? ""; } catch { estado.OmniClass = ""; }
            var interessa = new HashSet<string>(FormulasHierarquia.ParametrosHierarquia.Concat(FormulasHierarquia.SempreInstancia)
                .Concat(CatalogoHierarquia.Pares.Select(p => p.Controle)), StringComparer.Ordinal);
            foreach (FamilyParameter p in fm.Parameters)
            {
                var nome = p.Definition.Name;
                estado.Existentes.Add(nome);
                if (EhTexto(p)) estado.Textos.Add(nome);
                if (p.IsInstance) estado.Instancias.Add(nome);
                if (!interessa.Contains(nome)) continue;
                estado.Atual[nome] = !string.IsNullOrEmpty(p.Formula) ? FormulasHierarquia.ValorDaFormula(p.Formula) : ValorNoTipo(fm, p);
            }
            return estado;
        }

        /// <summary>
        /// Cria os parâmetros que faltam (hierarquia no grupo Dados; os da especificação no grupo da tabela) e grava as fórmulas.
        /// Abre a própria transação ("Syncro: Preencher hierarquia"). Problemas de um parâmetro não impedem os outros.
        /// </summary>
        /// <param name="doc">Família aberta no editor de famílias.</param>
        /// <param name="valores">Valores da hierarquia (<see cref="FormulasHierarquia.Montar"/>).</param>
        /// <param name="parametrosEspecificacao">Parâmetros da especificação escolhidos na tela.</param>
        /// <param name="omniClass">Número OmniClass da família (nulo = não mexe).</param>
        public static List<ResultadoParametroHierarquia> Aplicar(Document doc, IList<ValorHierarquia> valores, IEnumerable<string> parametrosEspecificacao, OmniClass omniClass = null)
        {
            if (doc == null || !doc.IsFamilyDocument)
                throw new InvalidOperationException("Abra a família no editor de famílias do Revit.");

            var arquivo = doc.Application.OpenSharedParameterFile()
                ?? throw new InvalidOperationException(
                    "O Revit não tem arquivo de parâmetros compartilhados configurado. Em Gerenciar > Parâmetros compartilhados, escolha o arquivo da Cadari e tente de novo.");
            var definicoes = new Dictionary<string, ExternalDefinition>(StringComparer.Ordinal);
            foreach (DefinitionGroup g in arquivo.Groups)
                foreach (Definition d in g.Definitions)
                    if (d is ExternalDefinition ed && !definicoes.ContainsKey(ed.Name)) definicoes[ed.Name] = ed;

            // Ordem: hierarquia, controles dos pares (ex.: CA_Exaustor), especificação.
            var nomes = new List<string>();
            void Somar(string n) { if (!string.IsNullOrWhiteSpace(n) && !nomes.Contains(n)) nomes.Add(n); }
            foreach (var v in valores) Somar(v.Parametro);
            foreach (var v in valores) Somar(v.Controle);
            var especificacao = new HashSet<string>(StringComparer.Ordinal);
            foreach (var n in parametrosEspecificacao ?? Enumerable.Empty<string>()) { if (!nomes.Contains(n)) especificacao.Add(n); Somar(n); }

            // Instância ou tipo de cada um (manual MEC R01): DECO em tipo, salvo quando depende de CA_Exaustor;
            // autor e empresa sempre instância; especificação nasce de tipo e, se já existe, fica como está.
            var temPar = valores.Any(v => v.Controle != null);
            var desejado = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var v in valores) desejado[v.Parametro] = v.Instancia;
            foreach (var v in valores) if (v.Controle != null) desejado[v.Controle] = FormulasHierarquia.DeInstancia(v.Controle, true);
            foreach (var n in especificacao) desejado[n] = FormulasHierarquia.DeInstancia(n, temPar);

            var resultados = nomes.ToDictionary(n => n, n => new ResultadoParametroHierarquia { Parametro = n, Ok = true }, StringComparer.Ordinal);
            var conversoes = new Dictionary<string, string>(StringComparer.Ordinal);
            void Anotar(string nome, string texto) => conversoes[nome] = conversoes.TryGetValue(nome, out var c) ? c + ", " + texto : texto;
            var fm = doc.FamilyManager;
            if (fm.get_Parameter(FormulasHierarquia.ParametroEmpresa) != null && !nomes.Contains(FormulasHierarquia.ParametroEmpresa))
            {
                nomes.Add(FormulasHierarquia.ParametroEmpresa);
                desejado[FormulasHierarquia.ParametroEmpresa] = true;
                resultados[FormulasHierarquia.ParametroEmpresa] = new ResultadoParametroHierarquia { Parametro = FormulasHierarquia.ParametroEmpresa, Ok = true, Situacao = "Já existia" };
            }

            using (var t = new TransacaoSyncro(doc, "Syncro: Preencher hierarquia"))
            {
                t.Start();

                // Família sem tipo não aceita valor nem fórmula: cria um com o nome da família.
                if (fm.CurrentType == null && fm.Types.Size == 0) fm.NewType(doc.Title);

                var existentes = new Dictionary<string, FamilyParameter>(StringComparer.Ordinal);
                foreach (FamilyParameter p in fm.Parameters)
                    if (!existentes.ContainsKey(p.Definition.Name)) existentes[p.Definition.Name] = p;

                foreach (var nome in nomes)
                {
                    var r = resultados[nome];
                    if (existentes.ContainsKey(nome))
                    {
                        r.Situacao = "Já existia";
                        continue;
                    }
                    if (!definicoes.TryGetValue(nome, out var def))
                    {
                        r.Ok = false;
                        r.Situacao = "Não está no arquivo de compartilhados";
                        continue;
                    }
                    try
                    {
                        existentes[nome] = fm.AddParameter(def, Grupo(FormulasHierarquia.GrupoDe(nome)), desejado.TryGetValue(nome, out var inst) && inst);
                        r.Criado = true;
                        r.Situacao = "Criado";
                    }
                    catch (Exception ex)
                    {
                        r.Ok = false;
                        r.Situacao = "Não criado: " + ex.Message;
                    }
                }

                // Antes das fórmulas: o que precisa ser instância vira instância (o controle primeiro, porque as fórmulas o usam).
                foreach (var nome in nomes.OrderByDescending(n => valores.Any(v => v.Controle == n)))
                {
                    if (especificacao.Contains(nome) || !existentes.TryGetValue(nome, out var p)) continue;
                    if (!desejado.TryGetValue(nome, out var inst) || !inst || p.IsInstance) continue;
                    try { fm.MakeInstance(p); Anotar(nome, "passou para instância"); }
                    catch (Exception ex) { resultados[nome].Ok = false; Anotar(nome, "não passou para instância: " + ex.Message); }
                }

                foreach (var v in valores)
                {
                    if (!existentes.TryGetValue(v.Parametro, out var p)) continue; // já explicado acima
                    var r = resultados[v.Parametro];
                    var texto = EhTexto(p);
                    var formula = FormulasHierarquia.Formula(v, texto);
                    if (formula == null)
                    {
                        if (r.Ok) r.Situacao = r.Criado ? "Criado, sem valor" : "Sem valor, mantido";
                        continue;
                    }
                    if (!texto && (!FormulasHierarquia.EhNumero(v.Valor) || (v.ValorSeVerdadeiro != null && !FormulasHierarquia.EhNumero(v.ValorSeVerdadeiro))))
                    {
                        r.Ok = false;
                        r.Situacao = $"O parâmetro não é Texto e o valor \"{v.Valor}\" não é número";
                        continue;
                    }
                    try
                    {
                        if (!string.Equals(p.Formula ?? "", formula, StringComparison.Ordinal)) fm.SetFormula(p, formula);
                        r.FormulaGravada = true;
                        r.Situacao = r.Criado ? "Criado e preenchido" : "Preenchido";
                    }
                    catch (Exception ex)
                    {
                        r.Ok = false;
                        r.Situacao = "Fórmula recusada: " + ex.Message;
                    }
                }

                // Depois das fórmulas (valores fixos): o que deve ser de tipo vira tipo.
                foreach (var nome in nomes)
                {
                    if (especificacao.Contains(nome) || !existentes.TryGetValue(nome, out var p)) continue;
                    if (!desejado.TryGetValue(nome, out var inst) || inst || !p.IsInstance) continue;
                    try { fm.MakeType(p); Anotar(nome, "passou para tipo"); }
                    catch (Exception ex) { Anotar(nome, "continua instância (" + ex.Message + ")"); }
                }

                foreach (var nome in nomes)
                {
                    if (existentes.TryGetValue(nome, out var p)) resultados[nome].Vinculo = p.IsInstance ? "Instância" : "Tipo";
                    if (conversoes.TryGetValue(nome, out var c))
                        resultados[nome].Situacao = string.IsNullOrEmpty(resultados[nome].Situacao) ? char.ToUpper(c[0]) + c.Substring(1) : resultados[nome].Situacao + ", " + c;
                }

                // OmniClass da família, pelo DECO.
                if (omniClass != null && !string.IsNullOrWhiteSpace(omniClass.Numero))
                {
                    var r = new ResultadoParametroHierarquia { Parametro = "Número OmniClass", Ok = true, Vinculo = "Família" };
                    try
                    {
                        var po = doc.OwnerFamily?.get_Parameter(BuiltInParameter.OMNICLASS_CODE);
                        if (po == null || po.IsReadOnly) { r.Ok = false; r.Situacao = "A família não aceita OmniClass"; }
                        else if (string.Equals(po.AsString() ?? "", omniClass.Numero, StringComparison.Ordinal)) r.Situacao = "Já estava";
                        else { po.Set(omniClass.Numero); r.FormulaGravada = true; r.Situacao = "Preenchido"; }
                    }
                    catch (Exception ex) { r.Ok = false; r.Situacao = "Não gravado: " + ex.Message; }
                    resultados[r.Parametro] = r;
                    nomes.Add(r.Parametro);
                }

                t.Commit();
            }
            return nomes.Select(n => resultados[n]).ToList();
        }


        /// <summary>O parâmetro guarda texto (a fórmula leva aspas).</summary>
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

        private static string ValorNoTipo(FamilyManager fm, FamilyParameter p)
        {
            var tipo = fm.CurrentType;
            if (tipo == null || !tipo.HasValue(p)) return "";
            try
            {
                switch (p.StorageType)
                {
                    case StorageType.String: return tipo.AsString(p) ?? "";
                    case StorageType.Integer: return tipo.AsInteger(p)?.ToString() ?? "";
                    default: return tipo.AsValueString(p) ?? "";
                }
            }
            catch
            {
                return "";
            }
        }

        private static ForgeTypeId Grupo(GrupoParametro grupo)
        {
            switch (grupo)
            {
                case GrupoParametro.Geometria: return GroupTypeId.Geometry;
                case GrupoParametro.Eletrico: return GroupTypeId.Electrical;
                case GrupoParametro.Mecanico: return GroupTypeId.Mechanical;
                case GrupoParametro.Texto: return GroupTypeId.Text;
                case GrupoParametro.Materiais: return GroupTypeId.Materials;
                case GrupoParametro.Construcao: return GroupTypeId.Construction;
                default: return GroupTypeId.Data;
            }
        }
    }
}
