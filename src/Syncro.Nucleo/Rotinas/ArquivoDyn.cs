using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Syncro.Nucleo.Json;

namespace Syncro.Nucleo.Rotinas
{
    /// <summary>Pacote do Dynamo de que uma rotina depende.</summary>
    public sealed class PacoteDynamo
    {
        /// <summary>Nome no repositório de pacotes (ex.: Data-Shapes).</summary>
        public string Nome { get; set; }

        /// <summary>Versão usada quando a rotina foi salva (pode ser nula).</summary>
        public string Versao { get; set; }

        /// <inheritdoc />
        public override string ToString() => string.IsNullOrEmpty(Versao) ? Nome : $"{Nome} {Versao}";
    }

    /// <summary>
    /// O que o Syncro precisa saber de um .dyn antes de rodar: versão do Dynamo em que foi salvo, pacotes de que
    /// depende (<c>NodeLibraryDependencies</c>) e se abre janela (Data-Shapes), caso em que roda sem automação.
    /// Lê só arquivos no formato JSON (Dynamo 2.0 em diante).
    /// </summary>
    public sealed class ArquivoDyn
    {
        /// <summary>Pacotes que abrem janelas para a pessoa preencher.</summary>
        public static readonly string[] PacotesComJanela = { "Data-Shapes" };

        /// <summary>Versão do Dynamo em que o arquivo foi salvo (ex.: 3.3.0.6316). Nula se não constar.</summary>
        public string VersaoDynamo { get; private set; }

        /// <summary>Pacotes de que a rotina depende.</summary>
        public List<PacoteDynamo> Pacotes { get; } = new List<PacoteDynamo>();

        /// <summary>Arquivos externos citados (imagens, planilhas), só pelo nome.</summary>
        public List<string> Externos { get; } = new List<string>();

        /// <summary>A rotina mostra janelas (Data-Shapes): precisa rodar sem automação.</summary>
        public bool ComJanela => Pacotes.Any(p => PacotesComJanela.Contains(p.Nome, StringComparer.OrdinalIgnoreCase));

        /// <summary>Lê o arquivo.</summary>
        /// <exception cref="InvalidDataException">Arquivo em formato antigo (XML, Dynamo 1.x) ou JSON inválido.</exception>
        public static ArquivoDyn Ler(string caminho) => Interpretar(File.ReadAllText(caminho, Encoding.UTF8));

        /// <summary>Interpreta o conteúdo de um .dyn.</summary>
        /// <exception cref="InvalidDataException">Formato antigo (XML) ou JSON inválido.</exception>
        public static ArquivoDyn Interpretar(string conteudo)
        {
            var texto = (conteudo ?? "").TrimStart('﻿', ' ', '\r', '\n', '\t');
            if (texto.StartsWith("<", StringComparison.Ordinal))
                throw new InvalidDataException("Rotina salva no formato antigo do Dynamo (1.x). Abra e salve de novo no Dynamo 2 ou mais novo.");

            object raiz;
            try { raiz = JsonSimples.Ler(texto); }
            catch (Exception ex) { throw new InvalidDataException("O arquivo .dyn não pôde ser lido: " + ex.Message, ex); }

            var info = new ArquivoDyn
            {
                VersaoDynamo = JsonSimples.Texto(JsonSimples.Campo(JsonSimples.Campo(raiz, "View"), "Dynamo"), "Version"),
            };
            if (JsonSimples.Campo(raiz, "NodeLibraryDependencies") is List<object> deps)
            {
                foreach (var d in deps)
                {
                    var nome = JsonSimples.Texto(d, "Name");
                    if (string.IsNullOrWhiteSpace(nome)) continue;
                    var tipo = JsonSimples.Texto(d, "ReferenceType") ?? "";
                    if (tipo.Equals("Package", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!info.Pacotes.Any(p => p.Nome.Equals(nome, StringComparison.OrdinalIgnoreCase)))
                            info.Pacotes.Add(new PacoteDynamo { Nome = nome.Trim(), Versao = JsonSimples.Texto(d, "Version") });
                    }
                    else if (tipo.Equals("External", StringComparison.OrdinalIgnoreCase))
                        info.Externos.Add(nome.Trim());
                }
            }
            return info;
        }
    }

    /// <summary>Uma versão publicada de um pacote no repositório do Dynamo.</summary>
    public sealed class VersaoPublicada
    {
        /// <summary>Versão do pacote.</summary>
        public string Versao { get; set; }

        /// <summary>Versão do Dynamo para a qual foi publicada (engine_version).</summary>
        public string VersaoDynamo { get; set; }
    }

    /// <summary>Comparação e escolha de versões de pacotes do Dynamo.</summary>
    public static class VersoesDynamo
    {
        /// <summary>Lê "3.3.0.6316" ou "2024.217.1024" como <see cref="Version"/>. Nulo se não der.</summary>
        public static Version Ler(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;
            var partes = texto.Trim().Split('.')
                .Select(p => new string(p.TakeWhile(char.IsDigit).ToArray()))
                .TakeWhile(p => p.Length > 0)
                .Take(4)
                .Select(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
                .ToList();
            if (partes.Count == 0) return null;
            while (partes.Count < 2) partes.Add(0);
            switch (partes.Count)
            {
                case 2: return new Version(partes[0], partes[1]);
                case 3: return new Version(partes[0], partes[1], partes[2]);
                default: return new Version(partes[0], partes[1], partes[2], partes[3]);
            }
        }

        /// <summary>"3.3.0.6316" → "3.3": nome da pasta do Dynamo em %AppData%\Dynamo\Dynamo Revit.</summary>
        public static string Pasta(string versaoDynamo)
        {
            var v = Ler(versaoDynamo);
            return v == null ? null : $"{v.Major}.{v.Minor}";
        }

        /// <summary>
        /// Escolhe a versão do pacote a instalar para o Dynamo em uso:
        /// só as feitas para a mesma versão principal do Dynamo (pacote do 2.x não carrega no 3.x) e não mais novas que ele;
        /// entre essas, a que a rotina pede, se existir; senão a mais nova. Nula se nenhuma servir.
        /// </summary>
        public static string Escolher(IEnumerable<VersaoPublicada> publicadas, string versaoDynamo, string pedida)
        {
            var dynamo = Ler(versaoDynamo);
            var compativeis = (publicadas ?? Enumerable.Empty<VersaoPublicada>())
                .Where(p => !string.IsNullOrWhiteSpace(p.Versao))
                .Where(p =>
                {
                    if (dynamo == null) return true;
                    var alvo = Ler(p.VersaoDynamo);
                    return alvo == null || alvo.Major == dynamo.Major && alvo <= dynamo;
                })
                .ToList();
            if (compativeis.Count == 0) return null;
            var exata = compativeis.FirstOrDefault(p => string.Equals(p.Versao.Trim(), (pedida ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (exata != null) return exata.Versao;
            return compativeis.OrderByDescending(p => Ler(p.Versao) ?? new Version(0, 0)).First().Versao;
        }
    }
}
