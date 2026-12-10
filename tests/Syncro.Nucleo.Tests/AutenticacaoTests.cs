using System;
using System.IO;
using Syncro.Nucleo.Usuarios;
using Xunit;

namespace Syncro.Nucleo.Tests
{
    public class AutenticacaoTests : IDisposable
    {
        private readonly string _pasta = Path.Combine(Path.GetTempPath(), "syncro_auth_" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_pasta)) Directory.Delete(_pasta, true);
        }

        private ServicoAutenticacao Servico(string arquivoEmails = null) =>
            new ServicoAutenticacao(new RepositorioUsuarios(Path.Combine(_pasta, "usuarios.json")), new BaseEmailsCadari(arquivoEmails));

        [Fact]
        public void Criar_e_entrar_com_email_do_dominio_no_modo_provisorio()
        {
            var s = Servico();
            var criar = s.CriarConta("Fulano", "Fulano.Tal@CadariEngenharia.com.br ", "senha-forte", "senha-forte");
            Assert.True(criar.Ok, criar.Mensagem);
            Assert.Equal("fulano.tal@cadariengenharia.com.br", criar.Usuario.Email);

            Assert.True(s.Entrar("fulano.tal@cadariengenharia.com.br", "senha-forte").Ok);
            Assert.False(s.Entrar("fulano.tal@cadariengenharia.com.br", "errada").Ok);
        }

        [Fact]
        public void Senha_nao_fica_gravada_em_texto()
        {
            Servico().CriarConta("Fulano", "a@cadariengenharia.com.br", "senha-forte", "senha-forte");
            var conteudo = File.ReadAllText(Path.Combine(_pasta, "usuarios.json"));
            Assert.DoesNotContain("senha-forte", conteudo);
        }

        [Fact]
        public void Email_fora_do_dominio_nao_cria_conta()
        {
            var r = Servico().CriarConta("Fulano", "fulano@gmail.com", "senha-forte", "senha-forte");
            Assert.False(r.Ok);
            Assert.Contains("não está cadastrado", r.Mensagem);
        }

        [Fact]
        public void Com_arquivo_de_emails_so_quem_esta_na_lista_cria_conta()
        {
            Directory.CreateDirectory(_pasta);
            var lista = Path.Combine(_pasta, "emails.txt");
            File.WriteAllLines(lista, new[] { "  Autorizado@cadariengenharia.com.br", "outro@cadariengenharia.com.br" });
            var s = Servico(lista);

            Assert.True(s.CriarConta("A", "autorizado@cadariengenharia.com.br", "senha-forte", "senha-forte").Ok);
            Assert.False(s.CriarConta("B", "naolistado@cadariengenharia.com.br", "senha-forte", "senha-forte").Ok);
        }

        [Theory]
        [InlineData("", "a@cadariengenharia.com.br", "senha-forte", "senha-forte")]
        [InlineData("Nome", "a@cadariengenharia.com.br", "curta", "curta")]
        [InlineData("Nome", "a@cadariengenharia.com.br", "senha-forte", "senha-outra")]
        [InlineData("Nome", "sem-arroba", "senha-forte", "senha-forte")]
        public void Criar_conta_valida_os_campos(string nome, string email, string senha, string confirmacao)
        {
            Assert.False(Servico().CriarConta(nome, email, senha, confirmacao).Ok);
        }

        [Fact]
        public void Nao_cria_conta_duplicada()
        {
            var s = Servico();
            Assert.True(s.CriarConta("A", "a@cadariengenharia.com.br", "senha-forte", "senha-forte").Ok);
            Assert.False(s.CriarConta("A", "A@cadariengenharia.com.br", "senha-forte", "senha-forte").Ok);
        }

        [Fact]
        public void Sessao_salva_vale_e_pode_ser_apagada()
        {
            var arquivo = Path.Combine(_pasta, "sessao.json");
            ArquivoSessao.Salvar(arquivo, new Usuario { Email = "a@cadariengenharia.com.br", Nome = "A" });
            Assert.Equal("a@cadariengenharia.com.br", ArquivoSessao.Ler(arquivo).Email);
            ArquivoSessao.Apagar(arquivo);
            Assert.Null(ArquivoSessao.Ler(arquivo));
        }
    }
}
