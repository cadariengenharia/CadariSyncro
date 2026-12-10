using System;
using System.Text.RegularExpressions;

namespace Syncro.Nucleo.Ferramentas
{
    /// <summary>Tipos de ferramenta que o Syncro sabe executar (decisão 0001).</summary>
    public enum TipoFerramenta
    {
        /// <summary>Comando C# compilado dentro do Syncro.</summary>
        CSharp,
        /// <summary>Script Python executado pelo motor embutido (Fase 3).</summary>
        Python,
        /// <summary>Rotina Dynamo (.dyn) executada pelo Dynamo do Revit (Fase 3).</summary>
        Dynamo,
        /// <summary>Programa fora do Revit aberto pelo lançador (Fase 4).</summary>
        Externo,
    }

    /// <summary>
    /// Descrição de uma ferramenta do Syncro (decisão 0002). É o que aparece no botão,
    /// no tooltip e no log. O <see cref="Id"/> é a chave do log e nunca deve mudar.
    /// </summary>
    public sealed class ManifestoFerramenta
    {
        private static readonly Regex FormatoId = new Regex("^[a-z0-9]+(-[a-z0-9]+)*$");

        /// <summary>Identificador estável (minúsculas, números e hífen).</summary>
        public string Id { get; set; }

        /// <summary>Texto do botão.</summary>
        public string Nome { get; set; }

        /// <summary>Versão da ferramenta (X.Y.Z).</summary>
        public string Versao { get; set; }

        /// <summary>Quem mantém a ferramenta.</summary>
        public string Autor { get; set; }

        /// <summary>Uma frase sobre o que a ferramenta faz.</summary>
        public string Descricao { get; set; }

        /// <summary>Aba onde o botão fica (padrão: Syncro). Ex.: Sy-BIM (decisão 0007).</summary>
        public string Aba { get; set; } = Rotinas.AbasSyncro.Syncro;

        /// <summary>Painel da aba onde o botão fica.</summary>
        public string Painel { get; set; }

        /// <summary>Como a ferramenta é executada.</summary>
        public TipoFerramenta Tipo { get; set; } = TipoFerramenta.CSharp;

        /// <summary>Faixa de versões do Revit atendidas (ex.: 2022-2026).</summary>
        public string VersoesRevit { get; set; }

        /// <summary>Link ou caminho do Procedimento Interno (opcional).</summary>
        public string ProcedimentoInterno { get; set; }

        /// <summary>Nome do ícone, sem extensão (opcional).</summary>
        public string Icone { get; set; }

        /// <summary>
        /// Confere os campos obrigatórios e o formato do Id e da versão.
        /// </summary>
        /// <exception cref="InvalidOperationException">Quando algum campo está inválido.</exception>
        public void Validar()
        {
            Exigir(Id, nameof(Id));
            Exigir(Nome, nameof(Nome));
            Exigir(Versao, nameof(Versao));
            Exigir(Autor, nameof(Autor));
            Exigir(Descricao, nameof(Descricao));
            Exigir(Painel, nameof(Painel));
            Exigir(VersoesRevit, nameof(VersoesRevit));

            if (!FormatoId.IsMatch(Id))
                throw new InvalidOperationException(
                    $"Id '{Id}' inválido: use minúsculas, números e hífen (ex.: exportar-folhas).");

            if (!Regex.IsMatch(Versao, @"^\d+\.\d+\.\d+$"))
                throw new InvalidOperationException($"Versão '{Versao}' da ferramenta '{Id}' deve ser X.Y.Z.");
        }

        private void Exigir(string valor, string campo)
        {
            if (string.IsNullOrWhiteSpace(valor))
                throw new InvalidOperationException($"Manifesto '{Id ?? "?"}': campo {campo} é obrigatório.");
        }
    }
}
