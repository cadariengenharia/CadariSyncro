using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface;
using Syncro.Interface.Carregamento;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Exportacao;
using Syncro.Nucleo.Ferramentas;
using Syncro.Revit;

namespace Syncro.Comandos
{
    /// <summary>Exporta folhas de um ou mais projetos abertos para PDF e DWG, com nome por parâmetros.</summary>
    [Transaction(TransactionMode.Manual)]
    public class ExportarFolhasComando : ComandoSyncro
    {
        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "exportar-folhas",
            Nome = "Exportar folhas",
            Versao = "0.4.0",
            Autor = "Henrique Viana",
            Descricao = "Exporta folhas para PDF e DWG, de um ou de vários projetos abertos, com nome de arquivo montado a partir dos parâmetros da folha.",
            Painel = "Documentação",
            Tipo = TipoFerramenta.CSharp,
            VersoesRevit = "2022-2026",
            Icone = "exportar",
        };

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            if (JaAberta()) return ResultadoComando.Cancelado("Janela já aberta");
            var app = dados.Application;
            var dono = app.MainWindowHandle;
            var projetos = ColetorFolhas.ProjetosAbertos(app);
            if (projetos.Count == 0)
            {
                Mensagem.Mostrar(null, "Nenhum projeto aberto", "Abra um projeto do Revit (não família) para exportar folhas.");
                return ResultadoComando.Cancelado("Sem projeto aberto");
            }

            var folhas = new List<DadosFolha>();
            var conjuntos = new SortedDictionary<string, HashSet<string>>();
            var configuracoesDwg = new SortedSet<string>();
            using (var carga = TelaCarregamento.Mostrar("Lendo folhas", dono))
            {
                foreach (var p in projetos)
                {
                    carga.Detalhe = p.Nome;
                    folhas.AddRange(ColetorFolhas.Folhas(p));
                    foreach (var c in ColetorFolhas.ConjuntosDeFolhas(p))
                        conjuntos[projetos.Count > 1 ? $"{p.Nome} · {c.Key}" : c.Key] = c.Value;
                    foreach (var n in ColetorFolhas.ConfiguracoesDwg(p.Documento)) configuracoesDwg.Add(n);
                }
            }

            if (folhas.Count == 0)
            {
                Mensagem.Mostrar(null, "Sem folhas", "Os projetos abertos não têm folhas.");
                return ResultadoComando.Cancelado("Projetos sem folhas");
            }

            var config = Contexto.Configuracao;
            var ativo = projetos[0].Documento;
            var pastaInicial = !string.IsNullOrWhiteSpace(config.UltimaPastaExportacao)
                ? config.UltimaPastaExportacao
                : (string.IsNullOrEmpty(ativo.PathName) ? null : Path.GetDirectoryName(ativo.PathName));

            var modelo = new ExportarFolhasModelo(projetos, folhas, conjuntos, configuracoesDwg.ToList(),
                config.PadraoNomeExportacao, pastaInicial);

            // Pré-marca as folhas selecionadas no Navegador de Projeto do projeto ativo.
            if (app.ActiveUIDocument != null)
            {
                var selecionadas = new HashSet<string>(app.ActiveUIDocument.Selection.GetElementIds()
                    .Select(id => projetos[0].Chave + "|" + IdsRevit.Valor(id)));
                foreach (var item in modelo.Todas.Where(f => selecionadas.Contains(f.Dados.Chave))) item.Marcada = true;
            }

            var exportador = new ExportadorFolhas(projetos.ToDictionary(p => p.Chave, p => p.Documento));
            var dialogosRespondidos = new List<string>();
            var dialogosDesconhecidos = new List<string>();
            ResultadoExportacao Rodar(IList<OpcoesExportacao> lotes)
            {
                var total = new ResultadoExportacao();
                // Durante o lote: diálogos conhecidos do Revit respondidos sozinhos (ex.: vista com modo
                // temporário) e avisos descartados, para a exportação não parar esperando clique.
                using (var dialogos = new RespostaDialogos(ExecutorRevit.App ?? app, "Exportar folhas"))
                using (new SupressaoAvisosAplicacao(app.Application))
                using (var carga = TelaCarregamento.Mostrar("Exportando", dono))
                {
                    foreach (var lote in lotes)
                    {
                        var r = exportador.Exportar(lote, (passo, qtd, texto) =>
                        {
                            carga.Texto = $"Exportando {passo} de {qtd}";
                            carga.Detalhe = texto;
                        });
                        foreach (var i in r.Itens) total.Itens.Add(i);
                        total.Projetos = Math.Max(total.Projetos, r.Projetos);
                    }
                    total.DialogosRespondidos = dialogos.Respondidos;
                    dialogosRespondidos.AddRange(dialogos.Respondidos);
                    dialogosDesconhecidos.AddRange(dialogos.Desconhecidos);
                }
                return total;
            }

            // A janela fica aberta sem travar o Revit; cada Exportar roda no contexto do Revit e abre a fila de resultado.
            var gerados = 0;
            var falhas = 0;
            var exportacoes = 0;
            var janela = new ExportarFolhasJanela(modelo) { ExigeDocumentoAtivo = false }; // exporta de vários projetos abertos
            janela.AoExportar = opcoes =>
            {
                config.PadraoNomeExportacao = modelo.Padrao;
                config.UltimaPastaExportacao = modelo.Pasta;
                try { config.Salvar(); } catch { /* preferência; não impede a exportação */ }

                var resultado = Rodar(new[] { opcoes });
                var tela = new ResultadoExportacaoJanela(resultado, opcoes.Pasta,
                    itens => Rodar(ExportadorFolhas.OpcoesParaRepetir(opcoes, itens)));
                tela.Owner = janela;
                tela.ShowDialog();
                gerados += tela.Gerados;
                falhas += tela.Falhas;
                exportacoes++;
            };

            return AbrirSemTravar(janela, ativo, dono, () =>
            {
                if (exportacoes == 0) return ResultadoComando.Cancelado("Nenhuma exportação");
                var resumo = $"{gerados} arquivo(s) gerado(s), {falhas} falha(s), {exportacoes} exportação(ões)";
                if (dialogosRespondidos.Count > 0)
                    resumo += $"; diálogos respondidos: {string.Join(", ", dialogosRespondidos.Distinct().Take(10))}";
                if (dialogosDesconhecidos.Count > 0)
                    resumo += $"; diálogos sem resposta automática: {string.Join(" | ", dialogosDesconhecidos.Distinct().Take(10))}";
                return gerados == 0 ? ResultadoComando.Erro(resumo) : ResultadoComando.Sucesso(resumo);
            });
        }
    }
}
