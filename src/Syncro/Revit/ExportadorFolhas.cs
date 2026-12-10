using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Syncro.Nucleo;
using Syncro.Nucleo.Exportacao;

namespace Syncro.Revit
{
    /// <summary>
    /// Exporta folhas para PDF (exportador nativo do Revit 2022+, sem impressora virtual) e DWG,
    /// de um ou mais projetos abertos. Cada folha é uma chamada, para controlar o nome do arquivo
    /// e isolar falhas. PDF combinado: um por projeto, ou um por valor do parâmetro de agrupamento
    /// (a API não junta documentos diferentes). Cada arquivo vira um <see cref="ItemResultado"/>.
    /// </summary>
    public sealed class ExportadorFolhas
    {
        private readonly IDictionary<string, Document> _documentos;

        /// <summary>Cria o exportador com os documentos (chave -> documento).</summary>
        public ExportadorFolhas(IDictionary<string, Document> documentos)
        {
            _documentos = documentos;
        }

        /// <summary>Executa a exportação.</summary>
        /// <param name="opcoes">Opções definidas na tela (as folhas já vêm na ordem desejada).</param>
        /// <param name="progresso">Chamado a cada arquivo: (passo atual, total, texto). Pode ser nulo.</param>
        public ResultadoExportacao Exportar(OpcoesExportacao opcoes, Action<int, int, string> progresso = null)
        {
            var resultado = new ResultadoExportacao();
            var fila = MontarFila(opcoes);
            var projetos = opcoes.Folhas.Select(f => f.Documento).Distinct().Count();
            resultado.Projetos = projetos;

            for (var i = 0; i < fila.Count; i++)
            {
                var (item, doc, executar) = fila[i];
                progresso?.Invoke(i + 1, fila.Count, $"{item.Formato} {item.Folha} · {item.Projeto}");
                if (doc == null)
                {
                    item.Mensagem = "o projeto não está mais aberto";
                }
                else
                {
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(item.Arquivo));
                        item.Ok = executar(doc) && File.Exists(item.Arquivo);
                        if (!item.Ok) item.Mensagem = "o Revit não gerou o arquivo";
                    }
                    catch (Autodesk.Revit.Exceptions.OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        item.Mensagem = ex.Message;
                    }
                }

                resultado.Itens.Add(item);
                if (item.Ok) resultado.Gerados.Add(item.Arquivo);
                else resultado.Falhas.Add($"{item.Projeto} {item.Folha} ({item.Formato}): {item.Mensagem}");
            }
            return resultado;
        }

        /// <summary>Monta a fila: (item, documento, ação que exporta e devolve se o Revit aceitou).</summary>
        private List<(ItemResultado, Document, Func<Document, bool>)> MontarFila(OpcoesExportacao opcoes)
        {
            var fila = new List<(ItemResultado, Document, Func<Document, bool>)>();
            var porProjeto = opcoes.Folhas.GroupBy(f => f.Documento).ToList();
            var variosProjetos = porProjeto.Count > 1;

            foreach (var grupo in porProjeto)
            {
                _documentos.TryGetValue(grupo.Key, out var doc);
                var folhas = grupo.ToList();
                var projeto = folhas[0].Projeto;

                if (opcoes.Pdf)
                {
                    var pasta = Pasta(opcoes, projeto, "PDF");
                    if (opcoes.PdfCombinado)
                    {
                        var conjuntos = string.IsNullOrWhiteSpace(opcoes.AgruparPor)
                            ? new[] { (rotulo: "", lista: folhas) }.ToList()
                            : folhas.GroupBy(f => string.IsNullOrWhiteSpace(f.Grupo) ? "Sem grupo" : f.Grupo)
                                .Select(g => (rotulo: g.Key, lista: g.ToList())).ToList();
                        foreach (var (rotulo, lista) in conjuntos)
                        {
                            var nome = NomeCombinado(opcoes, projeto, rotulo, variosProjetos);
                            var ids = lista.Select(f => IdsRevit.Criar(f.Id)).ToList();
                            fila.Add((new ItemResultado
                            {
                                Projeto = projeto,
                                Folha = rotulo.Length > 0 ? $"PDF combinado: {rotulo}" : "PDF combinado",
                                Formato = "PDF",
                                Arquivo = Path.Combine(pasta, nome + ".pdf"),
                                Folhas = lista,
                            }, doc, d => d.Export(pasta, ids, OpcoesPdf(opcoes, nome))));
                        }
                    }
                    else
                    {
                        foreach (var f in folhas)
                        {
                            var ids = new List<ElementId> { IdsRevit.Criar(f.Id) };
                            var nome = f.NomeArquivo;
                            fila.Add((Item(projeto, f, "PDF", Path.Combine(pasta, nome + ".pdf")), doc,
                                d => d.Export(pasta, ids, OpcoesPdf(opcoes, nome))));
                        }
                    }
                }

                if (opcoes.Dwg)
                {
                    var pasta = Pasta(opcoes, projeto, "DWG");
                    foreach (var f in folhas)
                    {
                        ICollection<ElementId> ids = new List<ElementId> { IdsRevit.Criar(f.Id) };
                        var nome = f.NomeArquivo;
                        fila.Add((Item(projeto, f, "DWG", Path.Combine(pasta, nome + ".dwg")), doc,
                            d => d.Export(pasta, nome, ids, OpcoesDwg(d, opcoes))));
                    }
                }
            }
            return fila;
        }

        private static ItemResultado Item(string projeto, FolhaParaExportar f, string formato, string arquivo) => new ItemResultado
        {
            Projeto = projeto,
            Folha = f.Numero,
            Formato = formato,
            Arquivo = arquivo,
            Folhas = new List<FolhaParaExportar> { f },
        };

        private static string NomeCombinado(OpcoesExportacao opcoes, string projeto, string grupo, bool variosProjetos)
        {
            var baseNome = string.IsNullOrWhiteSpace(opcoes.NomePdfCombinado) ? "" : opcoes.NomePdfCombinado.Trim();
            string nome;
            if (grupo.Length > 0) nome = baseNome.Length > 0 ? $"{baseNome} - {grupo}" : grupo;
            else nome = baseNome.Length > 0 ? baseNome : projeto;
            if (variosProjetos && !opcoes.SubpastaPorProjeto && nome != projeto) nome += " - " + projeto;
            return PadraoNome.LimparNomeArquivo(nome);
        }

        private static string Pasta(OpcoesExportacao opcoes, string projeto, string formato)
        {
            var pasta = opcoes.Pasta;
            if (opcoes.SubpastaPorProjeto) pasta = Path.Combine(pasta, PadraoNome.LimparNomeArquivo(projeto));
            if (opcoes.SubpastaPorFormato) pasta = Path.Combine(pasta, formato);
            return pasta;
        }

        private static PDFExportOptions OpcoesPdf(OpcoesExportacao opcoes, string nomeArquivo)
        {
            return new PDFExportOptions
            {
                Combine = true, // com uma folha por chamada, "combinar" é o que faz o FileName valer
                FileName = nomeArquivo,
                PaperFormat = ExportPaperFormat.Default, // tamanho do papel = tamanho da folha
                ZoomType = ZoomType.Zoom,
                ZoomPercentage = 100,
                ExportQuality = PDFExportQualityType.DPI600,
                RasterQuality = RasterQualityType.High,
                ColorDepth = opcoes.Cor == CorPdf.Colorido ? ColorDepthType.Color
                    : opcoes.Cor == CorPdf.TonsDeCinza ? ColorDepthType.GrayScale
                    : ColorDepthType.BlackLine,
                HideCropBoundaries = opcoes.OcultarElementosAuxiliares,
                HideReferencePlane = opcoes.OcultarElementosAuxiliares,
                HideScopeBoxes = opcoes.OcultarElementosAuxiliares,
                HideUnreferencedViewTags = opcoes.OcultarElementosAuxiliares,
                MaskCoincidentLines = true,
                ViewLinksInBlue = false,
                StopOnError = false,
            };
        }

        private static DWGExportOptions OpcoesDwg(Document doc, OpcoesExportacao opcoes)
        {
            DWGExportOptions dwg = null;
            if (!string.IsNullOrWhiteSpace(opcoes.ConfiguracaoDwg))
            {
                try { dwg = DWGExportOptions.GetPredefinedOptions(doc, opcoes.ConfiguracaoDwg); }
                catch { dwg = null; } // configuração não existe neste projeto: usa a padrão
            }
            dwg = dwg ?? new DWGExportOptions();
            dwg.MergedViews = opcoes.DwgMesclado;
            return dwg;
        }

        /// <summary>Opções para repetir só os itens que falharam (mesmas configurações, só aquelas folhas e formatos).</summary>
        public static IList<OpcoesExportacao> OpcoesParaRepetir(OpcoesExportacao original, IEnumerable<ItemResultado> falhas)
        {
            var lista = new List<OpcoesExportacao>();
            foreach (var formato in falhas.GroupBy(f => f.Formato))
            {
                var copia = original.Copiar();
                copia.Pdf = formato.Key == "PDF";
                copia.Dwg = formato.Key == "DWG";
                copia.Folhas = formato.SelectMany(f => f.Folhas).Distinct().ToList();
                lista.Add(copia);
            }
            return lista;
        }
    }
}
