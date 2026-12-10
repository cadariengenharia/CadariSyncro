using System.Collections.Generic;
using Syncro.Nucleo.Json;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class JsonSimplesTests
    {
        private sealed class Exemplo
        {
            public string Nome { get; set; } = "Ação \"x\"";
            public int Quantidade { get; set; } = 3;
            public bool Ativo { get; set; } = true;
            public List<string> Itens { get; set; } = new List<string> { "a", null };
        }

        [Fact]
        public void Escreve_objeto_com_propriedades_publicas()
        {
            Assert.Equal("{\"Nome\":\"Ação \\\"x\\\"\",\"Quantidade\":3,\"Ativo\":true,\"Itens\":[\"a\",null]}",
                JsonSimples.Escrever(new Exemplo()));
        }

        [Fact]
        public void Escapa_tags_para_poder_ir_dentro_de_script()
        {
            Assert.Equal("\"\\u003c/script\\u003e\"", JsonSimples.Escrever("</script>"));
        }

        [Fact]
        public void Le_e_reescreve_mensagem_da_janela()
        {
            var obj = JsonSimples.Ler("{ \"id\": 7, \"metodo\": \"preencher\", \"dados\": { \"item\": 3, \"parametros\": [\"CA_Peso\", \"CA_Área\"], \"ok\": false, \"nada\": null, \"t\": \"a\\nb\\u00e7\" } }");

            Assert.Equal(7.0, JsonSimples.Campo(obj, "id"));
            Assert.Equal("preencher", JsonSimples.Texto(obj, "metodo"));
            var dados = JsonSimples.Campo(obj, "dados");
            Assert.Equal("3", JsonSimples.Texto(dados, "item"));
            Assert.Equal(new[] { "CA_Peso", "CA_Área" }, JsonSimples.Textos(dados, "parametros"));
            Assert.False(JsonSimples.Booleano(dados, "ok", true));
            Assert.Null(JsonSimples.Campo(dados, "nada"));
            Assert.Equal("a\nbç", JsonSimples.Texto(dados, "t"));
        }

        [Theory]
        [InlineData("{")]
        [InlineData("[1,]")]
        [InlineData("\"sem fim")]
        [InlineData("{} x")]
        public void Texto_invalido_da_erro(string json) =>
            Assert.Throws<System.FormatException>(() => JsonSimples.Ler(json));

        [Fact]
        public void Numeros_e_dicionarios()
        {
            Assert.Equal("{\"a\":1.5,\"b\":-2}", JsonSimples.Escrever(new Dictionary<string, object> { ["a"] = 1.5, ["b"] = -2 }));
            Assert.Equal(-12.5e3, JsonSimples.Ler("-12.5e3"));
        }
    }
}
