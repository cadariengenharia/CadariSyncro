using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Xml.Linq;
using Syncro.Nucleo.Json;
using Syncro.Nucleo.Rotinas;

namespace Syncro.Infra
{
    /// <summary>
    /// Confere e instala os pacotes do Dynamo de que uma rotina depende, antes de abrir o Dynamo (decisão 0007).
    /// Procura na pasta de pacotes do Dynamo da pessoa (%AppData%\Dynamo\Dynamo Revit\&lt;versão&gt;\packages) e nas
    /// pastas extras do DynamoSettings.xml. O que faltar é baixado do repositório oficial (dynamopackages.com), na
    /// versão feita para o Dynamo do Revit aberto, com as dependências do pacote.
    /// </summary>
    public static class PacotesDynamo
    {
        private const string Servidor = "https://www.dynamopackages.com";

        /// <summary>Pasta do Dynamo da pessoa para a versão (ex.: ...\Dynamo Revit\3.3).</summary>
        public static string PastaDynamo(string versaoDynamo) => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dynamo", "Dynamo Revit", VersoesDynamo.Pasta(versaoDynamo) ?? "");

        /// <summary>Pasta onde o Syncro instala os pacotes.</summary>
        public static string PastaPacotes(string versaoDynamo) => Path.Combine(PastaDynamo(versaoDynamo), "packages");

        /// <summary>Nomes dos pacotes instalados (sem diferenciar maiúsculas).</summary>
        public static HashSet<string> Instalados(string versaoDynamo)
        {
            var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pasta in PastasDePacotes(versaoDynamo))
            {
                try
                {
                    if (!Directory.Exists(pasta)) continue;
                    foreach (var dir in Directory.GetDirectories(pasta))
                    {
                        nomes.Add(Path.GetFileName(dir));
                        var nome = NomeNoPkgJson(Path.Combine(dir, "pkg.json"));
                        if (nome != null) nomes.Add(nome);
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // pasta extra na rede sem acesso: segue com as outras
                }
            }
            return nomes;
        }

        /// <summary>
        /// Garante os pacotes: instala os que faltam.
        /// </summary>
        /// <param name="pacotes">Pacotes que a rotina usa.</param>
        /// <param name="versaoDynamo">Versão do Dynamo do Revit aberto.</param>
        /// <param name="progresso">Recebe o que está sendo feito (para a tela de carregamento).</param>
        /// <param name="instalados">Pacotes instalados agora.</param>
        /// <returns>Pacotes que não puderam ser instalados, com o motivo. Vazia: tudo certo.</returns>
        public static List<string> Garantir(IList<PacoteDynamo> pacotes, string versaoDynamo, Action<string> progresso, out List<string> instalados)
        {
            instalados = new List<string>();
            var falhas = new List<string>();
            var existentes = Instalados(versaoDynamo);
            var faltam = pacotes.Where(p => !existentes.Contains(p.Nome)).ToList();
            if (faltam.Count == 0) return falhas;

            using (var http = CriarCliente())
            {
                foreach (var p in faltam)
                {
                    try
                    {
                        progresso?.Invoke("Baixando o pacote " + p.Nome);
                        Instalar(http, p.Nome, p.Versao, versaoDynamo, existentes, instalados, progresso);
                    }
                    catch (Exception ex)
                    {
                        falhas.Add($"{p.Nome}: {Motivo(ex)}");
                    }
                }
            }
            return falhas;
        }

        // ------------------------------------------------------------------ instalação

        private static void Instalar(HttpClient http, string nome, string pedida, string versaoDynamo,
            HashSet<string> existentes, List<string> instalados, Action<string> progresso)
        {
            var resposta = JsonSimples.Ler(Texto(http, $"{Servidor}/package/dynamo/{Uri.EscapeDataString(nome)}"));
            var conteudo = JsonSimples.Campo(resposta, "content");
            var id = JsonSimples.Texto(conteudo, "_id");
            if (conteudo == null || string.IsNullOrEmpty(id)) throw new InvalidOperationException("não encontrado no repositório de pacotes do Dynamo");

            var versoes = (JsonSimples.Campo(conteudo, "versions") as List<object> ?? new List<object>()).ToList();
            var escolhida = VersoesDynamo.Escolher(
                versoes.Select(v => new VersaoPublicada { Versao = JsonSimples.Texto(v, "version"), VersaoDynamo = JsonSimples.Texto(v, "engine_version") }),
                versaoDynamo, pedida);
            if (escolhida == null) throw new InvalidOperationException($"nenhuma versão publicada para o Dynamo {VersoesDynamo.Pasta(versaoDynamo)}");
            var versao = versoes.First(v => JsonSimples.Texto(v, "version") == escolhida);

            Baixar(http, id, escolhida, nome, versaoDynamo, existentes, instalados);

            // Dependências do pacote (full_dependency_ids inclui o próprio pacote).
            var ids = JsonSimples.Campo(versao, "full_dependency_ids") as List<object> ?? new List<object>();
            var vers = JsonSimples.Textos(versao, "full_dependency_versions");
            for (var i = 0; i < ids.Count; i++)
            {
                var depId = JsonSimples.Texto(ids[i], "_id");
                var depNome = JsonSimples.Texto(ids[i], "name");
                if (string.IsNullOrEmpty(depId) || depId == id || string.IsNullOrEmpty(depNome) || existentes.Contains(depNome)) continue;
                if (i >= vers.Count || string.IsNullOrEmpty(vers[i])) continue;
                progresso?.Invoke("Baixando o pacote " + depNome);
                Baixar(http, depId, vers[i], depNome, versaoDynamo, existentes, instalados);
            }
        }

        private static void Baixar(HttpClient http, string id, string versao, string nome, string versaoDynamo,
            HashSet<string> existentes, List<string> instalados)
        {
            var temporaria = Path.Combine(Path.GetTempPath(), "Syncro-pacote-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaria);
            try
            {
                var zip = Path.Combine(temporaria, "pacote.zip");
                using (var r = http.GetAsync($"{Servidor}/download/{id}/{Uri.EscapeDataString(versao)}").GetAwaiter().GetResult())
                {
                    r.EnsureSuccessStatusCode();
                    File.WriteAllBytes(zip, r.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult());
                }
                var extraida = Path.Combine(temporaria, "conteudo");
                ZipFile.ExtractToDirectory(zip, extraida);

                var pkg = Directory.GetFiles(extraida, "pkg.json", SearchOption.AllDirectories)
                    .OrderBy(f => f.Length).FirstOrDefault()
                    ?? throw new InvalidDataException("o arquivo baixado não é um pacote do Dynamo (sem pkg.json)");
                var origem = Path.GetDirectoryName(pkg);
                var nomeFinal = NomeNoPkgJson(pkg) ?? nome;

                var destino = Path.Combine(PastaPacotes(versaoDynamo), nomeFinal);
                if (Directory.Exists(destino)) throw new IOException($"a pasta {destino} já existe sem pkg.json válido; apague e tente de novo");
                Directory.CreateDirectory(PastaPacotes(versaoDynamo));
                if (Path.GetPathRoot(origem) == Path.GetPathRoot(destino)) Directory.Move(origem, destino);
                else CopiarPasta(origem, destino);

                existentes.Add(nome);
                existentes.Add(nomeFinal);
                instalados.Add($"{nomeFinal} {versao}");
            }
            finally
            {
                try { Directory.Delete(temporaria, true); } catch { /* temporário */ }
            }
        }

        // ------------------------------------------------------------------ apoio

        private static HttpClient CriarCliente()
        {
#if !REVIT2025_OR_GREATER
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
#endif
            var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Syncro/" + Contexto.VersaoSyncro);
            return http;
        }

        private static string Texto(HttpClient http, string url)
        {
            using (var r = http.GetAsync(url).GetAwaiter().GetResult())
            {
                if (r.StatusCode == HttpStatusCode.NotFound) throw new InvalidOperationException("não encontrado no repositório de pacotes do Dynamo");
                r.EnsureSuccessStatusCode();
                return Encoding.UTF8.GetString(r.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult());
            }
        }

        /// <summary>Pasta padrão e as pastas extras configuradas no Dynamo (CustomPackageFolders).</summary>
        private static IEnumerable<string> PastasDePacotes(string versaoDynamo)
        {
            yield return PastaPacotes(versaoDynamo);
            var extras = new List<string>();
            try
            {
                var settings = Path.Combine(PastaDynamo(versaoDynamo), "DynamoSettings.xml");
                if (File.Exists(settings))
                    extras.AddRange(XDocument.Load(settings).Descendants("CustomPackageFolders").Elements().Select(e => e.Value.Trim()));
            }
            catch
            {
                // configuração do Dynamo ilegível: só a pasta padrão
            }
            foreach (var e in extras.Where(e => e.Length > 0 && !e.StartsWith("%")))
            {
                yield return e;
                yield return Path.Combine(e, "packages");
            }
        }

        private static string NomeNoPkgJson(string caminho)
        {
            try { return File.Exists(caminho) ? JsonSimples.Texto(JsonSimples.Ler(File.ReadAllText(caminho, Encoding.UTF8)), "name") : null; }
            catch { return null; }
        }

        private static void CopiarPasta(string origem, string destino)
        {
            Directory.CreateDirectory(destino);
            foreach (var f in Directory.GetFiles(origem)) File.Copy(f, Path.Combine(destino, Path.GetFileName(f)));
            foreach (var d in Directory.GetDirectories(origem)) CopiarPasta(d, Path.Combine(destino, Path.GetFileName(d)));
        }

        private static string Motivo(Exception ex)
        {
            if (ex is HttpRequestException || ex is System.Threading.Tasks.TaskCanceledException || ex.InnerException is WebException)
                return "sem acesso à internet ou ao repositório de pacotes";
            return ex.Message;
        }
    }
}
