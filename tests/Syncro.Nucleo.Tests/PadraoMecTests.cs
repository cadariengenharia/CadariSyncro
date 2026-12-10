using System;
using System.Collections.Generic;
using System.Linq;
using Syncro.Nucleo.Hierarquia;
using Syncro.Nucleo.Planilhas;
using Syncro.Nucleo.Usuarios;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    /// <summary>Padrão do manual de revisão MEC: instância/tipo, autor, OmniClass e siglas da equipe.</summary>
    public class PadraoMecTests
    {
        private static List<string> L(params string[] v) => v.ToList();

        private static CatalogoHierarquia Catalogo() => CatalogoHierarquia.Carregar(new List<AbaPlanilha>
        {
            new AbaPlanilha
            {
                Nome = "CA_Ordem-Hieraquica-BIM",
                Linhas =
                {
                    L("CA_Dígito", "CA_Código", "CA_Ordem", "CA_Classificação", "CA_Especificação", "CA_Detalhe", "CA_Tag", "CA_Unid."),
                    L("1102", "EQ-AR-CA-CHI", "EQUIPAMENTOS", "AR-CONDICIONADO", "CENTRAIS DE ÁGUA GELADA", "CHILLER", "CH", "unid."),
                    L("1304", "EQ-VT-VA-GBI", "EQUIPAMENTOS", "VENTILADORES", "VENTILADORES DE ALTA PRESSÃO", "GABINETE DE INSUFLAMENTO", "GVI", "unid."),
                    L("1305", "EQ-VT-VA-GBE", "EQUIPAMENTOS", "VENTILADORES", "VENTILADORES DE ALTA PRESSÃO", "GABINETE DE EXAUSTÃO", "GVE", "unid."),
                    L("1218", "EQ-AR-UC-SPK", "EQUIPAMENTOS", "AR-CONDICIONADO", "UNIDADES CONDENSADORAS", "UNIDADE CONDENSADORA SPLIT CASSETE", "UC", "unid."),
                    L("9999", "EQ-AR-UC-NOV", "EQUIPAMENTOS", "AR-CONDICIONADO", "UNIDADES CONDENSADORAS", "CONDENSADORA NOVA", "UC", "unid."),
                },
            },
        });

        [Fact]
        public void Deco_fica_em_tipo_e_autor_em_instancia()
        {
            var cat = Catalogo();
            var valores = FormulasHierarquia.Montar(cat, cat.Itens[0], new DateTime(2026, 12, 10), "Henrique Viana Lima de Oliveira");
            var porNome = valores.ToDictionary(v => v.Parametro);

            Assert.False(porNome["CA_Código"].Instancia);
            Assert.False(porNome["CA_Data de Revisão"].Instancia);
            Assert.True(porNome[FormulasHierarquia.ParametroAutor].Instancia);
            Assert.Equal("Henrique Viana Lima de Oliveira", porNome[FormulasHierarquia.ParametroAutor].Valor);
        }

        [Fact]
        public void Gabinete_tem_par_por_CA_Exaustor_e_fica_todo_em_instancia()
        {
            var cat = Catalogo();
            var valores = FormulasHierarquia.Montar(cat, cat.Itens[1], new DateTime(2026, 12, 10)).ToDictionary(v => v.Parametro);

            Assert.Equal("if(CA_Exaustor, \"EQ-VT-VA-GBE\", \"EQ-VT-VA-GBI\")", FormulasHierarquia.Formula(valores["CA_Código"], true));
            Assert.All(valores.Values, v => Assert.True(v.Instancia));
            Assert.True(FormulasHierarquia.DeInstancia("CA_Exaustor", true));
            Assert.False(FormulasHierarquia.DeInstancia("CA_Potência", false));
            Assert.True(FormulasHierarquia.DeInstancia("CA_Empresa", false));
        }

        [Fact]
        public void OmniClass_pelo_codigo_pelo_prefixo_e_pela_planilha()
        {
            var cat = Catalogo();
            Assert.Equal("23.75.10.24.21.21", OmniClassDeco.Buscar(cat.Itens[0]).Numero);   // chiller
            Assert.Equal("23.75.35.17.11", OmniClassDeco.Buscar(cat.Itens[1]).Numero);      // gabinete
            Assert.Equal("23.75.10.24.21.11", OmniClassDeco.Buscar(cat.Itens[4]).Numero);   // código novo, pelo prefixo EQ-AR-UC-
            Assert.Null(OmniClassDeco.Buscar(new ItemHierarquia { Codigo = "XX-YY" }));
            Assert.Equal("23.99", OmniClassDeco.Buscar(new ItemHierarquia { Codigo = "EQ-AR-CA-CHI", OmniClass = "23.99" }).Numero);
        }

        [Theory]
        [InlineData("Henrique Viana Lima de Oliveira", "HVLO")]
        [InlineData("Thais Marcelle Martins de Souza", "TMMS")]
        [InlineData("Ângelo", "A")]
        [InlineData("Ana dos Santos e Silva", "ASS")]
        [InlineData("", "")]
        public void Sigla_pelas_iniciais_sem_particulas(string nome, string sigla) => Assert.Equal(sigla, Siglas.Gerar(nome));

        [Fact]
        public void Lista_da_equipe_aceita_cabecalhos_diferentes_e_gera_sigla()
        {
            var lista = ArquivoEquipe.Interpretar(new[]
            {
                "﻿Email;Nome completo;Sigla",
                "MEC2@cadariengenharia.com.br;Henrique Viana Lima de Oliveira;",
                "\"bim1@cadariengenharia.com.br\";\"Lucas Gomes\";LGX",
            });
            Assert.Equal(2, lista.Count);
            Assert.Equal("mec2@cadariengenharia.com.br", lista[0].Email);
            Assert.Equal("HVLO", lista[0].Sigla);
            Assert.Equal("LGX", lista[1].Sigla);

            // Formato do nomes_equipe.csv (Id,Name,Email): lê, mas o nome curto dá sigla curta.
            var curta = ArquivoEquipe.Interpretar(new[] { "Id,Name,Email", "48,Henrique,mec2@cadariengenharia.com.br" });
            Assert.Equal("H", curta.Single().Sigla);
        }
    }
}
