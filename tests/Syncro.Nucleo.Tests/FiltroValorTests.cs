using Syncro.Nucleo;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class FiltroValorTests
    {
        [Theory]
        [InlineData(ModoFiltro.Todos, "", "qualquer", true)]
        [InlineData(ModoFiltro.Contem, "pav", "1º Pavimento", true)]
        [InlineData(ModoFiltro.Contem, "cob", "1º Pavimento", false)]
        [InlineData(ModoFiltro.Igual, "térreo", " Térreo ", true)]
        [InlineData(ModoFiltro.Diferente, "Térreo", "Cobertura", true)]
        [InlineData(ModoFiltro.ComecaCom, "PCI-", "pci-101", true)]
        [InlineData(ModoFiltro.TerminaCom, "-R01", "A-101-R00", false)]
        [InlineData(ModoFiltro.Vazio, "", "  ", true)]
        [InlineData(ModoFiltro.Vazio, "", "x", false)]
        [InlineData(ModoFiltro.NaoVazio, "", "x", true)]
        [InlineData(ModoFiltro.NaoVazio, "", null, false)]
        public void Aceita_compara_sem_diferenciar_maiusculas(ModoFiltro modo, string texto, string valor, bool esperado)
        {
            Assert.Equal(esperado, new FiltroValor { Modo = modo, Texto = texto }.Aceita(valor));
        }

        [Fact]
        public void Diferenciar_maiusculas_quando_pedido()
        {
            var f = new FiltroValor { Modo = ModoFiltro.Igual, Texto = "PCI", DiferenciarMaiusculas = true };
            Assert.True(f.Aceita("PCI"));
            Assert.False(f.Aceita("pci"));
        }

        [Fact]
        public void Contem_sem_texto_aceita_tudo()
        {
            Assert.True(new FiltroValor { Modo = ModoFiltro.Contem }.Aceita("abc"));
        }

        [Fact]
        public void Transformacao_limpar_devolve_vazio()
        {
            Assert.Equal("", new TransformacaoTexto { Tipo = TipoTransformacao.Limpar }.Aplicar("valor"));
        }
    }
}
