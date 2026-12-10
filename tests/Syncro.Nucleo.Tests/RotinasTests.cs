using System.Collections.Generic;
using System.IO;
using System.Linq;
using Syncro.Nucleo.Rotinas;
using Syncro.Nucleo.Usuarios;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class AbasSyncroTests
    {
        [Fact]
        public void Hid_ve_hid_e_pci()
        {
            Assert.Equal(new[] { "Sy-HID", "Sy-PCI" }, AbasSyncro.AbasDaPessoa(new[] { "HID" }, false));
        }

        [Fact]
        public void Pci_ve_so_pci()
        {
            Assert.Equal(new[] { "Sy-PCI" }, AbasSyncro.AbasDaPessoa(new[] { "PCI" }, false));
        }

        [Fact]
        public void Sy_bim_pela_lista_ou_ligada_pela_pessoa()
        {
            Assert.Equal(new[] { "Sy-BIM", "Sy-MEC" }, AbasSyncro.AbasDaPessoa(new[] { "MEC", "BIM" }, false));
            Assert.Equal(new[] { "Sy-BIM", "Sy-PCI" }, AbasSyncro.AbasDaPessoa(new[] { "PCI" }, true));
            Assert.Equal(new[] { "Sy-BIM" }, AbasSyncro.AbasDaPessoa(null, true));
            Assert.Empty(AbasSyncro.AbasDaPessoa(new string[0], false));
        }

        [Fact]
        public void Le_disciplinas_com_varios_separadores_e_sinonimo()
        {
            Assert.Equal(new List<string> { "MEC", "BIM" }, AbasSyncro.LerDisciplinas("mec/BIM"));
            Assert.Equal(new List<string> { "HID", "PCI" }, AbasSyncro.LerDisciplinas("HIS; pci, xyz"));
            Assert.Empty(AbasSyncro.LerDisciplinas(""));
        }

        [Fact]
        public void Lista_da_equipe_le_coluna_disciplina()
        {
            var lista = ArquivoEquipe.Interpretar(new[] { "Email;Nome completo;Sigla;Disciplina", "a@x.com;Ana Maria Souza;;HID", "b@x.com;Bruno Lima Alves;;MEC/BIM" });
            Assert.Equal(new List<string> { "HID" }, lista[0].Disciplinas);
            Assert.Equal(new List<string> { "MEC", "BIM" }, lista[1].Disciplinas);
        }

        [Fact]
        public void Lista_cifrada_guarda_disciplinas()
        {
            var conteudo = EquipeCifrada.Gerar(new[] { new MembroEquipe { Email = "a@x.com", Nome = "Ana Maria Souza", Disciplinas = new List<string> { "HID", "BIM" } } });
            var m = EquipeCifrada.Buscar(conteudo, "a@x.com");
            Assert.Equal(new List<string> { "HID", "BIM" }, m.Disciplinas);
        }

        [Fact]
        public void Juntar_usa_disciplina_do_nomes_equipe_quando_complemento_nao_tem()
        {
            var ativos = new List<MembroEquipe> { new MembroEquipe { Email = "a@x.com", Nome = "Ana", Disciplinas = new List<string> { "PCI" } } };
            var comp = new List<MembroEquipe> { new MembroEquipe { Email = "a@x.com", Nome = "Ana Maria Souza" } };
            Assert.Equal(new List<string> { "PCI" }, EquipeCifrada.Juntar(ativos, comp)[0].Disciplinas);
        }
    }

    public class CatalogoRotinasTests
    {
        private const string Catalogo = @"{ ""Rotinas"": [
            { ""Id"": ""pci-links"", ""Nome"": ""Links+"", ""Disciplina"": ""pci"", ""Painel"": ""Geral"", ""Arquivo"": ""PCI\\links.dyn"", ""VersoesRevit"": ""2025-2026"" },
            { ""Id"": ""pci-links"", ""Nome"": ""Repetida"", ""Disciplina"": ""PCI"", ""Painel"": ""Geral"", ""Arquivo"": ""a.dyn"" },
            { ""Id"": ""Errado Id"", ""Nome"": ""X"", ""Disciplina"": ""PCI"", ""Painel"": ""Geral"", ""Arquivo"": ""a.dyn"" },
            { ""Id"": ""ele-x"", ""Nome"": ""X"", ""Disciplina"": ""ELE"", ""Painel"": ""Geral"", ""Arquivo"": ""a.dyn"" }
        ] }";

        [Fact]
        public void Le_catalogo_da_equipe_e_ignora_invalidos()
        {
            var problemas = new List<string>();
            var lista = CatalogoRotinas.Interpretar(Catalogo, @"C:\pub\rotinas", false, problemas);

            var r = Assert.Single(lista);
            Assert.Equal("Sy-PCI", r.Aba);
            Assert.Equal("PCI", r.Disciplina);
            Assert.Equal(Path.GetFullPath(@"C:\pub\rotinas\PCI\links.dyn"), r.CaminhoArquivo);
            Assert.Equal("SyR_pci-links", r.NomeBotao);
            Assert.Equal(3, problemas.Count);
        }

        [Fact]
        public void Rotinas_proprias_vao_e_voltam()
        {
            var original = new[] { new RotinaDynamo { Id = "propria-somar", Nome = "Somar", Arquivo = @"D:\minhas\somar.dyn", Icone = @"D:\i.png", Propria = true } };
            var lidas = CatalogoRotinas.Interpretar(CatalogoRotinas.Escrever(original), null, true, new List<string>());

            var r = Assert.Single(lidas);
            Assert.True(r.Propria);
            Assert.Equal("Personalização", r.Aba);
            Assert.Equal(@"D:\minhas\somar.dyn", r.CaminhoArquivo);
            Assert.Equal(@"D:\i.png", r.CaminhoIcone);
        }

        [Fact]
        public void Novo_id_proprio_sem_acento_e_sem_repetir()
        {
            Assert.Equal("propria-n-hidrantes", CatalogoRotinas.NovoIdProprio("Nº Hidrantes", null));
            Assert.Equal("propria-somar-2", CatalogoRotinas.NovoIdProprio("SOMAR", new[] { "propria-somar" }));
        }

        [Theory]
        [InlineData("2022-2026", "2025", true)]
        [InlineData("2022-2024", "2025", false)]
        [InlineData("2025+", "2026", true)]
        [InlineData("2024", "2025", false)]
        [InlineData("2022, 2025-2026", "2025", true)]
        [InlineData("", "2025", true)]
        public void Faixa_de_versoes(string faixa, string versao, bool esperado)
        {
            Assert.Equal(esperado, FaixaVersoes.Contem(faixa, versao));
        }
    }

    public class ArquivoDynTests
    {
        private const string Dyn = @"{
  ""Uuid"": ""x"",
  ""NodeLibraryDependencies"": [
    { ""Name"": ""Genius Loci"", ""Version"": ""2024.5.29"", ""ReferenceType"": ""Package"", ""Nodes"": [""a""] },
    { ""Name"": ""Data-Shapes"", ""Version"": ""2025.3.118"", ""ReferenceType"": ""Package"", ""Nodes"": [""b""] },
    { ""Name"": ""Marca_Cadari.jpg"", ""ReferenceType"": ""External"", ""Nodes"": [""c""] }
  ],
  ""View"": { ""Dynamo"": { ""Version"": ""3.3.0.6316"", ""RunType"": ""Manual"" } }
}";

        [Fact]
        public void Le_pacotes_externos_e_versao()
        {
            var info = ArquivoDyn.Interpretar(Dyn);
            Assert.Equal("3.3.0.6316", info.VersaoDynamo);
            Assert.Equal(new[] { "Genius Loci", "Data-Shapes" }, info.Pacotes.Select(p => p.Nome));
            Assert.Equal("2024.5.29", info.Pacotes[0].Versao);
            Assert.Equal(new[] { "Marca_Cadari.jpg" }, info.Externos);
            Assert.True(info.ComJanela);
        }

        [Fact]
        public void Formato_antigo_avisa()
        {
            Assert.Throws<InvalidDataException>(() => ArquivoDyn.Interpretar("<Workspace Version=\"1.3\"></Workspace>"));
        }

        [Fact]
        public void Escolhe_versao_do_pacote_para_o_dynamo()
        {
            var publicadas = new[]
            {
                new VersaoPublicada { Versao = "2024.1.1", VersaoDynamo = "2.19.3" },
                new VersaoPublicada { Versao = "2025.3.118", VersaoDynamo = "3.3.0" },
                new VersaoPublicada { Versao = "2025.3.120", VersaoDynamo = "3.3.0.6316" },
                new VersaoPublicada { Versao = "2026.4.2", VersaoDynamo = "3.6.1.9956" },
            };
            Assert.Equal("2025.3.118", VersoesDynamo.Escolher(publicadas, "3.3.0.6316", "2025.3.118"));
            Assert.Equal("2025.3.120", VersoesDynamo.Escolher(publicadas, "3.3.0.6316", "2026.4.2"));
            Assert.Equal("2024.1.1", VersoesDynamo.Escolher(publicadas, "2.19.4", null));
            Assert.Null(VersoesDynamo.Escolher(publicadas, "2.10.1.3976", null));
            Assert.Equal("3.3", VersoesDynamo.Pasta("3.3.0.6316"));
        }
    }
}
