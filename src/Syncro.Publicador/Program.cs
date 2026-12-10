using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Syncro.Nucleo.Usuarios;

namespace Syncro.Publicador
{
    /// <summary>
    /// Publicação do Syncro no servidor. Estrutura da pasta de publicação:
    /// <code>
    /// &lt;publicação&gt;\
    ///   versoes\atual.json            {"Versao": "0.14.0"}  (gravado por último)
    ///   versoes\&lt;versão&gt;\net48\           Revit 2022-2024
    ///   versoes\&lt;versão&gt;\net8.0-windows\  Revit 2025-2026
    ///   instalador\                   carregador + Instalar Syncro.bat (o TI roda uma vez por máquina)
    ///   config\config.padrao.json     caminhos da empresa (opcional, feito à mão)
    ///   dados\equipe.dat              lista da equipe cifrada
    /// </code>
    /// Comandos:
    ///   versao   --publicacao P --build B --scripts S [--substituir]
    ///   equipe   --publicacao P --ativos nomes_equipe.csv --complemento nomes_completos_syncro.csv
    ///   voltar   --publicacao P --versao X
    ///   situacao --publicacao P
    /// </summary>
    public static class Program
    {
        private static readonly string[] Alvos = { "net48", "net8.0-windows" };

        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            try
            {
                if (args.Length == 0) return Ajuda();
                var op = Opcoes(args.Skip(1).ToArray());
                switch (args[0].ToLowerInvariant())
                {
                    case "versao": return PublicarVersao(op);
                    case "equipe": return PublicarEquipe(op);
                    case "voltar": return Voltar(op);
                    case "situacao": return Situacao(op);
                    default: return Ajuda();
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ERRO: " + ex.Message);
                return 1;
            }
        }

        private static int Ajuda()
        {
            Console.WriteLine("Syncro.Publicador versao|equipe|voltar|situacao --publicacao <pasta> [...] (ver docs/distribuicao.md)");
            return 2;
        }

        private static Dictionary<string, string> Opcoes(string[] args)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < args.Length; i++)
            {
                if (!args[i].StartsWith("--", StringComparison.Ordinal)) continue;
                var nome = args[i].Substring(2);
                d[nome] = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[++i] : "sim";
            }
            return d;
        }

        private static string Exigir(Dictionary<string, string> op, string nome) =>
            op.TryGetValue(nome, out var v) && !string.IsNullOrWhiteSpace(v) ? v : throw new ArgumentException($"falta --{nome}");

        // ------------------------------------------------------------------ versão

        private static int PublicarVersao(Dictionary<string, string> op)
        {
            var pub = Exigir(op, "publicacao");
            var build = Exigir(op, "build");          // ...\build\bin
            var scripts = Exigir(op, "scripts");      // scripts\distribuicao do repositório

            var dll48 = Path.Combine(build, "Syncro", "Release", "net48", "Syncro.dll");
            if (!File.Exists(dll48)) throw new FileNotFoundException("compile antes (não achei " + dll48 + ")");
            var versao = FileVersionInfo.GetVersionInfo(dll48).ProductVersion?.Split('+')[0];
            if (string.IsNullOrWhiteSpace(versao)) throw new InvalidDataException("não consegui ler a versão do Syncro.dll");

            var destinoVersao = Path.Combine(pub, "versoes", versao);
            if (Directory.Exists(destinoVersao) && !op.ContainsKey("substituir"))
                throw new InvalidOperationException($"a versão {versao} já está publicada. Suba a <Version> do Syncro.csproj ou use --substituir (só se ninguém a baixou ainda).");

            foreach (var alvo in Alvos)
            {
                var origem = Path.Combine(build, "Syncro", "Release", alvo);
                if (!File.Exists(Path.Combine(origem, "Syncro.dll"))) throw new FileNotFoundException("falta o build " + alvo);
                var provisoria = Path.Combine(destinoVersao + ".publicando", alvo);
                Copiar(origem, provisoria, a => !a.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) && !a.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                                               && !Path.GetFileName(a).Equals("Syncro.addin", StringComparison.OrdinalIgnoreCase));
            }
            if (Directory.Exists(destinoVersao)) Directory.Delete(destinoVersao, true);
            Directory.Move(destinoVersao + ".publicando", destinoVersao);

            // Instalador: carregador dos dois alvos + scripts.
            var instalador = Path.Combine(pub, "instalador");
            foreach (var alvo in Alvos)
            {
                var origem = Path.Combine(build, "Syncro.Carregador", "Release", alvo);
                if (!File.Exists(Path.Combine(origem, "Syncro.Carregador.dll"))) throw new FileNotFoundException("falta o carregador " + alvo);
                Copiar(origem, Path.Combine(instalador, alvo), a => !a.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) && !Path.GetFileName(a).Equals("carregador.json", StringComparison.OrdinalIgnoreCase));
            }
            foreach (var bat in Directory.GetFiles(scripts, "*.bat")) File.Copy(bat, Path.Combine(instalador, Path.GetFileName(bat)), true);
            // carregador.json com a pasta desta publicação (o instalador copia para cada máquina).
            File.WriteAllText(Path.Combine(instalador, "carregador.json"),
                "{\r\n  \"PastaPublicacao\": \"" + pub.Replace("\\", "\\\\") + "\"\r\n}\r\n", new UTF8Encoding(false));

            // Por último: as máquinas passam a baixar a versão nova a partir daqui.
            GravarAtual(pub, versao);
            Console.WriteLine($"Versão {versao} publicada em {destinoVersao}. As máquinas pegam na próxima abertura do Revit.");
            return 0;
        }

        private static void GravarAtual(string pub, string versao)
        {
            var arquivo = Path.Combine(pub, "versoes", "atual.json");
            var provisorio = arquivo + ".novo";
            File.WriteAllText(provisorio, "{\r\n  \"Versao\": \"" + versao + "\",\r\n  \"PublicadoEm\": \"" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\",\r\n  \"PublicadoPor\": \"" + Environment.UserName + "\"\r\n}\r\n", new UTF8Encoding(false));
            if (File.Exists(arquivo)) File.Replace(provisorio, arquivo, null);
            else File.Move(provisorio, arquivo);
        }

        private static int Voltar(Dictionary<string, string> op)
        {
            var pub = Exigir(op, "publicacao");
            var versao = Exigir(op, "versao");
            if (!Alvos.All(a => File.Exists(Path.Combine(pub, "versoes", versao, a, "Syncro.dll"))))
                throw new FileNotFoundException($"a versão {versao} não está completa em {Path.Combine(pub, "versoes")}");
            GravarAtual(pub, versao);
            Console.WriteLine($"Versão atual passou a ser {versao}. As máquinas trocam na próxima abertura do Revit.");
            return 0;
        }

        private static int Situacao(Dictionary<string, string> op)
        {
            var pub = Exigir(op, "publicacao");
            var atual = Path.Combine(pub, "versoes", "atual.json");
            Console.WriteLine(File.Exists(atual) ? File.ReadAllText(atual).Trim() : "Nenhuma versão publicada.");
            var pasta = Path.Combine(pub, "versoes");
            if (Directory.Exists(pasta))
                foreach (var d in Directory.GetDirectories(pasta).OrderBy(x => x)) Console.WriteLine("  " + Path.GetFileName(d));
            var equipe = Path.Combine(pub, "dados", "equipe.dat");
            Console.WriteLine(File.Exists(equipe) ? $"Equipe: {File.ReadAllLines(equipe).Length - 2} pessoa(s), gerada em {File.GetLastWriteTime(equipe):yyyy-MM-dd HH:mm}" : "Equipe: não publicada.");
            return 0;
        }

        // ------------------------------------------------------------------ equipe

        private static int PublicarEquipe(Dictionary<string, string> op)
        {
            var pub = Exigir(op, "publicacao");
            var ativos = ArquivoEquipe.Ler(Exigir(op, "ativos"), out var erroAtivos);
            if (erroAtivos != null) throw new IOException("nomes_equipe.csv: " + erroAtivos);
            var complemento = ArquivoEquipe.Ler(Exigir(op, "complemento"), out var erroComp);
            if (erroComp != null) throw new IOException("complemento: " + erroComp);

            var lista = EquipeCifrada.Juntar(ativos, complemento);
            var semNome = ativos.Where(a => lista.All(l => l.Email != a.Email)).Select(a => a.Email).ToList();
            var saiu = complemento.Where(c => ativos.All(a => a.Email != c.Email)).Select(c => c.Email).ToList();

            var arquivo = Path.Combine(pub, "dados", "equipe.dat");
            Directory.CreateDirectory(Path.GetDirectoryName(arquivo));
            File.WriteAllText(arquivo + ".novo", EquipeCifrada.Gerar(lista), new UTF8Encoding(false));
            if (File.Exists(arquivo)) File.Replace(arquivo + ".novo", arquivo, null);
            else File.Move(arquivo + ".novo", arquivo);

            Console.WriteLine($"Lista cifrada com {lista.Count} pessoa(s) gravada em {arquivo}.");
            if (semNome.Count > 0) Console.WriteLine($"Sem nome completo (usam o nome da conta do Syncro): {semNome.Count}");
            if (saiu.Count > 0) Console.WriteLine($"No complemento, mas fora do nomes_equipe.csv (não entraram): {string.Join(", ", saiu)}");
            return 0;
        }

        // ------------------------------------------------------------------ util

        private static void Copiar(string origem, string destino, Func<string, bool> incluir)
        {
            Directory.CreateDirectory(destino);
            foreach (var a in Directory.GetFiles(origem).Where(incluir)) File.Copy(a, Path.Combine(destino, Path.GetFileName(a)), true);
            foreach (var d in Directory.GetDirectories(origem)) Copiar(d, Path.Combine(destino, Path.GetFileName(d)), incluir);
        }
    }
}
