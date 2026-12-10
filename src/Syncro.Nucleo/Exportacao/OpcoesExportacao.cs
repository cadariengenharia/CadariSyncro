using System.Collections.Generic;

namespace Syncro.Nucleo.Exportacao
{
    /// <summary>Modo de cor do PDF.</summary>
    public enum CorPdf
    {
        /// <summary>Colorido.</summary>
        Colorido,
        /// <summary>Tons de cinza.</summary>
        TonsDeCinza,
        /// <summary>Preto e branco.</summary>
        PretoEBranco,
    }

    /// <summary>Uma folha a exportar, com o nome de arquivo já resolvido.</summary>
    public sealed class FolhaParaExportar
    {
        /// <summary>Chave do projeto (documento aberto) de onde vem a folha.</summary>
        public string Documento { get; set; }

        /// <summary>Nome do projeto (para subpasta e mensagens).</summary>
        public string Projeto { get; set; }

        /// <summary>Id do elemento ViewSheet (número).</summary>
        public long Id { get; set; }

        /// <summary>Número da folha (para mensagens).</summary>
        public string Numero { get; set; }

        /// <summary>Nome do arquivo, sem extensão.</summary>
        public string NomeArquivo { get; set; }

        /// <summary>Valor do parâmetro de agrupamento do PDF combinado (vazio = sem grupo).</summary>
        public string Grupo { get; set; } = "";
    }

    /// <summary>Tudo que a tela de exportação decide; o exportador só lê isto.</summary>
    public sealed class OpcoesExportacao
    {
        /// <summary>Folhas na ordem de exportação (podem vir de vários projetos).</summary>
        public IList<FolhaParaExportar> Folhas { get; set; } = new List<FolhaParaExportar>();

        /// <summary>Pasta de destino.</summary>
        public string Pasta { get; set; }

        /// <summary>Cria subpastas PDF e DWG dentro da pasta de destino.</summary>
        public bool SubpastaPorFormato { get; set; }

        /// <summary>Cria uma subpasta por projeto (quando há mais de um).</summary>
        public bool SubpastaPorProjeto { get; set; }

        /// <summary>Exportar PDF.</summary>
        public bool Pdf { get; set; } = true;

        /// <summary>Juntar as folhas de cada projeto em um único PDF.</summary>
        public bool PdfCombinado { get; set; }

        /// <summary>Parâmetro que separa o PDF combinado em vários (um por valor). Nulo = um por projeto.</summary>
        public string AgruparPor { get; set; }

        /// <summary>Nome do PDF combinado, sem extensão (com vários projetos, ganha o nome do projeto no fim).</summary>
        public string NomePdfCombinado { get; set; }

        /// <summary>Modo de cor.</summary>
        public CorPdf Cor { get; set; } = CorPdf.Colorido;

        /// <summary>Ocultar limites de recorte, planos de referência, caixas de escopo e tags sem referência.</summary>
        public bool OcultarElementosAuxiliares { get; set; } = true;

        /// <summary>Exportar DWG.</summary>
        public bool Dwg { get; set; }

        /// <summary>Nome da configuração de exportação DWG; vazio usa a padrão do Revit.</summary>
        public string ConfiguracaoDwg { get; set; }

        /// <summary>Vistas mescladas em um só DWG (sem referências externas por vista).</summary>
        public bool DwgMesclado { get; set; } = true;

        /// <summary>Cópia rasa (para repetir só parte da exportação com as mesmas configurações).</summary>
        public OpcoesExportacao Copiar() => (OpcoesExportacao)MemberwiseClone();
    }

    /// <summary>Um arquivo da fila de exportação, com o resultado.</summary>
    public sealed class ItemResultado
    {
        /// <summary>Projeto.</summary>
        public string Projeto { get; set; }

        /// <summary>Folha (número) ou "PDF combinado".</summary>
        public string Folha { get; set; }

        /// <summary>PDF ou DWG.</summary>
        public string Formato { get; set; }

        /// <summary>Caminho do arquivo esperado.</summary>
        public string Arquivo { get; set; }

        /// <summary>Gerado com sucesso.</summary>
        public bool Ok { get; set; }

        /// <summary>Motivo da falha (vazio se ok).</summary>
        public string Mensagem { get; set; } = "";

        /// <summary>Texto da coluna Situação.</summary>
        public string Situacao => Ok ? "Gerado" : "Falha: " + Mensagem;

        /// <summary>Folhas que entram neste arquivo (para repetir só as falhas).</summary>
        public List<FolhaParaExportar> Folhas { get; set; } = new List<FolhaParaExportar>();
    }

    /// <summary>Resultado de uma exportação, para mostrar à pessoa e gravar no log.</summary>
    public sealed class ResultadoExportacao
    {
        /// <summary>Um item por arquivo, na ordem da fila.</summary>
        public IList<ItemResultado> Itens { get; } = new List<ItemResultado>();

        /// <summary>Arquivos gerados com sucesso.</summary>
        public IList<string> Gerados { get; } = new List<string>();

        /// <summary>Falhas (folha e motivo).</summary>
        public IList<string> Falhas { get; } = new List<string>();

        /// <summary>Quantos projetos entraram.</summary>
        public int Projetos { get; set; }

        /// <summary>Diálogos do Revit respondidos automaticamente durante o lote (id e resposta), para o relatório.</summary>
        public IList<string> DialogosRespondidos { get; set; } = new List<string>();

        /// <summary>Resumo de uma linha para o log.</summary>
        public string Resumo =>
            $"{Gerados.Count} arquivo(s) gerado(s), {Falhas.Count} falha(s)" + (Projetos > 1 ? $", {Projetos} projetos" : "");
    }
}
