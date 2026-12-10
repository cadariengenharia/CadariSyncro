using System;
using System.IO;
using Syncro.Nucleo.Configuracao;
using Syncro.Nucleo.Ferramentas;
using Syncro.Nucleo.Telemetria;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class TelemetriaTests : IDisposable
    {
        private readonly string _pasta = Path.Combine(Path.GetTempPath(), "syncro_testes_" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_pasta)) Directory.Delete(_pasta, true);
        }

        private static RegistroExecucao Exemplo() => new RegistroExecucao
        {
            DataHora = "2026-11-09T13:00:00.0000000Z",
            DuracaoMs = 1234,
            Usuario = "fulano.tal",
            Maquina = "CAD-01",
            VersaoRevit = "2025",
            VersaoSyncro = "0.1.0",
            FerramentaId = "exportar-folhas",
            FerramentaVersao = "0.1.0",
            Documento = "Projeto \"teste\".rvt",
            Resultado = "Sucesso",
            Mensagem = "3 arquivo(s)\nok",
        };

        [Fact]
        public void Json_ida_e_volta_preserva_campos_e_fica_em_uma_linha()
        {
            var json = LogUso.ParaJson(Exemplo());
            Assert.DoesNotContain("\n", json);
            var volta = LogUso.DeJson(json);
            Assert.Equal("Projeto \"teste\".rvt", volta.Documento);
            Assert.Equal(1234, volta.DuracaoMs);
            Assert.Equal("3 arquivo(s)\nok", volta.Mensagem);
            Assert.Null(volta.Detalhe);
        }

        [Fact]
        public void Registrar_grava_uma_linha_por_execucao_no_arquivo_do_mes()
        {
            var log = new LogUso(_pasta, null, "");
            Assert.Empty(log.Registrar(Exemplo()));
            Assert.Empty(log.Registrar(Exemplo()));

            var arquivo = Path.Combine(_pasta, "2026-11_fulano.tal.jsonl");
            Assert.True(File.Exists(arquivo));
            Assert.Equal(2, File.ReadAllLines(arquivo).Length);
        }

        [Fact]
        public void Registrar_pasta_invalida_devolve_falha_sem_excecao()
        {
            var log = new LogUso("Z:\\<invalida>");
            Assert.Single(log.Registrar(Exemplo()));
        }

        [Fact]
        public void Configuracao_inexistente_ou_invalida_usa_padroes()
        {
            Assert.Null(ConfiguracaoSyncro.Carregar(Path.Combine(_pasta, "nao_existe.json")).PastaLogCentral);

            Directory.CreateDirectory(_pasta);
            var ruim = Path.Combine(_pasta, "ruim.json");
            File.WriteAllText(ruim, "{ isto nao e json");
            Assert.NotNull(ConfiguracaoSyncro.Carregar(ruim));
        }

        [Fact]
        public void Configuracao_salva_e_recarrega()
        {
            var caminho = Path.Combine(_pasta, "config.json");
            new ConfiguracaoSyncro { PastaLogCentral = @"\\servidor\syncro\logs", PadraoNomeExportacao = "{Revisao}" }.Salvar(caminho);
            var c = ConfiguracaoSyncro.Carregar(caminho);
            Assert.Equal(@"\\servidor\syncro\logs", c.PastaLogCentral);
            Assert.Equal("{Revisao}", c.PadraoNomeExportacao);
        }

        [Fact]
        public void Manifesto_valido_passa_e_id_invalido_falha()
        {
            var m = new ManifestoFerramenta
            {
                Id = "exportar-folhas", Nome = "Exportar folhas", Versao = "1.0.0", Autor = "Cadari",
                Descricao = "x", Painel = "Documentação", VersoesRevit = "2022-2026",
            };
            m.Validar();

            m.Id = "Exportar Folhas";
            Assert.Throws<InvalidOperationException>(() => m.Validar());

            m.Id = "ok";
            m.Versao = "1.0";
            Assert.Throws<InvalidOperationException>(() => m.Validar());
        }
    }
}
