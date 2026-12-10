using System.Collections.Generic;
using Syncro.Nucleo;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class PadraoNomeTests
    {
        private static readonly Dictionary<string, string> Folha = new Dictionary<string, string>
        {
            ["Numero da folha"] = "AVAC-101",
            ["Nome da folha"] = "Planta Térreo",
            ["Revisao"] = "R02",
            ["CA_Disciplina"] = "AVAC",
        };

        [Fact]
        public void Aplicar_substitui_campos_sem_diferenciar_maiusculas()
        {
            Assert.Equal("AVAC-101 - Planta Térreo - R02",
                PadraoNome.Aplicar("{numero da folha} - {Nome da folha} - {REVISAO}", Folha));
        }

        [Fact]
        public void Aplicar_aceita_parametro_do_modelo_com_nome_exato()
        {
            Assert.Equal("AVAC_AVAC-101", PadraoNome.Aplicar("{CA_Disciplina}_{Numero da folha}", Folha));
        }

        [Fact]
        public void Aplicar_campo_inexistente_vira_vazio_e_limpa_separador_solto()
        {
            Assert.Equal("AVAC-101", PadraoNome.Aplicar("{Numero da folha} - {Nao existe}", Folha));
        }

        [Fact]
        public void Aplicar_padrao_vazio_usa_numero_e_nome()
        {
            Assert.Equal("AVAC-101 - Planta Térreo", PadraoNome.Aplicar("", Folha));
        }

        [Theory]
        [InlineData("A/B:C*D", "A_B_C_D")]
        [InlineData("  nome   com  espacos  ", "nome com espacos")]
        [InlineData("", "sem_nome")]
        [InlineData("...", "sem_nome")]
        public void LimparNomeArquivo_remove_caracteres_invalidos(string entrada, string esperado)
        {
            Assert.Equal(esperado, PadraoNome.LimparNomeArquivo(entrada));
        }

        [Fact]
        public void TornarUnicos_numera_repetidos()
        {
            var r = PadraoNome.TornarUnicos(new[] { "A", "B", "a", "A" });
            Assert.Equal(new[] { "A", "B", "a (2)", "A (3)" }, r);
        }

        [Fact]
        public void Campos_lista_sem_repetir()
        {
            Assert.Equal(new[] { "Numero da folha", "Revisao" },
                PadraoNome.Campos("{Numero da folha}-{Revisao}-{numero da folha}"));
        }

        [Fact]
        public void OrdemNatural_coloca_2_antes_de_10()
        {
            var lista = new List<string> { "A-10", "A-2", "A-1", "B-1" };
            lista.Sort(OrdemNatural.Comparar);
            Assert.Equal(new[] { "A-1", "A-2", "A-10", "B-1" }, lista);
        }
    }
}
