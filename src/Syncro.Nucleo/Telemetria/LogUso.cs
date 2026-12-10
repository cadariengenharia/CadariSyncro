using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Syncro.Nucleo.Telemetria
{
    /// <summary>
    /// Grava o log de uso em arquivos JSONL (uma linha por execução, um arquivo por usuário por mês).
    /// Falha ao gravar nunca interrompe a ferramenta: o erro é engolido e devolvido em <see cref="Registrar"/>.
    /// </summary>
    public sealed class LogUso
    {
        private static readonly object Trava = new object();
        private readonly IReadOnlyList<string> _pastas;

        /// <summary>Cria o log apontando para uma ou mais pastas (local e, opcionalmente, central).</summary>
        /// <param name="pastas">Pastas de destino; nulas ou vazias são ignoradas.</param>
        public LogUso(params string[] pastas)
        {
            var validas = new List<string>();
            foreach (var p in pastas ?? new string[0])
                if (!string.IsNullOrWhiteSpace(p)) validas.Add(p);
            _pastas = validas;
        }

        /// <summary>Pastas para onde o log é gravado.</summary>
        public IReadOnlyList<string> Pastas => _pastas;

        /// <summary>Nome do arquivo do mês para o usuário (ex.: 2026-11_henrique.viana.jsonl).</summary>
        public static string NomeArquivo(DateTime dataUtc, string usuario)
        {
            var seguro = PadraoNome.LimparNomeArquivo(string.IsNullOrWhiteSpace(usuario) ? "desconhecido" : usuario);
            return $"{dataUtc:yyyy-MM}_{seguro}.jsonl";
        }

        /// <summary>Converte um registro em uma linha JSON (sem quebra de linha).</summary>
        public static string ParaJson(RegistroExecucao registro)
        {
            var serializador = new DataContractJsonSerializer(typeof(RegistroExecucao));
            using (var ms = new MemoryStream())
            {
                serializador.WriteObject(ms, registro);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        /// <summary>Lê uma linha JSON de volta para registro (usado pelo painel e pelos testes).</summary>
        public static RegistroExecucao DeJson(string linha)
        {
            var serializador = new DataContractJsonSerializer(typeof(RegistroExecucao));
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(linha)))
                return (RegistroExecucao)serializador.ReadObject(ms);
        }

        /// <summary>Grava o registro em todas as pastas configuradas.</summary>
        /// <returns>Lista de falhas (pasta e mensagem); vazia quando tudo foi gravado.</returns>
        public IList<string> Registrar(RegistroExecucao registro)
        {
            var falhas = new List<string>();
            var linha = ParaJson(registro) + "\n";
            var data = DateTime.TryParse(registro.DataHora, out var d) ? d.ToUniversalTime() : DateTime.UtcNow;
            var nome = NomeArquivo(data, registro.Usuario);

            lock (Trava)
            {
                foreach (var pasta in _pastas)
                {
                    try
                    {
                        Directory.CreateDirectory(pasta);
                        File.AppendAllText(Path.Combine(pasta, nome), linha, new UTF8Encoding(false));
                    }
                    catch (Exception ex)
                    {
                        falhas.Add($"{pasta}: {ex.Message}");
                    }
                }
            }
            return falhas;
        }
    }
}
