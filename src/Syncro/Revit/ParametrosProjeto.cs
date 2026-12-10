using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;

namespace Syncro.Revit
{
    /// <summary>Um parâmetro de projeto (vínculo de definição com categorias).</summary>
    public sealed class InfoParametroProjeto
    {
        /// <summary>Nome.</summary>
        public string Nome { get; set; }

        /// <summary>É compartilhado.</summary>
        public bool Compartilhado { get; set; }

        /// <summary>GUID (compartilhado).</summary>
        public string Guid { get; set; }

        /// <summary>Instância ou Tipo.</summary>
        public string Vinculo { get; set; }

        /// <summary>Grupo de parâmetros (rótulo).</summary>
        public string Grupo { get; set; }

        /// <summary>Tipo de dado (rótulo).</summary>
        public string TipoDado { get; set; }

        /// <summary>Categorias, separadas por "; ".</summary>
        public string Categorias { get; set; }

        /// <summary>Id do elemento ParameterElement.</summary>
        public long IdElemento { get; set; }
    }

    /// <summary>Uma definição do arquivo de parâmetros compartilhados.</summary>
    public sealed class InfoDefinicaoCompartilhada
    {
        /// <summary>Grupo no arquivo.</summary>
        public string GrupoArquivo { get; set; }

        /// <summary>Nome.</summary>
        public string Nome { get; set; }

        /// <summary>Tipo de dado (rótulo).</summary>
        public string TipoDado { get; set; }

        /// <summary>Definição da API.</summary>
        public ExternalDefinition Definicao { get; set; }
    }

    /// <summary>Leitura e alteração de parâmetros de projeto e do arquivo de compartilhados.</summary>
    public static class ParametrosProjeto
    {
        /// <summary>Tipos de dado oferecidos ao criar parâmetro (rótulo -> SpecTypeId).</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, ForgeTypeId>> TiposDado = new[]
        {
            new KeyValuePair<string, ForgeTypeId>("Texto", SpecTypeId.String.Text),
            new KeyValuePair<string, ForgeTypeId>("Inteiro", SpecTypeId.Int.Integer),
            new KeyValuePair<string, ForgeTypeId>("Número", SpecTypeId.Number),
            new KeyValuePair<string, ForgeTypeId>("Comprimento", SpecTypeId.Length),
            new KeyValuePair<string, ForgeTypeId>("Área", SpecTypeId.Area),
            new KeyValuePair<string, ForgeTypeId>("Volume", SpecTypeId.Volume),
            new KeyValuePair<string, ForgeTypeId>("Ângulo", SpecTypeId.Angle),
            new KeyValuePair<string, ForgeTypeId>("Sim/Não", SpecTypeId.Boolean.YesNo),
            new KeyValuePair<string, ForgeTypeId>("URL", SpecTypeId.String.Url),
            new KeyValuePair<string, ForgeTypeId>("Texto multilinha", SpecTypeId.String.MultilineText),
            new KeyValuePair<string, ForgeTypeId>("Material", SpecTypeId.Reference.Material),
            new KeyValuePair<string, ForgeTypeId>("Moeda", SpecTypeId.Currency),
            new KeyValuePair<string, ForgeTypeId>("Fluxo de ar", SpecTypeId.AirFlow),
            new KeyValuePair<string, ForgeTypeId>("Tamanho de duto", SpecTypeId.DuctSize),
            new KeyValuePair<string, ForgeTypeId>("Potência (AVAC)", SpecTypeId.HvacPower),
            new KeyValuePair<string, ForgeTypeId>("Vazão (tubulação)", SpecTypeId.Flow),
            new KeyValuePair<string, ForgeTypeId>("Tamanho de tubo", SpecTypeId.PipeSize),
            new KeyValuePair<string, ForgeTypeId>("Pressão (tubulação)", SpecTypeId.PipingPressure),
            new KeyValuePair<string, ForgeTypeId>("Tensão elétrica", SpecTypeId.ElectricalPotential),
            new KeyValuePair<string, ForgeTypeId>("Corrente elétrica", SpecTypeId.Current),
            new KeyValuePair<string, ForgeTypeId>("Potência elétrica", SpecTypeId.Wattage),
        };

        /// <summary>Grupos de parâmetros oferecidos (onde o parâmetro aparece nas Propriedades).</summary>
        public static readonly IReadOnlyList<ForgeTypeId> Grupos = new[]
        {
            GroupTypeId.Data, GroupTypeId.IdentityData, GroupTypeId.Text, GroupTypeId.General,
            GroupTypeId.Constraints, GroupTypeId.Geometry, GroupTypeId.Mechanical, GroupTypeId.MechanicalAirflow,
            GroupTypeId.Plumbing, GroupTypeId.Electrical, GroupTypeId.FireProtection, GroupTypeId.Construction,
            GroupTypeId.Materials, GroupTypeId.Phasing, GroupTypeId.Ifc,
        };

        /// <summary>
        /// Grupo da definição sem quebrar: em projetos antigos, o grupo gravado pode ser um valor que a API
        /// atual não conhece, e <c>GetGroupTypeId()</c> lança ArgumentOutOfRangeException ("builtInParamGroup").
        /// Nesse caso devolve null (o rótulo fica "Outros").
        /// </summary>
        public static ForgeTypeId GrupoSeguro(Definition definicao)
        {
            try { return definicao?.GetGroupTypeId(); }
            catch { return null; }
        }

        /// <summary>Rótulo do grupo da definição, sem quebrar com grupo desconhecido.</summary>
        public static string RotuloGrupo(Definition definicao)
        {
            var grupo = GrupoSeguro(definicao);
            return grupo == null ? "Outros" : RotuloGrupo(grupo);
        }

        /// <summary>Rótulo de um grupo.</summary>
        public static string RotuloGrupo(ForgeTypeId grupo)
        {
            try { return LabelUtils.GetLabelForGroup(grupo); }
            catch { return grupo?.TypeId ?? ""; }
        }

        /// <summary>Parâmetros de projeto do documento.</summary>
        public static IList<InfoParametroProjeto> Listar(Document doc)
        {
            var lista = new List<InfoParametroProjeto>();
            var it = doc.ParameterBindings.ForwardIterator();
            while (it.MoveNext())
            {
                if (!(it.Key is InternalDefinition def) || !(it.Current is ElementBinding vinculo)) continue;
                var elemento = doc.GetElement(def.Id);
                var compartilhado = elemento as SharedParameterElement;
                var cats = new List<string>();
                foreach (Category c in vinculo.Categories) cats.Add(c.Name);

                lista.Add(new InfoParametroProjeto
                {
                    Nome = def.Name,
                    Compartilhado = compartilhado != null,
                    Guid = compartilhado?.GuidValue.ToString() ?? "",
                    Vinculo = vinculo is InstanceBinding ? "Instância" : "Tipo",
                    Grupo = RotuloGrupo(def),
                    TipoDado = RotuloTipo(def.GetDataType()),
                    Categorias = string.Join("; ", cats.OrderBy(c => c)),
                    IdElemento = IdsRevit.Valor(def.Id),
                });
            }
            return lista.OrderBy(p => p.Nome, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>
        /// Remove parâmetros de projeto (e os valores deles), apagando o ParameterElement. Um por transação
        /// (um protegido não desfaz os outros), tudo num único Desfazer. Não chamar com transação aberta.
        /// </summary>
        public static (int, List<string>) Remover(Document doc, IEnumerable<long> idsElementos)
        {
            var falhas = new List<string>();
            using (var g = new GrupoTransacaoSyncro(doc, "Syncro: Remover parâmetros"))
            {
                foreach (var id in idsElementos)
                {
                    var nome = doc.GetElement(IdsRevit.Criar(id))?.Name ?? id.ToString();
                    if (!g.Item("Syncro: Remover " + nome, () => doc.Delete(IdsRevit.Criar(id)).Count > 0, out var erro))
                        falhas.Add($"{nome}: {erro ?? "o Revit não deixou apagar"}");
                }
                g.Assimilar();
                return (g.Confirmados, falhas);
            }
        }

        /// <summary>Definições do arquivo de compartilhados atual (vazio se não houver arquivo).</summary>
        public static IList<InfoDefinicaoCompartilhada> DefinicoesDoArquivo(Application app)
        {
            var lista = new List<InfoDefinicaoCompartilhada>();
            DefinitionFile arquivo;
            try { arquivo = app.OpenSharedParameterFile(); }
            catch { return lista; }
            if (arquivo == null) return lista;

            foreach (DefinitionGroup g in arquivo.Groups)
                foreach (Definition d in g.Definitions)
                    if (d is ExternalDefinition ed)
                        lista.Add(new InfoDefinicaoCompartilhada { GrupoArquivo = g.Name, Nome = ed.Name, TipoDado = RotuloTipo(ed.GetDataType()), Definicao = ed });
            return lista.OrderBy(d => d.GrupoArquivo).ThenBy(d => d.Nome).ToList();
        }

        /// <summary>Cria (ou devolve, se já existir) uma definição no arquivo de compartilhados.</summary>
        public static ExternalDefinition CriarDefinicao(Application app, string grupoArquivo, string nome, ForgeTypeId tipo,
            string descricao = null, bool visivel = true, bool editavel = true)
        {
            var arquivo = app.OpenSharedParameterFile()
                          ?? throw new InvalidOperationException("Nenhum arquivo de parâmetros compartilhados configurado no Revit.");
            var grupo = arquivo.Groups.get_Item(grupoArquivo) ?? arquivo.Groups.Create(grupoArquivo);
            if (grupo.Definitions.get_Item(nome) is ExternalDefinition existente) return existente;
            var opcoes = new ExternalDefinitionCreationOptions(nome, tipo)
            {
                Description = descricao ?? "",
                Visible = visivel,
                UserModifiable = editavel,
            };
            return (ExternalDefinition)grupo.Definitions.Create(opcoes);
        }

        /// <summary>
        /// Vincula a definição às categorias como parâmetro de projeto: <c>Insert</c> quando ainda não existe;
        /// <c>ReInsert</c> quando já existe, somando as categorias atuais às novas (nenhuma categoria é retirada,
        /// para não apagar valores). Sem nenhuma categoria no fim, não faz nada e devolve falso.
        /// Chamar dentro de Transaction.
        /// </summary>
        public static bool Vincular(Document doc, Definition definicao, IEnumerable<Category> categorias, bool instancia, ForgeTypeId grupo)
        {
            var app = doc.Application;
            var conjunto = app.Create.NewCategorySet();
            foreach (var c in categorias) conjunto.Insert(c);

            // Já vinculado: junta as categorias atuais.
            var existe = false;
            var it = doc.ParameterBindings.ForwardIterator();
            while (it.MoveNext())
            {
                if (!(it.Key is InternalDefinition d) || d.Name != definicao.Name || !(it.Current is ElementBinding atual)) continue;
                existe = true;
                foreach (Category c in atual.Categories) conjunto.Insert(c);
            }
            if (conjunto.IsEmpty) return false;

            ElementBinding vinculo = instancia ? (ElementBinding)app.Create.NewInstanceBinding(conjunto) : app.Create.NewTypeBinding(conjunto);
            return existe
                ? doc.ParameterBindings.ReInsert(definicao, vinculo, grupo)
                : doc.ParameterBindings.Insert(definicao, vinculo, grupo);
        }

        /// <summary>
        /// Parâmetro de projeto de instância: liga ou desliga "os valores podem variar por instância de grupo"
        /// (InternalDefinition.SetAllowVaryBetweenGroups), só se estiver diferente do pedido.
        /// Devolve um aviso quando o Revit não conseguiu aplicar em todos os grupos, ou nulo.
        /// Chamar dentro de Transaction.
        /// </summary>
        public static string AjustarVariacaoEntreGrupos(Document doc, string nome, bool variar)
        {
            var it = doc.ParameterBindings.ForwardIterator();
            while (it.MoveNext())
            {
                if (!(it.Key is InternalDefinition d) || d.Name != nome) continue;
                if (!(it.Current is InstanceBinding)) return null;
                if (d.VariesAcrossGroups == variar) return null;
                var recusados = d.SetAllowVaryBetweenGroups(doc, variar);
                return recusados != null && recusados.Count > 0
                    ? $"variação entre grupos não aplicada em {recusados.Count} grupo(s)"
                    : null;
            }
            return null;
        }

        /// <summary>Tipo de dado pelo rótulo ("Texto", "Comprimento"...); Texto se não reconhecer.</summary>
        public static ForgeTypeId TipoPorRotulo(string rotulo) =>
            TiposDado.FirstOrDefault(t => string.Equals(t.Key, (rotulo ?? "").Trim(), StringComparison.OrdinalIgnoreCase)).Value ?? SpecTypeId.String.Text;

        /// <summary>Grupo pelo rótulo; Dados se não reconhecer.</summary>
        public static ForgeTypeId GrupoPorRotulo(string rotulo) =>
            Grupos.FirstOrDefault(g => string.Equals(RotuloGrupo(g), (rotulo ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) ?? GroupTypeId.Data;

        private static string RotuloTipo(ForgeTypeId tipo)
        {
            if (tipo == null || string.IsNullOrEmpty(tipo.TypeId)) return "";
            var conhecido = TiposDado.FirstOrDefault(t => t.Value == tipo);
            if (conhecido.Key != null) return conhecido.Key;
            try { return LabelUtils.GetLabelForSpec(tipo); }
            catch { return tipo.TypeId; }
        }
    }
}
