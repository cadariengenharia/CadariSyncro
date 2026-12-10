using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Syncro.Nucleo.Json;

namespace Syncro.Nucleo.Rotinas
{
    /// <summary>
    /// Lê e grava listas de rotinas Dynamo (decisão 0007):
    /// <list type="bullet">
    /// <item>catálogo da equipe: <c>&lt;publicação&gt;\rotinas\rotinas.json</c>, caminhos relativos à pasta dele;</item>
    /// <item>rotinas próprias: <c>%AppData%\Cadari\Syncro\rotinas-proprias.json</c>, caminhos completos.</item>
    /// </list>
    /// Formato: <c>{ "Rotinas": [ { "Id": ..., "Nome": ..., ... } ] }</c> (uma lista solta também é aceita).
    /// </summary>
    public static class CatalogoRotinas
    {
        /// <summary>Nome do arquivo do catálogo da equipe dentro da pasta de rotinas.</summary>
        public const string ArquivoEquipe = "rotinas.json";

        /// <summary>
        /// Lê um catálogo. Nunca lança: arquivo ausente = lista vazia; itens inválidos ficam de fora e o motivo vai
        /// para <paramref name="problemas"/>.
        /// </summary>
        /// <param name="caminho">Arquivo .json.</param>
        /// <param name="proprias">Lista de rotinas próprias (sem disciplina; caminhos completos).</param>
        /// <param name="problemas">Itens ignorados e por quê.</param>
        public static List<RotinaDynamo> Ler(string caminho, bool proprias, out List<string> problemas)
        {
            problemas = new List<string>();
            if (string.IsNullOrWhiteSpace(caminho)) return new List<RotinaDynamo>();
            string texto;
            try
            {
                if (!File.Exists(caminho)) return new List<RotinaDynamo>();
                texto = File.ReadAllText(caminho, Encoding.UTF8);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is ArgumentException)
            {
                problemas.Add(Path.GetFileName(caminho) + ": " + ex.Message);
                return new List<RotinaDynamo>();
            }
            return Interpretar(texto, Path.GetDirectoryName(caminho), proprias, problemas);
        }

        /// <summary>Interpreta o texto de um catálogo. Caminhos relativos são resolvidos contra <paramref name="pastaBase"/>.</summary>
        public static List<RotinaDynamo> Interpretar(string json, string pastaBase, bool proprias, List<string> problemas)
        {
            var lista = new List<RotinaDynamo>();
            object raiz;
            try { raiz = JsonSimples.Ler(json); }
            catch (Exception ex)
            {
                problemas.Add("JSON inválido: " + ex.Message);
                return lista;
            }
            var itens = raiz as List<object> ?? JsonSimples.Campo(raiz, "Rotinas") as List<object> ?? new List<object>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in itens)
            {
                var r = new RotinaDynamo
                {
                    Id = (JsonSimples.Texto(item, "Id") ?? "").Trim(),
                    Nome = Limpo(JsonSimples.Texto(item, "Nome")),
                    Disciplina = proprias ? null : AbasSyncro.NormalizarDisciplina(JsonSimples.Texto(item, "Disciplina")),
                    Painel = Limpo(JsonSimples.Texto(item, "Painel")),
                    Pilha = Limpo(JsonSimples.Texto(item, "Pilha")),
                    Arquivo = Limpo(JsonSimples.Texto(item, "Arquivo")),
                    Descricao = Limpo(JsonSimples.Texto(item, "Descricao")),
                    Autor = Limpo(JsonSimples.Texto(item, "Autor")),
                    Versao = Limpo(JsonSimples.Texto(item, "Versao")),
                    VersoesRevit = Limpo(JsonSimples.Texto(item, "VersoesRevit")),
                    Icone = Limpo(JsonSimples.Texto(item, "Icone")),
                    Propria = proprias,
                };
                var problema = r.Problema();
                if (problema == null && !ids.Add(r.Id)) problema = $"Id repetido: {r.Id}";
                if (problema != null)
                {
                    problemas.Add(problema);
                    continue;
                }
                r.CaminhoArquivo = Resolver(pastaBase, r.Arquivo);
                r.CaminhoIcone = string.IsNullOrEmpty(r.Icone) ? null : Resolver(pastaBase, r.Icone);
                lista.Add(r);
            }
            return lista;
        }

        /// <summary>Grava a lista (usado para as rotinas próprias). Grava num arquivo novo e troca, para não corromper.</summary>
        public static void Salvar(string caminho, IEnumerable<RotinaDynamo> rotinas)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));
            var temporario = caminho + ".novo";
            File.WriteAllText(temporario, Escrever(rotinas), new UTF8Encoding(false));
            if (File.Exists(caminho)) File.Delete(caminho);
            File.Move(temporario, caminho);
        }

        /// <summary>Texto JSON da lista (campos vazios ficam de fora).</summary>
        public static string Escrever(IEnumerable<RotinaDynamo> rotinas)
        {
            var itens = new List<object>();
            foreach (var r in rotinas)
            {
                var d = new Dictionary<string, object>();
                void Por(string campo, string valor) { if (!string.IsNullOrWhiteSpace(valor)) d[campo] = valor; }
                Por("Id", r.Id);
                Por("Nome", r.Nome);
                if (!r.Propria) Por("Disciplina", r.Disciplina);
                Por("Painel", r.Painel);
                Por("Pilha", r.Pilha);
                Por("Arquivo", r.Arquivo);
                Por("Descricao", r.Descricao);
                Por("Autor", r.Autor);
                Por("Versao", r.Versao);
                Por("VersoesRevit", r.VersoesRevit);
                Por("Icone", r.Icone);
                itens.Add(d);
            }
            return JsonSimples.Escrever(new Dictionary<string, object> { ["Rotinas"] = itens });
        }

        /// <summary>Id novo para uma rotina própria, sem repetir os existentes: "propria-nome", "propria-nome-2"...</summary>
        public static string NovoIdProprio(string nome, IEnumerable<string> existentes)
        {
            var usados = new HashSet<string>(existentes ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            var baseId = RotinaDynamo.GerarId(nome, "propria");
            var id = baseId;
            for (var i = 2; usados.Contains(id); i++) id = baseId + "-" + i;
            return id;
        }

        private static string Limpo(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        private static string Resolver(string pastaBase, string caminho)
        {
            if (string.IsNullOrWhiteSpace(caminho)) return null;
            try
            {
                return Path.IsPathRooted(caminho) || string.IsNullOrEmpty(pastaBase)
                    ? caminho
                    : Path.GetFullPath(Path.Combine(pastaBase, caminho));
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                return caminho;
            }
        }
    }
}
