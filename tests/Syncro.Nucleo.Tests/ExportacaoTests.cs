using System;
using System.Linq;
using Syncro.Nucleo.Exportacao;
using Syncro.Nucleo.Planilhas;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class ExportacaoTests
    {
        private static readonly DateTime Agora = new DateTime(2026, 11, 11, 9, 5, 0);

        [Fact]
        public void Pasta_troca_variaveis_e_mantem_barras()
        {
            var r = VariaveisExportacao.ResolverPasta(@"Z:\Obras\CA-1439A\Entregas\{Data}_{Usuario}\{Hora}", Agora, "fulano.tal");
            Assert.Equal(@"Z:\Obras\CA-1439A\Entregas\2026-11-11_fulano.tal\0905", r);
        }

        [Fact]
        public void Pasta_mantem_chaves_desconhecidas_e_ignora_maiusculas()
        {
            Assert.Equal(@"C:\x\{Outro}\2026-11-11", VariaveisExportacao.ResolverPasta(@"C:\x\{Outro}\{data}", Agora, "u"));
        }

        [Fact]
        public void Variaveis_entram_no_nome_do_arquivo()
        {
            var valores = VariaveisExportacao.Valores(Agora, "fulano");
            valores["Numero da folha"] = "PCI-101";
            Assert.Equal("PCI-101 - 2026-11-11", PadraoNome.Aplicar("{Numero da folha} - {Data}", valores));
        }

        [Fact]
        public void Relatorio_tem_uma_linha_por_arquivo_e_marca_falhas()
        {
            var r = new ResultadoExportacao();
            r.Itens.Add(new ItemResultado { Projeto = "P", Folha = "A-1", Formato = "PDF", Arquivo = "a.pdf", Ok = true });
            r.Itens.Add(new ItemResultado { Projeto = "P", Folha = "A-2", Formato = "DWG", Arquivo = "b.dwg", Mensagem = "erro" });
            var aba = VariaveisExportacao.Relatorio(r);
            Assert.Equal(3, aba.Linhas.Count);
            Assert.Equal("Falha: erro", aba.Linhas[2][3]);
            Assert.Equal(EstiloCelula.SomenteLeitura, aba.Estilo(2, 3));
            Assert.Equal(EstiloCelula.Normal, aba.Estilo(1, 3));
        }

        [Fact]
        public void Ordenar_em_ordem_natural()
        {
            var r = VariaveisExportacao.Ordenar(new[] { "A-10", "A-2", "A-1" }, x => x);
            Assert.Equal(new[] { "A-1", "A-2", "A-10" }, r.ToArray());
        }
    }
}
