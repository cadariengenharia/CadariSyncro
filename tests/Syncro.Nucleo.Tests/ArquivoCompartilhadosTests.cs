using System;
using System.IO;
using System.Linq;
using System.Text;
using Syncro.Nucleo.Parametros;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class ArquivoCompartilhadosTests : IDisposable
    {
        private const string T = "\t";
        private readonly string _arquivo = Path.Combine(Path.GetTempPath(), "syncro_sp_" + Guid.NewGuid().ToString("N") + ".txt");

        private static readonly string Exemplo = string.Join("\r\n", new[]
        {
            "# This is a Revit shared parameter file.",
            "# Do not edit manually.",
            "*META" + T + "VERSION" + T + "MINVERSION",
            "META" + T + "2" + T + "1",
            "*GROUP" + T + "ID" + T + "NAME",
            "GROUP" + T + "1" + T + "Cadari",
            "GROUP" + T + "2" + T + "AVAC",
            "*PARAM" + T + "GUID" + T + "NAME" + T + "DATATYPE" + T + "DATACATEGORY" + T + "GROUP" + T + "VISIBLE" + T + "DESCRIPTION" + T + "USERMODIFIABLE" + T + "HIDEWHENNOVALUE",
            "PARAM" + T + "a1b2c3d4-0000-0000-0000-000000000001" + T + "CA_Disciplina" + T + "TEXT" + T + "" + T + "1" + T + "1" + T + "Sigla" + T + "1" + T + "0",
            "PARAM" + T + "a1b2c3d4-0000-0000-0000-000000000002" + T + "CA_Vazão" + T + "autodesk.spec.aec.hvac:airFlow-2.0.0" + T + "" + T + "2" + T + "0" + T + "" + T + "0" + T + "1",
            "",
        });

        public void Dispose()
        {
            if (File.Exists(_arquivo)) File.Delete(_arquivo);
            if (File.Exists(_arquivo + ".bak")) File.Delete(_arquivo + ".bak");
        }

        [Fact]
        public void Le_grupos_e_parametros_com_flags()
        {
            var a = ArquivoCompartilhados.DeTexto(Exemplo);
            Assert.Equal(2, a.Grupos.Count);
            Assert.Equal(2, a.Parametros.Count);
            var vazao = a.Parametros[1];
            Assert.Equal("CA_Vazão", vazao.Nome);
            Assert.Equal(2, vazao.Grupo);
            Assert.False(vazao.Visivel);
            Assert.False(vazao.EditavelPeloUsuario);
            Assert.True(vazao.OcultarSemValor);
            Assert.Equal("autodesk.spec.aec.hvac:airFlow-2.0.0", vazao.TipoDado);
            Assert.Equal("Sigla", a.Parametros[0].Descricao);
        }

        [Fact]
        public void Regravar_sem_alterar_preserva_o_conteudo()
        {
            var a = ArquivoCompartilhados.DeTexto(Exemplo);
            Assert.Equal(Exemplo, a.ParaTexto());
        }

        [Fact]
        public void Salvar_em_utf16_com_backup_e_reler()
        {
            File.WriteAllText(_arquivo, Exemplo, new UnicodeEncoding(false, true));
            var a = ArquivoCompartilhados.Ler(_arquivo);
            a.Parametros[0].Descricao = "Sigla da disciplina\tcom tab";
            a.NovoGrupo("PCI");
            a.Salvar(_arquivo);

            Assert.True(File.Exists(_arquivo + ".bak"));
            var bytes = File.ReadAllBytes(_arquivo);
            Assert.Equal(0xFF, bytes[0]); // continua UTF-16 LE
            var b = ArquivoCompartilhados.Ler(_arquivo);
            Assert.Equal("Sigla da disciplina com tab", b.Parametros[0].Descricao);
            Assert.Equal(3, b.Grupos.Last().Id);
        }

        [Fact]
        public void Validar_aponta_nome_repetido_e_grupo_inexistente()
        {
            var a = ArquivoCompartilhados.DeTexto(Exemplo);
            a.Parametros[1].Nome = "ca_disciplina";
            a.Parametros[0].Grupo = 9;
            var p = a.Validar();
            Assert.Contains(p, x => x.StartsWith("Nome repetido", StringComparison.Ordinal));
            Assert.Contains(p, x => x.Contains("grupo 9"));
        }

        [Fact]
        public void Novo_guid_troca_a_identidade()
        {
            var a = ArquivoCompartilhados.DeTexto(Exemplo);
            var antes = a.Parametros[0].Guid;
            ArquivoCompartilhados.NovoGuid(a.Parametros[0]);
            Assert.NotEqual(antes, a.Parametros[0].Guid);
            Assert.True(Guid.TryParse(a.Parametros[0].Guid, out _));
        }
    }
}
