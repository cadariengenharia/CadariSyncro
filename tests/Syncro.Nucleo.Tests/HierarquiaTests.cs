using System;
using System.Collections.Generic;
using System.Linq;
using Syncro.Nucleo.Hierarquia;
using Syncro.Nucleo.Planilhas;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class HierarquiaTests
    {
        private static List<string> L(params string[] v) => v.ToList();

        /// <summary>Planilha no formato da CA_Ordem-Hieraquica-BIM.xlsx (colunas extras e linha vazia no meio).</summary>
        private static List<AbaPlanilha> Planilha() => new List<AbaPlanilha>
        {
            new AbaPlanilha
            {
                Nome = "CA_Ordem-Hieraquica-BIM",
                Linhas =
                {
                    L("CA_Dígito", "TEX", "CA_Código", "COD1", "CA_Ordem", "CA_Classificação", "CA_Especificação", "CA_Detalhe", "CA_Tag", "CA_Unid."),
                    L("1101", "A", "EQ-AR-CA-TOR", "EQ", "EQUIPAMENTOS", "AR-CONDICIONADO", "CENTRAIS DE ÁGUA GELADA", "TORRE DE RESFRIAMENTO", "CAC", "unid."),
                    L("1102", "A", "EQ-AR-CA-CHI", "EQ", "EQUIPAMENTOS", "AR-CONDICIONADO", "CENTRAIS DE ÁGUA GELADA", "CHILLER", "CH", "unid."),
                    L(),
                    L("1306", "A", "EQ-VT-VB-VIA", "EQ", "EQUIPAMENTOS", "VENTILADORES", "VENTILADORES DE BAIXA PRESSÃO", "VENTILADOR DE INSUFLAMENTO AXIAL", "VI", "unid."),
                    L("1307", "A", "EQ-VT-VB-VEA", "EQ", "EQUIPAMENTOS", "VENTILADORES", "VENTILADORES DE BAIXA PRESSÃO", "VENTILADOR DE EXAUSTÃO AXIAL", "VE", "unid."),
                    L("2101", "A", "TB-AC-01", "TB", "TUBULAÇÕES", "TUBOS", "TUBO DE AÇO", "TUBO PRETO", "TB", "m"),
                    L("", "", "", "", "EQUIPAMENTOS", "", "", "SEM CLASSIFICAÇÃO", "", ""),
                },
            },
            new AbaPlanilha
            {
                Nome = "CA_Padronização de parametros",
                Linhas =
                {
                    L("NAME", "CENTRAIS DE ÁGUA GELADA", "VENTILADORES DE BAIXA PRESSÃO", "TIPOS", "DATA", "NAME,CENTRAIS..."),
                    L("CA_Corrente", "X", "X", "##number##general", "ELECTRICAL_CURRENT", "CA_Corrente,1,1"),
                    L("CA_Diametro", "", "X", "##number##general", "LENGTH", ""),
                    L("CA_Fabricante", "X", "", "##other##", "TEXT", ""),
                },
            },
        };

        [Fact]
        public void Le_hierarquia_pelo_cabecalho_e_ignora_linhas_incompletas()
        {
            var cat = CatalogoHierarquia.Carregar(Planilha());

            Assert.Equal(5, cat.Itens.Count);
            var tor = cat.Itens[0];
            Assert.Equal("EQ-AR-CA-TOR", tor.Codigo);
            Assert.Equal("CENTRAIS DE ÁGUA GELADA", tor.Especificacao);
            Assert.Equal("1101", tor.Digito);
            Assert.Equal("unid.", tor.Unidade);
            Assert.Equal(Enumerable.Range(0, 5), cat.Itens.Select(i => i.Id));
            Assert.Single(cat.Avisos); // a linha sem classificação
        }

        [Fact]
        public void Parametros_da_especificacao_seguem_as_marcas_sem_considerar_acento()
        {
            var cat = CatalogoHierarquia.Carregar(Planilha());

            Assert.Equal(new[] { "CA_Corrente", "CA_Fabricante" }, cat.ParametrosDe("CENTRAIS DE AGUA GELADA").Select(p => p.Nome));
            Assert.Equal(new[] { "CA_Corrente", "CA_Diametro" }, cat.ParametrosDe("VENTILADORES DE BAIXA PRESSÃO").Select(p => p.Nome));
            Assert.Empty(cat.ParametrosDe("TUBO DE AÇO"));
            Assert.Equal("ELECTRICAL_CURRENT", cat.Parametros[0].TipoDado);
            Assert.Equal(2, cat.EspecificacoesComParametros.Count);
        }

        [Fact]
        public void Planilha_sem_aba_da_hierarquia_da_erro_claro()
        {
            var ex = Assert.Throws<InvalidOperationException>(() =>
                CatalogoHierarquia.Carregar(new List<AbaPlanilha> { new AbaPlanilha { Nome = "X", Linhas = { L("a", "b") } } }));
            Assert.Contains("CA_Ordem", ex.Message);
        }

        [Fact]
        public void Item_simples_gera_valores_na_ordem_da_rotina()
        {
            var cat = CatalogoHierarquia.Carregar(Planilha());
            var valores = FormulasHierarquia.Montar(cat, cat.Itens[0], new DateTime(2026, 12, 9));

            Assert.Equal(FormulasHierarquia.ParametrosHierarquia, valores.Select(v => v.Parametro));
            var porNome = valores.ToDictionary(v => v.Parametro, v => v.Valor);
            Assert.Equal("EQ-AR-CA-TOR", porNome["CA_Código"]);
            Assert.Equal("09/12/2026", porNome["CA_Data de Revisão"]);
            Assert.Equal("1", porNome["CA_Quantitativo"]);
            Assert.Equal("", porNome["CA_Descrição"]);
            Assert.All(valores, v => Assert.Null(v.ValorSeVerdadeiro));
        }

        [Fact]
        public void Ventilador_axial_vira_if_com_CA_Exaustor_so_no_que_muda()
        {
            var cat = CatalogoHierarquia.Carregar(Planilha());
            // Escolher qualquer um dos dois dá o mesmo resultado.
            foreach (var item in new[] { cat.Itens[2], cat.Itens[3] })
            {
                var valores = FormulasHierarquia.Montar(cat, item, new DateTime(2026, 12, 9)).ToDictionary(v => v.Parametro);

                Assert.Equal("if(CA_Exaustor, \"EQ-VT-VB-VEA\", \"EQ-VT-VB-VIA\")", FormulasHierarquia.Formula(valores["CA_Código"], true));
                Assert.Equal("if(CA_Exaustor, 1307, 1306)", FormulasHierarquia.Formula(valores["CA_Dígito"], false));
                Assert.Equal("\"VENTILADORES\"", FormulasHierarquia.Formula(valores["CA_Classificação"], true));
                Assert.Null(valores["CA_Ordem"].Controle);
                Assert.Equal("1", valores["CA_Quantitativo"].Valor);
            }
        }

        [Theory]
        [InlineData("unid.", "1")]
        [InlineData("pç.", "1")]
        [InlineData("PC.", "1")]
        [InlineData(" conj. ", "1")]
        [InlineData("m", "")]
        [InlineData("kg", "")]
        [InlineData("", "")]
        public void Quantitativo_so_para_unidade_por_peca(string unidade, string esperado) =>
            Assert.Equal(esperado, FormulasHierarquia.Quantitativo(unidade));

        [Fact]
        public void Formula_de_texto_tira_aspas_e_de_numero_usa_ponto()
        {
            Assert.Equal("\"ABC 12\"", FormulasHierarquia.Formula(new ValorHierarquia { Valor = "AB\"C 12" }, true));
            Assert.Equal("2.5", FormulasHierarquia.Formula(new ValorHierarquia { Valor = "2,5" }, false));
            Assert.Null(FormulasHierarquia.Formula(new ValorHierarquia { Valor = "" }, true));
            Assert.True(FormulasHierarquia.EhNumero("1101"));
            Assert.False(FormulasHierarquia.EhNumero("09/12/2026"));
        }

        [Theory]
        [InlineData("\"EQUIPAMENTOS\"", "EQUIPAMENTOS")]
        [InlineData("1101", "1101")]
        [InlineData("if(CA_Exaustor, \"A\", \"B\")", "if(CA_Exaustor, \"A\", \"B\")")]
        [InlineData("", "")]
        [InlineData(null, "")]
        public void Le_valor_da_formula_existente(string formula, string esperado) =>
            Assert.Equal(esperado, FormulasHierarquia.ValorDaFormula(formula));

        [Fact]
        public void Grupos_seguem_a_tabela_da_rotina()
        {
            Assert.Equal(GrupoParametro.Dados, FormulasHierarquia.GrupoDe("CA_Ordem"));
            Assert.Equal(GrupoParametro.Eletrico, FormulasHierarquia.GrupoDe("CA_Corrente"));
            Assert.Equal(GrupoParametro.Geometria, FormulasHierarquia.GrupoDe("CA_Dimensões"));
            Assert.Equal(GrupoParametro.Construcao, FormulasHierarquia.GrupoDe("CA_Inventado"));
        }
    }
}
