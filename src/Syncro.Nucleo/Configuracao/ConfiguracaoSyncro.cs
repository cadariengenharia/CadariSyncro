using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Syncro.Nucleo.Configuracao
{
    /// <summary>
    /// Configuração do Syncro, lida de <c>%AppData%\Cadari\Syncro\config.json</c>.
    /// Arquivo ausente ou inválido não impede o Syncro de abrir: valem os padrões.
    /// </summary>
    [DataContract]
    public sealed class ConfiguracaoSyncro
    {
        /// <summary>Pasta central de logs (Fase 2). Vazio = só log local.</summary>
        [DataMember(EmitDefaultValue = false)] public string PastaLogCentral { get; set; }

        /// <summary>Padrão de nome dos arquivos exportados.</summary>
        [DataMember(EmitDefaultValue = false)] public string PadraoNomeExportacao { get; set; }

        /// <summary>Última pasta usada na exportação.</summary>
        [DataMember(EmitDefaultValue = false)] public string UltimaPastaExportacao { get; set; }

        /// <summary>Tema das janelas: Claro, Escuro ou Azul (na tela: Branco, Preto e Azul).</summary>
        [DataMember(EmitDefaultValue = false)] public string Tema { get; set; }

        /// <summary>Arquivo texto com os e-mails cadastrados da Cadari (um por linha). Vazio = só o domínio.</summary>
        [DataMember(EmitDefaultValue = false)] public string ArquivoEmailsCadari { get; set; }

        /// <summary>
        /// Lista da equipe (CSV com Email, Nome completo e Sigla) numa pasta que todos possam ler. Dá o nome completo
        /// (Autor da família) e a sigla (log). Vazio ou sem acesso = nome da conta do Syncro e sigla gerada dele.
        /// </summary>
        [DataMember(EmitDefaultValue = false)] public string ArquivoEquipe { get; set; }

        /// <summary>
        /// Pasta de publicação do Syncro no servidor, informada pelo carregador (variável SYNCRO_PUBLICACAO).
        /// Nulo quando o Syncro foi instalado direto (desenvolvimento).
        /// </summary>
        public static string PastaPublicacao
        {
            get
            {
                var p = Environment.GetEnvironmentVariable("SYNCRO_PUBLICACAO");
                return string.IsNullOrWhiteSpace(p) ? null : p.Trim();
            }
        }

        /// <summary>
        /// Lista da equipe usada: a do config.json; vazio, a lista cifrada da publicação (dados\equipe.dat).
        /// Arquivo .dat = cifrado (<see cref="Usuarios.EquipeCifrada"/>); outro = CSV.
        /// </summary>
        public string ArquivoEquipeEfetivo => !string.IsNullOrWhiteSpace(ArquivoEquipe) ? ArquivoEquipe
            : PastaPublicacao == null ? null : Path.Combine(PastaPublicacao, "dados", "equipe.dat");

        /// <summary>
        /// Completa os campos vazios com os da configuração padrão da empresa (config\config.padrao.json da publicação).
        /// O que a pessoa já tem no config.json dela continua valendo.
        /// </summary>
        public void CompletarCom(ConfiguracaoSyncro padrao)
        {
            if (padrao == null) return;
            foreach (var prop in typeof(ConfiguracaoSyncro).GetProperties())
            {
                if (prop.PropertyType != typeof(string) || !prop.CanRead || !prop.CanWrite) continue;
                if (string.IsNullOrWhiteSpace((string)prop.GetValue(this)))
                {
                    var v = (string)prop.GetValue(padrao);
                    if (!string.IsNullOrWhiteSpace(v)) prop.SetValue(this, v);
                }
            }
        }

        /// <summary>Arquivo das contas do Syncro. Vazio = %AppData%\Cadari\Syncro\usuarios.json.</summary>
        [DataMember(EmitDefaultValue = false)] public string ArquivoUsuarios { get; set; }

        /// <summary>Pasta da rede com perfis compartilhados pela equipe (só leitura). Vazio = sem perfis da rede.</summary>
        [DataMember(EmitDefaultValue = false)] public string PastaPerfisRede { get; set; }

        /// <summary>Planilha da hierarquia BIM (CA_Ordem-Hieraquica-BIM.xlsx) usada pelo Preencher hierarquia. Vazio = pergunta na primeira vez.</summary>
        [DataMember(EmitDefaultValue = false)] public string PlanilhaHierarquiaBim { get; set; }

        /// <summary>
        /// Planilha RELAÇÃO DE PROJETOS (.xlsm) lida pelo Informações de projeto. Vazio: Z:\Publico\RELAÇÃO DE PROJETOS.xlsm.
        /// </summary>
        [DataMember(EmitDefaultValue = false)] public string PlanilhaRelacaoProjetos { get; set; }

        /// <summary>
        /// Pasta do catálogo de rotinas Dynamo da equipe (com o rotinas.json). Vazio: a pasta rotinas da publicação.
        /// </summary>
        [DataMember(EmitDefaultValue = false)] public string PastaRotinas { get; set; }

        /// <summary>A pessoa ligou a aba Sy-BIM na Personalização de Rotinas (mesmo sem ser da equipe BIM).</summary>
        [DataMember(EmitDefaultValue = false)] public bool MostrarSyBim { get; set; }

        /// <summary>
        /// Disciplinas da última pessoa conectada (ex.: "MEC/BIM"), guardadas para montar as abas ao abrir o Revit
        /// sem ler a rede. Preenchido sozinho pelo Syncro.
        /// </summary>
        [DataMember(EmitDefaultValue = false)] public string DisciplinasSalvas { get; set; }

        /// <summary>Pasta de rotinas efetiva (configurada ou a da publicação). Nula sem nenhuma das duas.</summary>
        public string PastaRotinasEfetiva => !string.IsNullOrWhiteSpace(PastaRotinas) ? PastaRotinas
            : PastaPublicacao == null ? null : Path.Combine(PastaPublicacao, "rotinas");

        /// <summary>Lista das rotinas próprias da pessoa (aba Personalização).</summary>
        public static string CaminhoRotinasProprias => Path.Combine(PastaDados, "rotinas-proprias.json");

        /// <summary>Ícones escolhidos para as rotinas próprias (cópias em 16 e 32 px).</summary>
        public static string PastaIconesProprios => Path.Combine(PastaDados, "rotinas-proprias");

        /// <summary>Pasta dos perfis da pessoa.</summary>
        public static string PastaPerfis => Path.Combine(PastaDados, "perfis");

        /// <summary>Último e-mail usado no login (só para preencher a tela).</summary>
        [DataMember(EmitDefaultValue = false)] public string UltimoEmail { get; set; }

        /// <summary>Arquivo de contas efetivo (configurado ou o padrão local).</summary>
        public string ArquivoUsuariosEfetivo =>
            string.IsNullOrWhiteSpace(ArquivoUsuarios) ? Path.Combine(PastaDados, "usuarios.json") : ArquivoUsuarios;

        /// <summary>Arquivo da sessão salva ("Manter conectado").</summary>
        public static string CaminhoSessao => Path.Combine(PastaDados, "sessao.json");

        /// <summary>Pasta de dados do usuário: %AppData%\Cadari\Syncro.</summary>
        public static string PastaDados =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cadari", "Syncro");

        /// <summary>Pasta do log local.</summary>
        public static string PastaLogLocal => Path.Combine(PastaDados, "logs");

        /// <summary>Caminho do config.json.</summary>
        public static string CaminhoArquivo => Path.Combine(PastaDados, "config.json");

        /// <summary>Lê a configuração de um arquivo; devolve padrões se não existir ou estiver inválido.</summary>
        public static ConfiguracaoSyncro Carregar(string caminho = null)
        {
            caminho = caminho ?? CaminhoArquivo;
            try
            {
                if (!File.Exists(caminho)) return new ConfiguracaoSyncro();
                var bytes = File.ReadAllBytes(caminho);
                using (var ms = new MemoryStream(bytes))
                    return (ConfiguracaoSyncro)new DataContractJsonSerializer(typeof(ConfiguracaoSyncro)).ReadObject(ms)
                           ?? new ConfiguracaoSyncro();
            }
            catch
            {
                return new ConfiguracaoSyncro();
            }
        }

        /// <summary>Grava a configuração (cria a pasta se preciso).</summary>
        public void Salvar(string caminho = null)
        {
            caminho = caminho ?? CaminhoArquivo;
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));
            using (var ms = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(ConfiguracaoSyncro)).WriteObject(ms, this);
                File.WriteAllText(caminho, Encoding.UTF8.GetString(ms.ToArray()), new UTF8Encoding(false));
            }
        }
    }
}
