using System.Collections.Generic;
using System.Linq;
using Syncro.Nucleo.InformacoesProjeto;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class InformacoesProjetoTests
    {
        /// <summary>Linha da aba com as colunas B..BP nas posições do Excel (A = 0).</summary>
        private static List<string> Linha(string codigo, string nome = "Edifício Sol", string cliente = "Patrimar",
            string rrt = "RRT 1", string art = "12345", string cidade = "Belo Horizonte", string uf = "MG",
            string endereco = "Rua A, 10", string proprietario = "Fulano Ltda", string cnpj = "00.000.000/0001-00")
        {
            var l = Enumerable.Repeat("", 68).ToList();
            l[1] = codigo; l[3] = nome; l[5] = cliente; l[33] = rrt; l[35] = art;
            l[36] = cidade; l[37] = uf; l[38] = endereco; l[66] = proprietario; l[67] = cnpj;
            return l;
        }

        private static List<List<string>> Aba(params List<string>[] dados)
        {
            var linhas = Enumerable.Range(0, RelacaoProjetos.PrimeiraLinha - 1).Select(_ => new List<string>()).ToList();
            linhas.AddRange(dados);
            return linhas;
        }

        [Fact]
        public void Acha_a_linha_pelo_codigo_e_vale_a_ultima_repetida()
        {
            var aba = Aba(Linha("CA-1485"), Linha("ca-1486", nome: "Primeira"), Linha("CA-1486", nome: "Segunda"));
            var l = RelacaoProjetos.Buscar(aba, "1486", out var repeticoes);
            Assert.Equal("Segunda", l.Nome);
            Assert.Equal(10, l.LinhaExcel);
            Assert.Equal(2, repeticoes);
            Assert.Null(RelacaoProjetos.Buscar(aba, "9999", out _));
        }

        [Fact]
        public void Disciplina_decide_art_e_responsavel()
        {
            Assert.True(RegrasInformacoesProjeto.UsaArt("Climatização e ventilação"));
            Assert.True(RegrasInformacoesProjeto.UsaArt("HIDROSSANITÁRIO"));
            Assert.False(RegrasInformacoesProjeto.UsaArt("Prevenção e combate a incêndio"));
            Assert.False(RegrasInformacoesProjeto.UsaArt(""));
            Assert.Equal("CA_CREA", RegrasInformacoesProjeto.Responsavel("Sanitário").ConselhoMarcado);
            Assert.Equal("CA_CAU", RegrasInformacoesProjeto.Responsavel("PCI").ConselhoMarcado);
        }

        [Fact]
        public void Valores_na_ordem_da_rotina_em_maiusculas()
        {
            var l = RelacaoProjetos.Buscar(Aba(Linha("CA-1", art: "12345,000000")), "1", out _);
            var v = RegrasInformacoesProjeto.Valores(l, "Climatização").Select(p => p.Value).ToList();
            Assert.Equal(new[] { "EDIFÍCIO SOL", "PATRIMAR", "MG", "RUA A, 10, BELO HORIZONTE - MG", "12345", "FULANO LTDA", "00.000.000/0001-00", "127" }, v);

            var semArt = RegrasInformacoesProjeto.Valores(l, "Incêndio").Select(p => p.Value).ToList();
            Assert.Equal("RRT 1", semArt[4]);
        }

        [Fact]
        public void Tensao_e_logo()
        {
            Assert.Equal(220, RegrasInformacoesProjeto.Tensao("ba"));
            Assert.Equal(0, RegrasInformacoesProjeto.Tensao("XX"));
            Assert.Equal(2, RegrasInformacoesProjeto.IndiceLogo("Abytá Incorporadora"));
            Assert.Equal(1, RegrasInformacoesProjeto.IndiceLogo(" patrimar "));
            Assert.Equal(-1, RegrasInformacoesProjeto.IndiceLogo("Outra"));
        }
    }
}
