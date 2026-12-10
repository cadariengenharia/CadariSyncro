using System;
using System.Reflection;
using Syncro.Nucleo.Configuracao;
using Syncro.Nucleo.Telemetria;

namespace Syncro.Infra
{
    /// <summary>Informações compartilhadas por todas as ferramentas durante a sessão do Revit.</summary>
    public static class Contexto
    {
        /// <summary>Versão do Revit em uso (ex.: 2025).</summary>
        public static string VersaoRevit { get; private set; } = "?";

        /// <summary>Versão do Syncro (vem do &lt;Version&gt; do .csproj).</summary>
        public static string VersaoSyncro { get; } = LerVersao();

        /// <summary>Configuração lida no início da sessão.</summary>
        public static ConfiguracaoSyncro Configuracao { get; private set; } = new ConfiguracaoSyncro();

        /// <summary>Log de uso (local e, se configurado, central).</summary>
        public static LogUso Log { get; private set; } = new LogUso(ConfiguracaoSyncro.PastaLogLocal);

        /// <summary>Caminho completo da DLL do Syncro (usado nos botões da aba).</summary>
        public static string CaminhoAssembly => Assembly.GetExecutingAssembly().Location;

        /// <summary>Lê a configuração e prepara o log. Chamado uma vez pelo <see cref="App"/>.</summary>
        public static void Inicializar(string versaoRevit)
        {
            VersaoRevit = versaoRevit;
            Configuracao = ConfiguracaoSyncro.Carregar();
            // Instalado pelo carregador: os caminhos da empresa vêm da publicação (sem gravar no config.json da pessoa).
            var pub = ConfiguracaoSyncro.PastaPublicacao;
            if (pub != null)
            {
                var padrao = System.IO.Path.Combine(pub, "config", "config.padrao.json");
                if (System.IO.File.Exists(padrao)) Configuracao.CompletarCom(ConfiguracaoSyncro.Carregar(padrao));
            }
            Log = new LogUso(ConfiguracaoSyncro.PastaLogLocal, Configuracao.PastaLogCentral);
        }

        private static string LerVersao()
        {
            var info = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (string.IsNullOrEmpty(info)) return Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            var mais = info.IndexOf('+');
            return mais > 0 ? info.Substring(0, mais) : info;
        }
    }
}
