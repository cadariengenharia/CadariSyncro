using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Autodesk.Revit.UI;

namespace Syncro.Carregador
{
    /// <summary>
    /// Carregador do Syncro (o único add-in instalado em cada máquina).
    /// 1. Lê a pasta de publicação (carregador.json ao lado desta DLL, ou a variável SYNCRO_PUBLICACAO).
    /// 2. Lê versoes\atual.json da publicação e, se a versão ainda não está no computador, copia
    ///    versoes\&lt;versão&gt;\&lt;alvo&gt;\ para %LocalAppData%\Cadari\Syncro\versoes\&lt;versão&gt;\&lt;alvo&gt;\.
    /// 3. Carrega a cópia local e repassa OnStartup/OnShutdown para o Syncro.App.
    /// Sem rede, usa a última versão já copiada. A cópia local nunca é sobrescrita (cada versão tem sua pasta),
    /// então publicar com o Revit aberto em outras máquinas não trava nada.
    /// </summary>
    public class App : IExternalApplication
    {
#if REVIT2025_OR_GREATER
        private const string Alvo = "net8.0-windows";
#else
        private const string Alvo = "net48";
#endif
        private const string Marcador = ".completo";

        private IExternalApplication _syncro;
        private string _pastaVersao;

        /// <summary>Pasta local das versões: %LocalAppData%\Cadari\Syncro\versoes.</summary>
        public static string PastaLocal =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cadari", "Syncro", "versoes");

        /// <inheritdoc />
        public Result OnStartup(UIControlledApplication aplicacao)
        {
            string aviso = null;
            try
            {
                var publicacao = LerPublicacao();
                if (publicacao != null) Environment.SetEnvironmentVariable("SYNCRO_PUBLICACAO", publicacao);

                string versao = null;
                if (publicacao != null)
                {
                    try { versao = Garantir(publicacao); }
                    catch (Exception ex) { aviso = "Não foi possível buscar a versão publicada (" + ex.Message + "). Usando a última versão deste computador."; }
                }
                _pastaVersao = versao != null ? Path.Combine(PastaLocal, versao, Alvo) : UltimaLocal();
                if (_pastaVersao == null)
                {
                    TaskDialog.Show("Syncro", publicacao == null
                        ? "O Syncro não sabe onde está a publicação (carregador.json sem PastaPublicacao). Fale com o TI."
                        : "Nenhuma versão do Syncro neste computador e a publicação não respondeu. Confira a rede e reabra o Revit.\n\n" + aviso);
                    return Result.Failed;
                }

                _syncro = Carregar(Path.Combine(_pastaVersao, "Syncro.dll"));
                var r = _syncro.OnStartup(aplicacao);
                Limpar(Path.GetFileName(Path.GetDirectoryName(_pastaVersao)));
                if (aviso != null) TaskDialog.Show("Syncro", aviso);
                return r;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Syncro", "O carregador do Syncro não conseguiu abrir a aba.\n\n" + ex.Message);
                return Result.Failed;
            }
        }

        /// <inheritdoc />
        public Result OnShutdown(UIControlledApplication aplicacao)
        {
            try { return _syncro?.OnShutdown(aplicacao) ?? Result.Succeeded; }
            catch { return Result.Succeeded; }
        }

        // ------------------------------------------------------------------ publicação e cópia local

        private static string LerPublicacao()
        {
            var env = Environment.GetEnvironmentVariable("SYNCRO_PUBLICACAO");
            if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
            var json = Path.Combine(Path.GetDirectoryName(typeof(App).Assembly.Location) ?? "", "carregador.json");
            if (!File.Exists(json)) return null;
            var valor = CampoJson(File.ReadAllText(json), "PastaPublicacao");
            return string.IsNullOrWhiteSpace(valor) ? null : valor;
        }

        /// <summary>Garante a versão publicada no computador e devolve o número dela.</summary>
        private static string Garantir(string publicacao)
        {
            var atual = Path.Combine(publicacao, "versoes", "atual.json");
            var versao = CampoJson(File.ReadAllText(atual), "Versao");
            if (string.IsNullOrWhiteSpace(versao) || versao.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("atual.json sem Versao válida");

            var destino = Path.Combine(PastaLocal, versao, Alvo);
            if (File.Exists(Path.Combine(destino, Marcador))) return versao;

            var origem = Path.Combine(publicacao, "versoes", versao, Alvo);
            if (!File.Exists(Path.Combine(origem, "Syncro.dll"))) throw new FileNotFoundException("versão " + versao + " sem Syncro.dll para " + Alvo);

            // Copia para uma pasta provisória e só depois troca o nome: uma cópia interrompida nunca é usada.
            var provisoria = destino + ".copiando-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            Copiar(origem, provisoria);
            File.WriteAllText(Path.Combine(provisoria, Marcador), DateTime.UtcNow.ToString("o"));
            if (Directory.Exists(destino)) Directory.Delete(destino, true);
            Directory.CreateDirectory(Path.GetDirectoryName(destino));
            Directory.Move(provisoria, destino);
            return versao;
        }

        private static void Copiar(string origem, string destino)
        {
            Directory.CreateDirectory(destino);
            foreach (var arquivo in Directory.GetFiles(origem)) File.Copy(arquivo, Path.Combine(destino, Path.GetFileName(arquivo)), true);
            foreach (var pasta in Directory.GetDirectories(origem)) Copiar(pasta, Path.Combine(destino, Path.GetFileName(pasta)));
        }

        /// <summary>Última versão completa já copiada neste computador (para trabalhar sem rede).</summary>
        private static string UltimaLocal()
        {
            if (!Directory.Exists(PastaLocal)) return null;
            return Directory.GetDirectories(PastaLocal)
                .Select(p => Path.Combine(p, Alvo))
                .Where(p => File.Exists(Path.Combine(p, Marcador)) && File.Exists(Path.Combine(p, "Syncro.dll")))
                .OrderByDescending(p => VersaoDe(Path.GetFileName(Path.GetDirectoryName(p))))
                .FirstOrDefault();
        }

        /// <summary>Mantém as 3 versões mais novas (e a que está em uso); apaga as outras. Falha ao apagar é ignorada (pode estar em uso).</summary>
        private static void Limpar(string emUso)
        {
            try
            {
                var antigas = Directory.GetDirectories(PastaLocal)
                    .Where(p => !Path.GetFileName(p).Contains(".copiando-"))
                    .OrderByDescending(p => VersaoDe(Path.GetFileName(p)))
                    .Skip(3)
                    .Where(p => !string.Equals(Path.GetFileName(p), emUso, StringComparison.OrdinalIgnoreCase));
                foreach (var p in antigas.Concat(Directory.GetDirectories(PastaLocal, "*.copiando-*", SearchOption.AllDirectories)))
                    try { Directory.Delete(p, true); } catch { /* em uso por outro Revit */ }
            }
            catch { /* limpeza é opcional */ }
        }

        private static Version VersaoDe(string texto) => Version.TryParse(texto, out var v) ? v : new Version(0, 0);

        private static string CampoJson(string json, string campo)
        {
            var m = Regex.Match(json ?? "", "\"" + Regex.Escape(campo) + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            return m.Success ? Regex.Unescape(m.Groups[1].Value) : null;
        }

        // ------------------------------------------------------------------ carregar a cópia local

        private IExternalApplication Carregar(string dll)
        {
            var pasta = Path.GetDirectoryName(dll);
#if REVIT2025_OR_GREATER
            // Mesmo contexto do carregador: quando o Revit executar um botão (que aponta para esta mesma DLL),
            // encontra o assembly já carregado. Dependências (Syncro.Nucleo...) vêm da pasta da versão.
            var contexto = System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(typeof(App).Assembly)
                           ?? System.Runtime.Loader.AssemblyLoadContext.Default;
            contexto.Resolving += (ctx, nome) =>
            {
                var caminho = Path.Combine(pasta, nome.Name + ".dll");
                return File.Exists(caminho) ? ctx.LoadFromAssemblyPath(caminho) : null;
            };
            var assembly = contexto.LoadFromAssemblyPath(dll);
#else
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                var caminho = Path.Combine(pasta, new AssemblyName(e.Name).Name + ".dll");
                return File.Exists(caminho) ? Assembly.LoadFrom(caminho) : null;
            };
            var assembly = Assembly.LoadFrom(dll);
#endif
            var tipo = assembly.GetType("Syncro.App", true);
            return (IExternalApplication)Activator.CreateInstance(tipo);
        }
    }
}
