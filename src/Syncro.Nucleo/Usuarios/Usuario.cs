using System.Runtime.Serialization;

namespace Syncro.Nucleo.Usuarios
{
    /// <summary>Conta de usuário do Syncro. A senha nunca é guardada, só o hash com sal.</summary>
    [DataContract]
    public sealed class Usuario
    {
        /// <summary>E-mail da Cadari (chave da conta, em minúsculas).</summary>
        [DataMember(Order = 1)] public string Email { get; set; }

        /// <summary>Nome de exibição.</summary>
        [DataMember(Order = 2)] public string Nome { get; set; }

        /// <summary>Hash PBKDF2 da senha (Base64).</summary>
        [DataMember(Order = 3)] public string HashSenha { get; set; }

        /// <summary>Sal aleatório do hash (Base64).</summary>
        [DataMember(Order = 4)] public string Sal { get; set; }

        /// <summary>Data de criação (UTC, ISO 8601).</summary>
        [DataMember(Order = 5)] public string CriadoEm { get; set; }

        /// <summary>Último acesso (UTC, ISO 8601).</summary>
        [DataMember(Order = 6, EmitDefaultValue = false)] public string UltimoAcesso { get; set; }

        /// <summary>Sigla (ex.: HVLO). Vazia = gerada do nome.</summary>
        [DataMember(Order = 7, EmitDefaultValue = false)] public string Sigla { get; set; }

        /// <summary>A pessoa confirmou que o nome é o completo (usado em CA_Autor da Família).</summary>
        [DataMember(Order = 8, EmitDefaultValue = false)] public bool NomeConfirmado { get; set; }
    }

    /// <summary>Quem está usando o Syncro nesta sessão do Revit.</summary>
    [DataContract]
    public sealed class Sessao
    {
        /// <summary>E-mail da conta.</summary>
        [DataMember(Order = 1)] public string Email { get; set; }

        /// <summary>Nome de exibição.</summary>
        [DataMember(Order = 2)] public string Nome { get; set; }

        /// <summary>Até quando a sessão salva vale (UTC, ISO 8601).</summary>
        [DataMember(Order = 3)] public string ExpiraEm { get; set; }

        /// <summary>Sigla (ex.: HVLO).</summary>
        [DataMember(Order = 4, EmitDefaultValue = false)] public string Sigla { get; set; }

        /// <summary>Nome completo confirmado pela pessoa ou vindo da lista da equipe.</summary>
        [DataMember(Order = 5, EmitDefaultValue = false)] public bool NomeConfirmado { get; set; }

        /// <summary>Disciplinas da pessoa, vindas da lista da equipe (não são gravadas na sessão salva).</summary>
        public System.Collections.Generic.List<string> Disciplinas { get; set; } = new System.Collections.Generic.List<string>();
    }

    /// <summary>Resultado de entrar ou criar conta, com a mensagem para a pessoa.</summary>
    public sealed class ResultadoAutenticacao
    {
        private ResultadoAutenticacao(bool ok, string mensagem, Usuario usuario)
        {
            Ok = ok;
            Mensagem = mensagem;
            Usuario = usuario;
        }

        /// <summary>Deu certo.</summary>
        public bool Ok { get; }

        /// <summary>Mensagem curta para a tela (erro ou confirmação).</summary>
        public string Mensagem { get; }

        /// <summary>Conta, quando deu certo.</summary>
        public Usuario Usuario { get; }

        /// <summary>Sucesso.</summary>
        public static ResultadoAutenticacao Sucesso(Usuario usuario, string mensagem = null) =>
            new ResultadoAutenticacao(true, mensagem, usuario);

        /// <summary>Falha com motivo.</summary>
        public static ResultadoAutenticacao Falha(string mensagem) => new ResultadoAutenticacao(false, mensagem, null);
    }
}
