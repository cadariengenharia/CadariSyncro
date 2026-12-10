using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Syncro.Nucleo.Usuarios
{
    /// <summary>
    /// Lista de e-mails cadastrados da Cadari (quem pode criar conta).
    /// Lê um arquivo de texto com um e-mail por linha. Sem arquivo configurado, aceita
    /// qualquer e-mail do domínio da Cadari (modo provisório, até a base do TI estar disponível).
    /// </summary>
    public sealed class BaseEmailsCadari
    {
        /// <summary>Domínio aceito no modo provisório.</summary>
        public const string DominioCadari = "@cadariengenharia.com.br";

        private readonly string _arquivo;

        /// <summary>Cria a base apontando para o arquivo (pode ser nulo).</summary>
        public BaseEmailsCadari(string arquivo) { _arquivo = arquivo; }

        /// <summary>Verdadeiro quando ainda não há arquivo de e-mails e vale só o domínio.</summary>
        public bool ModoProvisorio => string.IsNullOrWhiteSpace(_arquivo) || !File.Exists(_arquivo);

        /// <summary>Confere se o e-mail pode criar conta.</summary>
        public bool Contem(string email)
        {
            email = ServicoAutenticacao.Normalizar(email);
            if (string.IsNullOrEmpty(email)) return false;
            if (ModoProvisorio) return email.EndsWith(DominioCadari, StringComparison.Ordinal);

            return File.ReadAllLines(_arquivo)
                .Select(ServicoAutenticacao.Normalizar)
                .Any(l => l == email);
        }
    }

    /// <summary>
    /// Guarda as contas em um arquivo JSON. Hoje o arquivo fica na máquina; quando o TI definir
    /// a base central, basta apontar o caminho para a rede (ou trocar esta classe).
    /// </summary>
    public sealed class RepositorioUsuarios
    {
        private static readonly object Trava = new object();
        private readonly string _arquivo;

        /// <summary>Cria o repositório no arquivo indicado.</summary>
        public RepositorioUsuarios(string arquivo) { _arquivo = arquivo; }

        /// <summary>Todas as contas.</summary>
        public List<Usuario> Todos()
        {
            lock (Trava)
            {
                if (!File.Exists(_arquivo)) return new List<Usuario>();
                try
                {
                    using (var fs = File.OpenRead(_arquivo))
                        return (List<Usuario>)new DataContractJsonSerializer(typeof(List<Usuario>)).ReadObject(fs)
                               ?? new List<Usuario>();
                }
                catch
                {
                    return new List<Usuario>();
                }
            }
        }

        /// <summary>Conta pelo e-mail, ou nulo.</summary>
        public Usuario Buscar(string email)
        {
            email = ServicoAutenticacao.Normalizar(email);
            return Todos().FirstOrDefault(u => u.Email == email);
        }

        /// <summary>Inclui ou substitui a conta (pelo e-mail).</summary>
        public void Salvar(Usuario usuario)
        {
            lock (Trava)
            {
                var todos = Todos().Where(u => u.Email != usuario.Email).ToList();
                todos.Add(usuario);
                Directory.CreateDirectory(Path.GetDirectoryName(_arquivo));
                using (var ms = new MemoryStream())
                {
                    new DataContractJsonSerializer(typeof(List<Usuario>)).WriteObject(ms, todos.OrderBy(u => u.Email).ToList());
                    File.WriteAllBytes(_arquivo, ms.ToArray());
                }
            }
        }
    }

    /// <summary>Regras de login e criação de conta (sem interface).</summary>
    public sealed class ServicoAutenticacao
    {
        private const int Iteracoes = 100_000;
        private const int TamanhoHash = 32;
        private static readonly Regex FormatoEmail = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");

        private readonly RepositorioUsuarios _repositorio;
        private readonly BaseEmailsCadari _base;

        /// <summary>Cria o serviço.</summary>
        public ServicoAutenticacao(RepositorioUsuarios repositorio, BaseEmailsCadari baseEmails)
        {
            _repositorio = repositorio;
            _base = baseEmails;
        }

        /// <summary>Senha mínima.</summary>
        public const int TamanhoMinimoSenha = 8;

        /// <summary>E-mail sem espaços e em minúsculas.</summary>
        public static string Normalizar(string email) => (email ?? "").Trim().ToLowerInvariant();

        /// <summary>Confere e-mail e senha.</summary>
        public ResultadoAutenticacao Entrar(string email, string senha)
        {
            email = Normalizar(email);
            if (email.Length == 0 || string.IsNullOrEmpty(senha)) return ResultadoAutenticacao.Falha("Preencha e-mail e senha.");

            var usuario = _repositorio.Buscar(email);
            if (usuario == null) return ResultadoAutenticacao.Falha("Não existe conta com este e-mail. Use Criar conta.");
            if (!SenhaConfere(senha, usuario)) return ResultadoAutenticacao.Falha("Senha incorreta.");

            usuario.UltimoAcesso = DateTime.UtcNow.ToString("o");
            _repositorio.Salvar(usuario);
            return ResultadoAutenticacao.Sucesso(usuario);
        }

        /// <summary>Cria a conta se o e-mail estiver na base da Cadari e ainda não tiver conta.</summary>
        public ResultadoAutenticacao CriarConta(string nome, string email, string senha, string confirmacao)
        {
            email = Normalizar(email);
            nome = (nome ?? "").Trim();
            if (nome.Length == 0) return ResultadoAutenticacao.Falha("Informe seu nome.");
            if (!FormatoEmail.IsMatch(email)) return ResultadoAutenticacao.Falha("E-mail inválido.");
            if (!_base.Contem(email))
                return ResultadoAutenticacao.Falha("Este e-mail não está cadastrado na Cadari. Fale com o TI.");
            if (_repositorio.Buscar(email) != null) return ResultadoAutenticacao.Falha("Já existe conta com este e-mail. Use Entrar.");
            if ((senha ?? "").Length < TamanhoMinimoSenha)
                return ResultadoAutenticacao.Falha($"A senha precisa de pelo menos {TamanhoMinimoSenha} caracteres.");
            if (senha != confirmacao) return ResultadoAutenticacao.Falha("As senhas não conferem.");

            var sal = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(sal);
            var usuario = new Usuario
            {
                Email = email,
                Nome = nome,
                Sal = Convert.ToBase64String(sal),
                HashSenha = Convert.ToBase64String(Hash(senha, sal)),
                CriadoEm = DateTime.UtcNow.ToString("o"),
            };
            _repositorio.Salvar(usuario);
            return ResultadoAutenticacao.Sucesso(usuario, "Conta criada.");
        }

        private static bool SenhaConfere(string senha, Usuario usuario)
        {
            try
            {
                var esperado = Convert.FromBase64String(usuario.HashSenha);
                var calculado = Hash(senha, Convert.FromBase64String(usuario.Sal));
                if (esperado.Length != calculado.Length) return false;
                var diferenca = 0;
                for (var i = 0; i < esperado.Length; i++) diferenca |= esperado[i] ^ calculado[i];
                return diferenca == 0;
            }
            catch
            {
                return false;
            }
        }

        private static byte[] Hash(string senha, byte[] sal)
        {
            using (var pbkdf2 = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(senha), sal, Iteracoes))
                return pbkdf2.GetBytes(TamanhoHash);
        }
    }

    /// <summary>Guarda a sessão em arquivo quando a pessoa marca "Manter conectado".</summary>
    public static class ArquivoSessao
    {
        /// <summary>Dias que a sessão salva vale.</summary>
        public const int DiasValidade = 30;

        /// <summary>Lê a sessão salva, se existir e não tiver expirado.</summary>
        public static Sessao Ler(string arquivo)
        {
            try
            {
                if (!File.Exists(arquivo)) return null;
                using (var fs = File.OpenRead(arquivo))
                {
                    var s = (Sessao)new DataContractJsonSerializer(typeof(Sessao)).ReadObject(fs);
                    if (s == null || !DateTime.TryParse(s.ExpiraEm, out var expira)) return null;
                    return expira.ToUniversalTime() > DateTime.UtcNow ? s : null;
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Salva a sessão com validade de <see cref="DiasValidade"/> dias.</summary>
        public static void Salvar(string arquivo, Usuario usuario)
        {
            var s = new Sessao
            {
                Email = usuario.Email,
                Nome = usuario.Nome,
                Sigla = string.IsNullOrWhiteSpace(usuario.Sigla) ? Siglas.Gerar(usuario.Nome) : usuario.Sigla,
                NomeConfirmado = usuario.NomeConfirmado,
                ExpiraEm = DateTime.UtcNow.AddDays(DiasValidade).ToString("o"),
            };
            Directory.CreateDirectory(Path.GetDirectoryName(arquivo));
            using (var ms = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(Sessao)).WriteObject(ms, s);
                File.WriteAllBytes(arquivo, ms.ToArray());
            }
        }

        /// <summary>Apaga a sessão salva.</summary>
        public static void Apagar(string arquivo)
        {
            try { if (File.Exists(arquivo)) File.Delete(arquivo); } catch { /* sem efeito */ }
        }
    }
}
