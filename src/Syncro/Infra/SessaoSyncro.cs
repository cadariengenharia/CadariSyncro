using System;
using System.Linq;
using Syncro.Interface.Login;
using Syncro.Nucleo.Configuracao;
using Syncro.Nucleo.Usuarios;

namespace Syncro.Infra
{
    /// <summary>
    /// Quem está conectado ao Syncro nesta sessão do Revit. Toda ferramenta passa por
    /// <see cref="Garantir"/> antes de rodar: sem conta, abre a tela de login.
    /// </summary>
    public static class SessaoSyncro
    {
        /// <summary>Sessão atual, ou nulo.</summary>
        public static Sessao Atual { get; private set; }

        /// <summary>Há alguém conectado.</summary>
        public static bool Ativa => Atual != null;

        /// <summary>Monta o serviço de contas a partir da configuração.</summary>
        public static ServicoAutenticacao CriarServico(out bool modoProvisorio)
        {
            var config = Contexto.Configuracao;
            var baseEmails = new BaseEmailsCadari(config.ArquivoEmailsCadari);
            modoProvisorio = baseEmails.ModoProvisorio;
            return new ServicoAutenticacao(new RepositorioUsuarios(config.ArquivoUsuariosEfetivo), baseEmails);
        }

        /// <summary>
        /// Garante que há alguém conectado: usa a sessão salva ou abre a tela de login.
        /// </summary>
        /// <returns>Falso se a pessoa fechar a tela sem entrar.</returns>
        public static bool Garantir(IntPtr janelaRevit)
        {
            if (Ativa) return true;

            Atual = ArquivoSessao.Ler(ConfiguracaoSyncro.CaminhoSessao);
            if (Ativa) { Completar(); return true; }

            var servico = CriarServico(out var provisorio);
            var janela = new JanelaLogin(servico, provisorio, Contexto.Configuracao.UltimoEmail);
            janela.ComDono(janelaRevit);
            if (janela.ShowDialog() != true || janela.Usuario == null) return false;

            var u = janela.Usuario;
            Atual = new Sessao { Email = u.Email, Nome = u.Nome, Sigla = u.Sigla, NomeConfirmado = u.NomeConfirmado };
            Completar();
            Contexto.Configuracao.UltimoEmail = u.Email;
            try { Contexto.Configuracao.Salvar(); } catch { /* preferência */ }
            if (janela.Manter) ArquivoSessao.Salvar(ConfiguracaoSyncro.CaminhoSessao, u);
            return true;
        }

        /// <summary>Desconecta e apaga a sessão salva.</summary>
        /// <summary>
        /// Nome completo e sigla: a lista da equipe (ArquivoEquipe) vale mais que a conta; sem lista, a sigla é
        /// gerada do nome da conta. A lista pode estar numa pasta sem acesso para alguns: aí só não é usada.
        /// </summary>
        public static void Completar()
        {
            if (Atual == null) return;
            var caminho = Contexto.Configuracao.ArquivoEquipeEfetivo;
            var email = ServicoAutenticacao.Normalizar(Atual.Email);
            var membro = caminho != null && caminho.EndsWith(".dat", StringComparison.OrdinalIgnoreCase)
                ? EquipeCifrada.BuscarNoArquivo(caminho, email)
                : ArquivoEquipe.Ler(caminho, out _).FirstOrDefault(m => string.Equals(m.Email, email, StringComparison.Ordinal));
            if (membro != null && !string.IsNullOrWhiteSpace(membro.Nome) && membro.Nome.Trim().Contains(" "))
            {
                Atual.Nome = membro.Nome.Trim();
                Atual.Sigla = membro.Sigla;
                Atual.NomeConfirmado = true;
            }
            if (string.IsNullOrWhiteSpace(Atual.Sigla)) Atual.Sigla = Siglas.Gerar(Atual.Nome);

            // Disciplinas (abas Sy-*, decisão 0007): da lista da equipe; sem lista acessível, as guardadas da última vez.
            if (membro != null)
            {
                Atual.Disciplinas = membro.Disciplinas ?? new System.Collections.Generic.List<string>();
                var texto = string.Join("/", Atual.Disciplinas);
                if (!string.Equals(texto, Contexto.Configuracao.DisciplinasSalvas ?? "", StringComparison.Ordinal))
                {
                    Contexto.Configuracao.DisciplinasSalvas = texto;
                    try { Contexto.Configuracao.Salvar(); } catch { /* preferência */ }
                }
            }
            else Atual.Disciplinas = Nucleo.Rotinas.AbasSyncro.LerDisciplinas(Contexto.Configuracao.DisciplinasSalvas);
        }

        /// <summary>
        /// Grava o nome completo (e a sigla gerada dele) na conta do Syncro e na sessão salva.
        /// Usado pela ferramenta Conta e quando o Autor da família precisa do nome completo.
        /// </summary>
        public static void AtualizarNome(string nomeCompleto)
        {
            if (Atual == null || string.IsNullOrWhiteSpace(nomeCompleto)) return;
            nomeCompleto = string.Join(" ", nomeCompleto.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            Atual.Nome = nomeCompleto;
            Atual.Sigla = Siglas.Gerar(nomeCompleto);
            Atual.NomeConfirmado = true;
            var repositorio = new RepositorioUsuarios(Contexto.Configuracao.ArquivoUsuariosEfetivo);
            var u = repositorio.Buscar(Atual.Email);
            if (u == null) return;
            u.Nome = nomeCompleto;
            u.Sigla = Atual.Sigla;
            u.NomeConfirmado = true;
            try { repositorio.Salvar(u); } catch { /* conta em pasta sem escrita: vale para esta sessão */ }
            if (ArquivoSessao.Ler(ConfiguracaoSyncro.CaminhoSessao) != null)
                try { ArquivoSessao.Salvar(ConfiguracaoSyncro.CaminhoSessao, u); } catch { /* idem */ }
        }

        public static void Sair()
        {
            Atual = null;
            ArquivoSessao.Apagar(ConfiguracaoSyncro.CaminhoSessao);
        }
    }
}
