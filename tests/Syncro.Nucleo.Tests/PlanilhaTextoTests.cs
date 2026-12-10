using System;
using System.Collections.Generic;
using System.IO;
using Syncro.Nucleo;
using Syncro.Nucleo.Planilhas;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class PlanilhaTextoTests : IDisposable
    {
        private readonly string _arquivo = Path.Combine(Path.GetTempPath(), "syncro_" + Guid.NewGuid().ToString("N") + ".xlsx");

        public void Dispose()
        {
            if (File.Exists(_arquivo)) File.Delete(_arquivo);
        }

        [Fact]
        public void Xlsx_ida_e_volta_preserva_textos_abas_e_caracteres_especiais()
        {
            var abas = new List<AbaPlanilha>
            {
                new AbaPlanilha
                {
                    Nome = "Paredes / Portas",
                    Linhas = new List<List<string>>
                    {
                        new List<string> { "ID", "Família e tipo", "Comentários" },
                        new List<string> { "12345", "Parede <básica> & \"200\"", "linha 1\nlinha 2" },
                        new List<string> { "678", "", "ação" },
                    },
                },
                new AbaPlanilha { Nome = "Leia-me", Linhas = new List<List<string>> { new List<string> { "texto" } } },
            };
            PlanilhaXlsx.Escrever(_arquivo, abas);

            var lidas = PlanilhaXlsx.Ler(_arquivo);
            Assert.Equal(2, lidas.Count);
            Assert.Equal("Paredes _ Portas", lidas[0].Nome); // "/" não é aceito em nome de aba
            Assert.Equal("Parede <básica> & \"200\"", lidas[0].Linhas[1][1]);
            Assert.Equal("linha 1\nlinha 2", lidas[0].Linhas[1][2]);
            Assert.Equal("ação", lidas[0].Linhas[2][2]);
        }

        [Fact]
        public void Xlsx_com_estilos_aba_oculta_e_lista_suspensa_continua_legivel()
        {
            var dados = new AbaPlanilha { Nome = "Paredes" };
            dados.Linhas.Add(new List<string> { "ID", "Nível base" });
            dados.Linhas.Add(new List<string> { "1", "Térreo" });
            dados.DefinirEstilo(1, 0, EstiloCelula.SomenteLeitura);
            dados.DefinirEstilo(1, 1, EstiloCelula.Tipo);
            dados.Validacoes.Add(new ValidacaoLista { Coluna = 1, LinhaInicial = 2, LinhaFinal = 2, Origem = "'Listas'!$A$2:$A$3" });
            var listas = new AbaPlanilha { Nome = "Listas", Oculta = true };
            listas.Linhas.Add(new List<string> { "Níveis" });
            listas.Linhas.Add(new List<string> { "Térreo" });
            listas.Linhas.Add(new List<string> { "1º Pavimento" });
            PlanilhaXlsx.Escrever(_arquivo, new[] { dados, listas });

            Assert.Equal(EstiloCelula.Cabecalho, dados.Estilo(0, 0));
            Assert.Equal(EstiloCelula.Tipo, dados.Estilo(1, 1));
            Assert.Equal(EstiloCelula.Normal, dados.Estilo(5, 5));

            var lidas = PlanilhaXlsx.Ler(_arquivo);
            Assert.Equal("Térreo", lidas[0].Linhas[1][1]);
            Assert.Equal("1º Pavimento", lidas[1].Linhas[2][0]);

            using (var zip = System.IO.Compression.ZipFile.OpenRead(_arquivo))
            {
                string Ler(string nome) { using (var r = new StreamReader(zip.GetEntry(nome).Open())) return r.ReadToEnd(); }
                Assert.Contains("state=\"hidden\"", Ler("xl/workbook.xml"));
                var aba = Ler("xl/worksheets/sheet1.xml");
                Assert.Contains("<dataValidation type=\"list\"", aba);
                Assert.Contains("sqref=\"B2:B2\"", aba);
                Assert.Contains("s=\"2\"", aba); // tipo
            }
        }

        [Theory]
        [InlineData(0, "A")]
        [InlineData(25, "Z")]
        [InlineData(26, "AA")]
        [InlineData(701, "ZZ")]
        public void Coluna_converte_indice_e_volta(int indice, string letras)
        {
            Assert.Equal(letras, PlanilhaXlsx.Coluna(indice));
            Assert.Equal(indice, PlanilhaXlsx.IndiceColuna(letras));
        }

        [Fact]
        public void Transformacao_definir_com_campos_de_outros_parametros()
        {
            var t = new TransformacaoTexto { Tipo = TipoTransformacao.Definir, Texto = "{Nível} - {Marca}" };
            var campos = new Dictionary<string, string> { ["nível"] = "Térreo", ["Marca"] = "P01" };
            Assert.Equal("Térreo - P01", t.Aplicar("qualquer", campos));
        }

        [Fact]
        public void Transformacao_substituir_sem_diferenciar_maiusculas_e_com_cifrao()
        {
            var t = new TransformacaoTexto { Tipo = TipoTransformacao.Substituir, Texto = "planta", Substituto = "PL $1" };
            Assert.Equal("PL $1 Térreo", t.Aplicar("Planta Térreo"));
        }

        [Theory]
        [InlineData(TipoTransformacao.Prefixo, "X-", "abc", "X-abc")]
        [InlineData(TipoTransformacao.Sufixo, "-X", "abc", "abc-X")]
        [InlineData(TipoTransformacao.Maiusculas, "", "ação", "AÇÃO")]
        [InlineData(TipoTransformacao.LimparEspacos, "", "  a   b ", "a b")]
        public void Transformacoes_simples(TipoTransformacao tipo, string texto, string valor, string esperado)
        {
            Assert.Equal(esperado, new TransformacaoTexto { Tipo = tipo, Texto = texto }.Aplicar(valor));
        }

        [Fact]
        public void Numeracao_com_zeros_e_passo()
        {
            Assert.Equal(new[] { "A-101", "A-103", "A-105" }, Numeracao.Gerar("A-", 101, 2, 3, 3));
            Assert.Equal(new[] { "01", "02" }, Numeracao.Gerar("", 1, 1, 2, 2));
        }
    }
}
