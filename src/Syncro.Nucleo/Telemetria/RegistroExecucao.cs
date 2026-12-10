using System.Runtime.Serialization;

namespace Syncro.Nucleo.Telemetria
{
    /// <summary>Resultado de uma execução de ferramenta.</summary>
    public enum ResultadoExecucao
    {
        /// <summary>Terminou sem erro.</summary>
        Sucesso,
        /// <summary>A pessoa cancelou (fechou a janela, apertou Esc).</summary>
        Cancelado,
        /// <summary>Terminou com erro.</summary>
        Erro,
    }

    /// <summary>
    /// Uma linha do log de uso (decisão 0002). Serializada como JSON, uma por linha.
    /// </summary>
    [DataContract]
    public sealed class RegistroExecucao
    {
        /// <summary>Início da execução, UTC, ISO 8601.</summary>
        [DataMember(Order = 1)] public string DataHora { get; set; }

        /// <summary>Duração em milissegundos.</summary>
        [DataMember(Order = 2)] public long DuracaoMs { get; set; }

        /// <summary>Usuário do Windows.</summary>
        [DataMember(Order = 3)] public string Usuario { get; set; }

        /// <summary>Nome do computador.</summary>
        [DataMember(Order = 4)] public string Maquina { get; set; }

        /// <summary>Versão do Revit (ex.: 2025).</summary>
        [DataMember(Order = 5)] public string VersaoRevit { get; set; }

        /// <summary>Versão do Syncro.</summary>
        [DataMember(Order = 6)] public string VersaoSyncro { get; set; }

        /// <summary>Id da ferramenta (manifesto).</summary>
        [DataMember(Order = 7)] public string FerramentaId { get; set; }

        /// <summary>Versão da ferramenta (manifesto).</summary>
        [DataMember(Order = 8)] public string FerramentaVersao { get; set; }

        /// <summary>Nome do arquivo do Revit, sem o caminho.</summary>
        [DataMember(Order = 9)] public string Documento { get; set; }

        /// <summary>Sucesso, Cancelado ou Erro.</summary>
        [DataMember(Order = 10)] public string Resultado { get; set; }

        /// <summary>Resumo do que aconteceu.</summary>
        [DataMember(Order = 11)] public string Mensagem { get; set; }

        /// <summary>Detalhe técnico (pilha da exceção em caso de erro).</summary>
        [DataMember(Order = 12, EmitDefaultValue = false)] public string Detalhe { get; set; }

        /// <summary>Conta do Syncro (e-mail) que executou.</summary>
        [DataMember(Order = 13, EmitDefaultValue = false)] public string UsuarioSyncro { get; set; }

        /// <summary>Nome completo de quem executou (conta do Syncro ou lista da equipe).</summary>
        [DataMember(Order = 14, EmitDefaultValue = false)] public string NomeSyncro { get; set; }

        /// <summary>Sigla de quem executou (ex.: HVLO).</summary>
        [DataMember(Order = 15, EmitDefaultValue = false)] public string SiglaSyncro { get; set; }
    }
}
