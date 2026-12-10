using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Syncro.Nucleo.Hierarquia
{
    /// <summary>Grupo do parâmetro na família ("Agrupar parâmetro em" do Revit).</summary>
    public enum GrupoParametro
    {
        /// <summary>Dados.</summary>
        Dados,
        /// <summary>Cotas / Geometria.</summary>
        Geometria,
        /// <summary>Elétrico.</summary>
        Eletrico,
        /// <summary>Mecânico.</summary>
        Mecanico,
        /// <summary>Texto.</summary>
        Texto,
        /// <summary>Materiais e acabamentos.</summary>
        Materiais,
        /// <summary>Construção (padrão de quem não está na tabela).</summary>
        Construcao,
    }

    /// <summary>Valor que um parâmetro da hierarquia vai receber (como fórmula) na família.</summary>
    public sealed class ValorHierarquia
    {
        /// <summary>Nome exato do parâmetro.</summary>
        public string Parametro { get; set; }

        /// <summary>Valor (quando há par alternado, é o valor com o controle desmarcado). Vazio = não grava.</summary>
        public string Valor { get; set; }

        /// <summary>Valor com o controle marcado; null quando não há par ou os dois valores são iguais.</summary>
        public string ValorSeVerdadeiro { get; set; }

        /// <summary>Parâmetro Sim/Não que escolhe o valor (só com par alternado).</summary>
        public string Controle { get; set; }

        /// <summary>O parâmetro deve ser de instância (falso = de tipo). Ver <see cref="FormulasHierarquia.DeInstancia"/>.</summary>
        public bool Instancia { get; set; }
    }

    /// <summary>
    /// Regras da antiga rotina Dynamo PREENCHER HIERARQUIA BIM: quais parâmetros recebem quais valores,
    /// como vira fórmula, em que grupo cada parâmetro entra.
    /// </summary>
    public static class FormulasHierarquia
    {
        /// <summary>Autor da família: sempre de instância, preenchido com o nome completo de quem está no Syncro.</summary>
        public const string ParametroAutor = "CA_Autor da Família";

        /// <summary>Empresa: sempre de instância (não é criada pela ferramenta; se existir, vira instância).</summary>
        public const string ParametroEmpresa = "CA_Empresa";

        /// <summary>Parâmetros que são de instância em qualquer família.</summary>
        public static readonly IReadOnlyList<string> SempreInstancia = new[] { ParametroAutor, ParametroEmpresa };

        /// <summary>
        /// Instância ou tipo, pelo padrão do manual de revisão MEC (R01, seção 6.3): parâmetros do DECO ficam em
        /// tipo, a não ser que a fórmula dependa de um parâmetro de instância (par como insuflamento/exaustão,
        /// controlado por CA_Exaustor); aí ficam todos em instância, junto com o controle. Autor da família e
        /// empresa são sempre de instância. Parâmetros da especificação nascem de tipo.
        /// </summary>
        /// <param name="parametro">Nome do parâmetro.</param>
        /// <param name="temPar">O item tem par alternado (os valores dependem de um parâmetro de instância).</param>
        public static bool DeInstancia(string parametro, bool temPar)
        {
            if (SempreInstancia.Any(p => string.Equals(p, parametro, StringComparison.OrdinalIgnoreCase))) return true;
            if (!temPar) return false;
            if (ParametrosHierarquia.Any(p => string.Equals(p, parametro, StringComparison.OrdinalIgnoreCase))) return true;
            return CatalogoHierarquia.Pares.Any(p => string.Equals(p.Controle, parametro, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Parâmetros da hierarquia, criados no grupo Dados (tipo ou instância conforme <see cref="DeInstancia"/>).</summary>
        public static readonly IReadOnlyList<string> ParametrosHierarquia = new[]
        {
            "CA_Código", "CA_Ordem", "CA_Classificação", "CA_Especificação", "CA_Detalhe", "CA_Tag",
            "CA_Unid.", "CA_Dígito", "CA_Data de Revisão", "CA_Quantitativo", "CA_Descrição",
        };

        /// <summary>Unidades contadas por peça: o CA_Quantitativo recebe 1.</summary>
        public static readonly IReadOnlyList<string> UnidadesPorPeca = new[] { "conj.", "pç.", "unid." };

        /// <summary>
        /// Grupo de cada parâmetro de especificação (tabela da rotina original, com os nomes corrigidos
        /// conforme a planilha). Quem não está aqui vai para Construção.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, GrupoParametro> Grupos = new Dictionary<string, GrupoParametro>(StringComparer.OrdinalIgnoreCase)
        {
            ["CA_Diametro"] = GrupoParametro.Geometria,
            ["CA_Posição"] = GrupoParametro.Geometria,
            ["CA_Corrente"] = GrupoParametro.Eletrico,
            ["CA_Ângulo"] = GrupoParametro.Geometria,
            ["CA_Modelo"] = GrupoParametro.Geometria,
            ["CA_Alimentação"] = GrupoParametro.Eletrico,
            ["CA_Tensão"] = GrupoParametro.Eletrico,
            ["CA_Profundidade"] = GrupoParametro.Geometria,
            ["CA_Peso"] = GrupoParametro.Mecanico,
            ["CA_Especificação do Tipo"] = GrupoParametro.Texto,
            ["CA_Material"] = GrupoParametro.Materiais,
            ["CA_Fabricante"] = GrupoParametro.Texto,
            ["CA_Equipamento"] = GrupoParametro.Texto,
            ["CA_Matéria-Prima"] = GrupoParametro.Materiais,
            ["CA_Altura"] = GrupoParametro.Geometria,
            ["CA_Fases"] = GrupoParametro.Eletrico,
            ["CA_Comprimento"] = GrupoParametro.Geometria,
            ["CA_Largura"] = GrupoParametro.Geometria,
            ["CA_Potência"] = GrupoParametro.Eletrico,
            ["CA_Área"] = GrupoParametro.Mecanico,
            ["CA_Área Efetiva"] = GrupoParametro.Mecanico,
            ["CA_Capacidade"] = GrupoParametro.Texto,
            ["CA_Capacidade de Refrigeração"] = GrupoParametro.Texto,
            ["CA_Contabilizar massa do Material"] = GrupoParametro.Mecanico,
            ["CA_Diametro de Saída Ø"] = GrupoParametro.Geometria,
            ["CA_Diâmetro nominal"] = GrupoParametro.Geometria,
            ["CA_Dimensões"] = GrupoParametro.Geometria,
            ["CA_Linha de Líquido"] = GrupoParametro.Geometria,
            ["CA_Linha de Sucção"] = GrupoParametro.Geometria,
            ["CA_Material AÇO"] = GrupoParametro.Construcao,
            ["CA_Material PVC"] = GrupoParametro.Construcao,
            ["CA_Perda de Carga"] = GrupoParametro.Mecanico,
            ["CA_Pressão Estática Disponivel"] = GrupoParametro.Mecanico,
            ["CA_Pressão Máxima"] = GrupoParametro.Mecanico,
            ["CA_Tamanho"] = GrupoParametro.Geometria,
            ["CA_Vazão"] = GrupoParametro.Mecanico,
            ["CA_Vazão Máxima"] = GrupoParametro.Mecanico,
            ["CA_Velocidade do AR"] = GrupoParametro.Mecanico,
            ["CA_Transição 1"] = GrupoParametro.Geometria,
            ["CA_Transição 2"] = GrupoParametro.Geometria,
            ["CA_Trecho seção"] = GrupoParametro.Geometria,
            ["CA_Conexão H1"] = GrupoParametro.Geometria,
            ["CA_Conexão H2"] = GrupoParametro.Geometria,
            ["CA_Conexão H3"] = GrupoParametro.Geometria,
            ["CA_Conexão L1"] = GrupoParametro.Geometria,
            ["CA_Conexão L2"] = GrupoParametro.Geometria,
            ["CA_Bitola MSG"] = GrupoParametro.Mecanico,
            ["CA_Conexão Diâmetro"] = GrupoParametro.Geometria,
            ["CA_Distância da parede"] = GrupoParametro.Geometria,
            ["CA_Ligar suporte"] = GrupoParametro.Geometria,
            ["CA_Rotacionar Texto"] = GrupoParametro.Geometria,
            ["CA_Visualizar distâncias mínimas"] = GrupoParametro.Geometria,
            ["CA_Características Elétricas do equipamento"] = GrupoParametro.Eletrico,
        };

        /// <summary>Grupo do parâmetro: Dados para os da hierarquia, a tabela <see cref="Grupos"/> para os demais.</summary>
        public static GrupoParametro GrupoDe(string parametro)
        {
            if (string.Equals(parametro, ParametroAutor, StringComparison.OrdinalIgnoreCase) || string.Equals(parametro, ParametroEmpresa, StringComparison.OrdinalIgnoreCase))
                return GrupoParametro.Dados;
            if (ParametrosHierarquia.Any(p => string.Equals(p, parametro, StringComparison.OrdinalIgnoreCase))) return GrupoParametro.Dados;
            return parametro != null && Grupos.TryGetValue(parametro.Trim(), out var g) ? g : GrupoParametro.Construcao;
        }

        /// <summary>"1" para unidades por peça (conj., pç., unid.), vazio para as demais (m, kg, m²...).</summary>
        public static string Quantitativo(string unidade)
        {
            var u = CatalogoHierarquia.Normalizar(unidade);
            return UnidadesPorPeca.Any(x => CatalogoHierarquia.Normalizar(x) == u) && u != "" ? "1" : "";
        }

        /// <summary>
        /// Valores de cada parâmetro da hierarquia para o item escolhido. Quando o item faz parte de um par
        /// (ex.: ventilador axial de insuflamento e de exaustão), os valores que mudam entre os dois viram if(controle; ...).
        /// </summary>
        /// <param name="catalogo">Planilha carregada (para achar o par).</param>
        /// <param name="item">Linha escolhida.</param>
        /// <param name="data">Data da revisão.</param>
        /// <param name="autor">Nome completo para CA_Autor da Família (nulo = não grava o autor).</param>
        public static List<ValorHierarquia> Montar(CatalogoHierarquia catalogo, ItemHierarquia item, DateTime data, string autor = null)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            ItemHierarquia principal = item, alternativo = null;
            string controle = null;
            if (catalogo != null && catalogo.TentarPar(item, out var par, out var seFalso, out var seVerdadeiro))
            {
                principal = seFalso;
                alternativo = seVerdadeiro;
                controle = par.Controle;
            }

            var dataTexto = data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            string[] Valores(ItemHierarquia i) => new[]
            {
                i.Codigo, i.Ordem, i.Classificacao, i.Especificacao, i.Detalhe, i.Tag,
                i.Unidade, i.Digito, dataTexto, Quantitativo(i.Unidade), "",
            };

            var a = Valores(principal);
            var b = alternativo == null ? null : Valores(alternativo);
            var lista = new List<ValorHierarquia>();
            for (var k = 0; k < ParametrosHierarquia.Count; k++)
            {
                var v = new ValorHierarquia { Parametro = ParametrosHierarquia[k], Valor = a[k] ?? "" };
                if (b != null && !string.Equals(a[k] ?? "", b[k] ?? "", StringComparison.Ordinal))
                {
                    v.ValorSeVerdadeiro = b[k] ?? "";
                    v.Controle = controle;
                }
                lista.Add(v);
            }
            if (!string.IsNullOrWhiteSpace(autor)) lista.Add(new ValorHierarquia { Parametro = ParametroAutor, Valor = autor.Trim() });
            var temPar = lista.Any(v => v.Controle != null);
            foreach (var v in lista) v.Instancia = DeInstancia(v.Parametro, temPar);
            return lista;
        }

        /// <summary>
        /// Fórmula do Revit para o valor: texto entre aspas (sem aspas internas, que o Revit não aceita),
        /// número como está (vírgula vira ponto). Null quando não há o que gravar.
        /// </summary>
        /// <param name="valor">Valor a gravar.</param>
        /// <param name="ehTexto">O parâmetro é do tipo Texto.</param>
        public static string Formula(ValorHierarquia valor, bool ehTexto)
        {
            if (valor == null) return null;
            if (valor.ValorSeVerdadeiro == null)
                return string.IsNullOrEmpty(valor.Valor) ? null : Literal(valor.Valor, ehTexto);
            return $"if({valor.Controle}, {Literal(valor.ValorSeVerdadeiro, ehTexto)}, {Literal(valor.Valor, ehTexto)})";
        }

        /// <summary>Verdadeiro quando o texto é um número (com ponto ou vírgula decimal).</summary>
        public static bool EhNumero(string texto) =>
            double.TryParse((texto ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out _);

        private static string Literal(string valor, bool ehTexto)
        {
            valor = valor ?? "";
            if (ehTexto) return "\"" + valor.Replace("\"", "") + "\"";
            if (valor.Trim() == "") return "0";
            return valor.Trim().Replace(',', '.');
        }

        /// <summary>
        /// Valor legível a partir da fórmula que já está na família: "\"EQUIPAMENTOS\"" vira EQUIPAMENTOS.
        /// Fórmula condicional (if) ou que não seja um valor simples volta como está.
        /// </summary>
        public static string ValorDaFormula(string formula)
        {
            if (string.IsNullOrWhiteSpace(formula)) return "";
            var f = formula.Trim();
            if (f.Length >= 2 && f[0] == '"' && f[f.Length - 1] == '"' && f.IndexOf('"', 1) == f.Length - 1)
                return f.Substring(1, f.Length - 2);
            return f;
        }
    }
}
