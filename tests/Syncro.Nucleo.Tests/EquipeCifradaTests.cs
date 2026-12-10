using System.Collections.Generic;
using Syncro.Nucleo.Usuarios;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class EquipeCifradaTests
    {
        private static readonly List<MembroEquipe> Lista = new List<MembroEquipe>
        {
            new MembroEquipe { Email = "mec2@cadariengenharia.com.br", Nome = "Henrique Viana Lima de Oliveira", Sigla = "HVLO" },
            new MembroEquipe { Email = "hid2@cadariengenharia.com.br", Nome = "Nickolas Pinto Garcia" },
        };

        [Fact]
        public void Cada_pessoa_abre_a_propria_linha_pelo_email()
        {
            var conteudo = EquipeCifrada.Gerar(Lista);
            var h = EquipeCifrada.Buscar(conteudo, " MEC2@cadariengenharia.com.br ");
            Assert.Equal("Henrique Viana Lima de Oliveira", h.Nome);
            Assert.Equal("HVLO", h.Sigla);
            Assert.Equal("NPG", EquipeCifrada.Buscar(conteudo, "hid2@cadariengenharia.com.br").Sigla);
            Assert.Null(EquipeCifrada.Buscar(conteudo, "ninguem@cadariengenharia.com.br"));
        }

        [Fact]
        public void Arquivo_nao_tem_nome_nem_email_em_claro()
        {
            var conteudo = EquipeCifrada.Gerar(Lista);
            Assert.DoesNotContain("Henrique", conteudo);
            Assert.DoesNotContain("cadariengenharia", conteudo);
            Assert.StartsWith(EquipeCifrada.Cabecalho, conteudo);
        }

        [Fact]
        public void Linha_alterada_nao_abre()
        {
            var conteudo = EquipeCifrada.Gerar(Lista);
            var linhas = conteudo.Split('\n');
            var p = linhas[2].Trim().Split(';');
            var cifrado = p[2].ToCharArray();
            cifrado[5] = cifrado[5] == 'A' ? 'B' : 'A';
            p[2] = new string(cifrado);
            linhas[2] = string.Join(";", p);
            var alterado = string.Join("\n", linhas);
            var abertos = 0;
            foreach (var m in Lista) if (EquipeCifrada.Buscar(alterado, m.Email) != null) abertos++;
            Assert.Equal(1, abertos);
        }

        [Fact]
        public void Juntar_usa_ativos_do_nomes_equipe_e_nome_do_complemento()
        {
            var ativos = ArquivoEquipe.Interpretar(new[]
            {
                "Id,Name,Email",
                "48,Henrique,mec2@cadariengenharia.com.br",
                "67,Thais Marcelle Martins de Souza,hid3@cadariengenharia.com.br",
                "70,Jéssica Gonçalves,administrativo@cadariengenharia.com.br",
            });
            var complemento = ArquivoEquipe.Interpretar(new[]
            {
                "Email;Nome completo;Sigla",
                "mec2@cadariengenharia.com.br;Henrique Viana Lima de Oliveira;HVLO",
                "saiu@cadariengenharia.com.br;Pessoa Que Saiu;PQS",
            });
            var lista = EquipeCifrada.Juntar(ativos, complemento);
            Assert.Equal(2, lista.Count);
            Assert.Contains(lista, m => m.Email == "mec2@cadariengenharia.com.br" && m.Sigla == "HVLO");
            Assert.Contains(lista, m => m.Email == "hid3@cadariengenharia.com.br" && m.Sigla == "TMMS");
        }
    }
}
