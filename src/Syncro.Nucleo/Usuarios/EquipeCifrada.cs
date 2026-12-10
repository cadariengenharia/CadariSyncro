using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Syncro.Nucleo.Usuarios
{
    /// <summary>
    /// Lista da equipe cifrada, para ficar numa pasta que todos leem sem expor nome e e-mail de ninguém.
    /// Cada pessoa vira uma linha independente, cifrada com uma chave derivada do próprio e-mail (PBKDF2):
    /// o Syncro de cada máquina só abre a linha de quem está conectado. O arquivo não guarda e-mails em claro.
    ///
    /// Limite: quem tiver o arquivo e souber (ou adivinhar) um e-mail consegue abrir aquela linha. Protege contra
    /// leitura casual e cópia da lista; não é segredo forte. A fonte (nomes_equipe.csv e o complemento) continua
    /// só na pasta do TI.
    ///
    /// Formato (texto): linha 1 "SYNCRO-EQUIPE 1", linha 2 sal em base64, depois uma linha por pessoa:
    /// id;iv;cifrado;mac (base64). id = HMAC da chave (localiza a linha sem revelar o e-mail).
    /// O texto cifrado é "nome\nsigla\ndisciplinas" (disciplinas separadas por barra; arquivos antigos não têm a 3ª linha).
    /// </summary>
    public static class EquipeCifrada
    {
        /// <summary>Primeira linha do arquivo.</summary>
        public const string Cabecalho = "SYNCRO-EQUIPE 1";

        private const int Iteracoes = 50_000;

        /// <summary>Gera o conteúdo do arquivo cifrado. Linhas em ordem aleatória (não revelam a ordem da lista).</summary>
        public static string Gerar(IEnumerable<MembroEquipe> membros)
        {
            var sal = Aleatorio(16);
            var sb = new StringBuilder();
            sb.Append(Cabecalho).Append("\r\n").Append(Convert.ToBase64String(sal)).Append("\r\n");
            var linhas = new List<string>();
            foreach (var m in membros.Where(m => !string.IsNullOrWhiteSpace(m.Email) && !string.IsNullOrWhiteSpace(m.Nome)))
            {
                Chaves(m.Email, sal, out var cifra, out var mac, out var id);
                var iv = Aleatorio(16);
                var claro = Encoding.UTF8.GetBytes(m.Nome.Trim() + "\n" + (string.IsNullOrWhiteSpace(m.Sigla) ? Siglas.Gerar(m.Nome) : m.Sigla.Trim())
                    + "\n" + string.Join("/", m.Disciplinas ?? new List<string>()));
                byte[] cifrado;
                using (var aes = Aes.Create())
                {
                    aes.Key = cifra;
                    aes.IV = iv;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    using (var enc = aes.CreateEncryptor()) cifrado = enc.TransformFinalBlock(claro, 0, claro.Length);
                }
                var assinatura = Hmac(mac, iv.Concat(cifrado).ToArray());
                linhas.Add(string.Join(";", Convert.ToBase64String(id), Convert.ToBase64String(iv), Convert.ToBase64String(cifrado), Convert.ToBase64String(assinatura)));
            }
            foreach (var l in linhas.OrderBy(_ => Guid.NewGuid())) sb.Append(l).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>Procura a pessoa pelo e-mail no conteúdo do arquivo. Nulo se não estiver lá ou se o arquivo for inválido.</summary>
        public static MembroEquipe Buscar(string conteudo, string email)
        {
            if (string.IsNullOrWhiteSpace(conteudo) || string.IsNullOrWhiteSpace(email)) return null;
            var linhas = conteudo.Replace("\r", "").Split('\n');
            if (linhas.Length < 2 || linhas[0].Trim() != Cabecalho) return null;
            byte[] sal;
            try { sal = Convert.FromBase64String(linhas[1].Trim()); }
            catch (FormatException) { return null; }

            Chaves(email, sal, out var cifra, out var mac, out var id);
            var idTexto = Convert.ToBase64String(id);
            foreach (var linha in linhas.Skip(2))
            {
                var p = linha.Trim().Split(';');
                if (p.Length != 4 || p[0] != idTexto) continue;
                try
                {
                    var iv = Convert.FromBase64String(p[1]);
                    var cifrado = Convert.FromBase64String(p[2]);
                    if (!Iguais(Hmac(mac, iv.Concat(cifrado).ToArray()), Convert.FromBase64String(p[3]))) return null;
                    byte[] claro;
                    using (var aes = Aes.Create())
                    {
                        aes.Key = cifra;
                        aes.IV = iv;
                        aes.Mode = CipherMode.CBC;
                        aes.Padding = PaddingMode.PKCS7;
                        using (var dec = aes.CreateDecryptor()) claro = dec.TransformFinalBlock(cifrado, 0, cifrado.Length);
                    }
                    var partes = Encoding.UTF8.GetString(claro).Split('\n');
                    return new MembroEquipe
                    {
                        Email = ServicoAutenticacao.Normalizar(email),
                        Nome = partes[0],
                        Sigla = partes.Length > 1 ? partes[1] : Siglas.Gerar(partes[0]),
                        Disciplinas = partes.Length > 2 ? Rotinas.AbasSyncro.LerDisciplinas(partes[2]) : new List<string>(),
                    };
                }
                catch (Exception ex) when (ex is FormatException || ex is CryptographicException)
                {
                    return null;
                }
            }
            return null;
        }

        /// <summary>Lê o arquivo e procura a pessoa. Nunca lança (sem acesso, sem arquivo: nulo).</summary>
        public static MembroEquipe BuscarNoArquivo(string caminho, string email)
        {
            try { return string.IsNullOrWhiteSpace(caminho) || !File.Exists(caminho) ? null : Buscar(File.ReadAllText(caminho, Encoding.UTF8), email); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException)
            {
                return null;
            }
        }

        /// <summary>
        /// Junta as duas fontes do TI: quem está no nomes_equipe.csv (sincronizado com o FlowUp: entra e sai gente)
        /// com o nome completo e a sigla do complemento. Só entra quem tem nome completo (do complemento ou, se
        /// o Name do nomes_equipe já tiver duas palavras ou mais, dele). Disciplinas: as do complemento; sem
        /// nenhuma lá, as do nomes_equipe.csv.
        /// </summary>
        public static List<MembroEquipe> Juntar(IList<MembroEquipe> ativos, IList<MembroEquipe> complemento)
        {
            var porEmail = (complemento ?? new List<MembroEquipe>())
                .Where(c => !string.IsNullOrWhiteSpace(c.Email) && !string.IsNullOrWhiteSpace(c.Nome))
                .GroupBy(c => c.Email).ToDictionary(g => g.Key, g => g.First());
            var lista = new List<MembroEquipe>();
            foreach (var a in ativos)
            {
                if (porEmail.TryGetValue(a.Email, out var c))
                    lista.Add(new MembroEquipe
                    {
                        Email = a.Email,
                        Nome = c.Nome.Trim(),
                        Sigla = string.IsNullOrWhiteSpace(c.Sigla) ? Siglas.Gerar(c.Nome) : c.Sigla.Trim(),
                        Disciplinas = c.Disciplinas != null && c.Disciplinas.Count > 0 ? c.Disciplinas : a.Disciplinas,
                    });
                else if ((a.Nome ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length >= 3)
                    lista.Add(new MembroEquipe { Email = a.Email, Nome = a.Nome.Trim(), Sigla = Siglas.Gerar(a.Nome), Disciplinas = a.Disciplinas });
            }
            return lista;
        }

        private static void Chaves(string email, byte[] sal, out byte[] cifra, out byte[] mac, out byte[] id)
        {
            var senha = Encoding.UTF8.GetBytes(ServicoAutenticacao.Normalizar(email));
            byte[] bloco;
            using (var kdf = new Rfc2898DeriveBytes(senha, sal, Iteracoes)) bloco = kdf.GetBytes(64);
            cifra = bloco.Take(32).ToArray();
            mac = bloco.Skip(32).ToArray();
            id = Hmac(mac, Encoding.ASCII.GetBytes("id")).Take(16).ToArray();
        }

        private static byte[] Hmac(byte[] chave, byte[] dados)
        {
            using (var h = new HMACSHA256(chave)) return h.ComputeHash(dados);
        }

        private static bool Iguais(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            var d = 0;
            for (var i = 0; i < a.Length; i++) d |= a[i] ^ b[i];
            return d == 0;
        }

        private static byte[] Aleatorio(int n)
        {
            var b = new byte[n];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return b;
        }
    }
}
