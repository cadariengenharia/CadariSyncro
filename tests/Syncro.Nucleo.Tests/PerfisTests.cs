using System;
using System.IO;
using System.Linq;
using Syncro.Nucleo.Configuracao;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class PerfisTests : IDisposable
    {
        private readonly string _pasta = Path.Combine(Path.GetTempPath(), "syncro_perfis_" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_pasta)) Directory.Delete(_pasta, true);
        }

        private static Perfil Exemplo(string nome) => new Perfil
        {
            Nome = nome,
            Ferramenta = "exportar-folhas",
            Valores = { ["Padrao"] = "{Numero da folha} - {Nome da folha}", ["Pdf"] = "1", ["Cor"] = "2" },
        };

        [Fact]
        public void Salva_lista_e_le_valores()
        {
            var repo = new RepositorioPerfis(Path.Combine(_pasta, "local"));
            repo.Salvar(Exemplo("Entrega PCI / A1"));
            var lidos = repo.Listar("exportar-folhas");
            Assert.Single(lidos);
            var p = lidos[0];
            Assert.Equal("Entrega PCI / A1", p.Nome);
            Assert.True(p.Sim("Pdf"));
            Assert.False(p.Sim("Dwg"));
            Assert.Equal(2, p.Inteiro("Cor"));
            Assert.Equal("{Numero da folha} - {Nome da folha}", p.Texto("Padrao"));
        }

        [Fact]
        public void Perfis_da_rede_aparecem_depois_e_local_tem_prioridade()
        {
            var rede = new RepositorioPerfis(Path.Combine(_pasta, "rede"));
            rede.Salvar(Exemplo("Padrão Cadari"));
            rede.Salvar(Exemplo("Comum"));
            var local = new RepositorioPerfis(Path.Combine(_pasta, "local"), Path.Combine(_pasta, "rede"));
            local.Salvar(Exemplo("Comum"));

            var lista = local.Listar("exportar-folhas");
            Assert.Equal(new[] { "Comum", "Padrão Cadari" }, lista.Select(p => p.Nome));
            Assert.False(lista[0].DaRede);
            Assert.True(lista[1].DaRede);
        }

        [Fact]
        public void Excluir_remove_so_o_local_e_rede_inacessivel_nao_quebra()
        {
            var repo = new RepositorioPerfis(Path.Combine(_pasta, "local"), @"Z:\pasta\que\nao\existe");
            repo.Salvar(Exemplo("A"));
            Assert.True(repo.Excluir("exportar-folhas", "A"));
            Assert.Empty(repo.Listar("exportar-folhas"));
        }

        [Fact]
        public void Partes_do_nome_dividem_e_juntam_sem_perder_nada()
        {
            const string padrao = "PCI_{Numero da folha} - {Nome da folha}_R{Revisao}";
            var partes = ParteNome.Dividir(padrao);
            Assert.Equal(6, partes.Count);
            Assert.True(partes[1].EhCampo);
            Assert.Equal("Numero da folha", partes[1].Valor);
            Assert.Equal(" - ", partes[2].Valor);
            Assert.Equal(padrao, ParteNome.Juntar(partes));
        }

        [Fact]
        public void Partes_com_chave_sem_fechar_viram_texto()
        {
            var partes = ParteNome.Dividir("A {incompleto");
            Assert.Single(partes);
            Assert.False(partes[0].EhCampo);
        }
    }
}
