using System.IO;
using System.Linq;
using System.Text;
using Syncro.Nucleo.TabelaPesquisa;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class TabelaPesquisaTests
    {
        // Formato dos CSVs da biblioteca (Z:\Biblioteca\Revit\03-Biblioteca\04-MEC\...).
        private const string Grelhas =
            ",CA_Tipo##other##,CA_Largura##length##millimeters,CA_Altura##length##millimeters,CA_Dimensões##other##,CA_Descrição##other##\r\n" +
            "AH,AH,225,75,225x75,GRELHA AH (BxH) 225x75mm\r\n" +
            "AH,AH,325,75,325x75,GRELHA AH (BxH) 325x75mm\r\n" +
            "\r\n" +
            "AGS-T,AGS-T,225,125,225x125,\"GRELHA AGS-T, ALUMÍNIO\"\r\n";

        [Fact]
        public void Le_cabecalho_tipos_e_chave()
        {
            var t = TabelaPesquisaCsv.Ler(Grelhas, @"Z:\pasta\GRELHAS.csv");

            Assert.Equal("GRELHAS", t.Nome);
            Assert.Equal(',', t.Separador);
            Assert.Equal(new[] { "CA_Tipo", "CA_Largura", "CA_Altura", "CA_Dimensões", "CA_Descrição" }, t.Colunas.Select(c => c.Nome));
            Assert.Equal("CA_Tipo", t.Chave.Nome);
            Assert.True(t.Chave.EhTexto);
            Assert.Equal("length", t.Colunas[1].Tipo);
            Assert.Equal("millimeters", t.Colunas[1].Unidade);
            Assert.False(t.Colunas[1].EhTexto);
            Assert.Equal(3, t.Linhas.Count);

            var tipos = t.Tipos();
            Assert.Equal(new[] { "AH", "AGS-T" }, tipos.Select(x => x.Nome));
            Assert.Equal(2, tipos[0].Linhas);
            Assert.Equal("AGS-T", tipos[1].ValorChave);
            Assert.Equal("GRELHA AGS-T, ALUMÍNIO", t.ValoresDa("CA_Descrição")[2]);
        }

        [Fact]
        public void Chave_numerica_usa_o_valor_da_primeira_linha_do_tipo()
        {
            var t = TabelaPesquisaCsv.Ler(",CA_Largura##length##millimeters,CA_Altura##length##millimeters\nVDF,147,147\nVDF,197,147\n", "VDF.csv");
            var tipo = Assert.Single(t.Tipos());
            Assert.Equal("147", tipo.ValorChave);
            Assert.False(t.Chave.EhTexto);
        }

        [Fact]
        public void Lixo_de_ponto_e_virgula_no_fim_nao_atrapalha()
        {
            var t = TabelaPesquisaCsv.Ler(",CA_Tipo##other##,d1##length##millimeters;;\n200,200,200;;\n", "x.csv");
            Assert.Equal(',', t.Separador);
            Assert.Equal("millimeters", t.Colunas[1].Unidade);
        }

        [Fact]
        public void Separador_ponto_e_virgula()
        {
            var t = TabelaPesquisaCsv.Ler(";CA_Tipo##other##;A##length##millimeters\nX;X;1,5\n", "x.csv");
            Assert.Equal(';', t.Separador);
            Assert.Equal("1,5", TabelaPesquisaCsv.Valor(t.Linhas[0], 2));
        }

        [Fact]
        public void Cabecalho_sem_parametros_da_erro()
        {
            Assert.Throws<InvalidDataException>(() => TabelaPesquisaCsv.Ler("só uma coluna\nx\n", "x.csv"));
            Assert.Throws<InvalidDataException>(() => TabelaPesquisaCsv.Ler("", "x.csv"));
        }

        [Fact]
        public void Decodifica_utf8_e_windows1252()
        {
            var texto = "AÇÃO – “x”";
            Assert.Equal(texto, TabelaPesquisaCsv.Decodificar(new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(texto)).ToArray()));
            Assert.Equal(texto, TabelaPesquisaCsv.Decodificar(Encoding.UTF8.GetBytes(texto)));
            // A, Ç, Ã, O, espaço, travessão (0x96), espaço, aspas curvas (0x93, 0x94) em Windows-1252
            var cp1252 = new byte[] { 0x41, 0xC7, 0xC3, 0x4F, 0x20, 0x96, 0x20, 0x93, 0x78, 0x94 };
            Assert.Equal(texto, TabelaPesquisaCsv.Decodificar(cp1252));
        }

        [Fact]
        public void Formulas_de_busca_como_na_rotina()
        {
            Assert.Equal("size_lookup(\"GRELHAS\", \"CA_Descrição\", \"NF\", CA_Tipo)", FormulasTabela.Busca("GRELHAS", "CA_Descrição", "CA_Tipo", true));
            Assert.Equal("size_lookup(\"GRELHAS\", \"CA_Largura\", 0, CA_Tipo)*1", FormulasTabela.Busca("GRELHAS", "CA_Largura", "CA_Tipo", false));
        }

        [Theory]
        [InlineData("1500W - 220V/ 1f", 1500, 220, 1)]
        [InlineData("750W-380V /3f", 750, 380, 3)]
        [InlineData(" 2200 W - 127 V/ 1 f", 2200, 127, 1)]
        public void Le_caracteristica_eletrica(string texto, int potencia, int tensao, int fases)
        {
            var c = CaracteristicaEletrica.Ler(texto);
            Assert.Equal((potencia, tensao, fases), (c.Potencia, c.Tensao, c.Fases));
        }

        [Fact]
        public void Caracteristica_fora_do_formato_volta_null() => Assert.Null(CaracteristicaEletrica.Ler("trifásico"));

        [Fact]
        public void Alimentacao_220V_monofasico_gera_if_encadeado()
        {
            Assert.Equal(
                "if(and(CA_Tensão=220, CA_Potência=100), \"100W - 220V/ 1f\", if(and(CA_Tensão=127, CA_Potência=100), \"100W - 127V/ 2f\", " +
                "if(and(CA_Tensão=220, CA_Potência=200), \"200W - 220V/ 1f\", if(and(CA_Tensão=127, CA_Potência=200), \"200W - 127V/ 2f\", \"NF\"))))",
                FormulasTabela.FormulaAlimentacao(new[] { 100, 200 }, 220, 1));
            Assert.Equal("if(CA_Potência=50, \"50W - 380V/ 3f\", \"N/A\")", FormulasTabela.FormulaAlimentacao(new[] { 50 }, 380, 3));
            Assert.Equal("\"NF\"", FormulasTabela.FormulaAlimentacao(new[] { 50 }, 440, 3));
        }

        [Fact]
        public void Regra_de_alimentacao_so_para_equipamentos_e_com_a_coluna()
        {
            var csv = ",CA_Modelo##other##,CA_Características Elétricas do equipamento##other##\n" +
                      "M1,M1,1500W - 220V/ 1f\nM2,M2,2000W - 220V/ 1f\nM3,M3,1500W - 220V/ 1f\n";
            var t = TabelaPesquisaCsv.Ler(csv, "VENT.csv");

            var regra = FormulasTabela.Alimentacao(t, "EQUIPAMENTOS");
            Assert.True(regra.Aplica);
            Assert.Equal(new[] { 1500, 2000 }, regra.Potencias);
            Assert.Null(regra.Motivo);
            Assert.StartsWith("if(and(CA_Tensão=220, CA_Potência=1500)", regra.Formula);

            Assert.False(FormulasTabela.Alimentacao(t, "REDE DE DUTOS").Aplica);
            Assert.False(FormulasTabela.Alimentacao(TabelaPesquisaCsv.Ler(Grelhas, "G.csv"), "EQUIPAMENTOS").Aplica);
        }

        [Fact]
        public void Regra_avisa_tensoes_diferentes()
        {
            var t = TabelaPesquisaCsv.Ler(",CA_Modelo##other##,CA_Características Elétricas do equipamento##other##\nA,A,100W - 220V/ 1f\nB,B,100W - 380V/ 3f\n", "x.csv");
            var regra = FormulasTabela.Alimentacao(t, "EQUIPAMENTOS");
            Assert.True(regra.Aplica);
            Assert.Equal(220, regra.Tensao);
            Assert.Contains("mais de uma tensão", regra.Motivo);
        }
    }
}
