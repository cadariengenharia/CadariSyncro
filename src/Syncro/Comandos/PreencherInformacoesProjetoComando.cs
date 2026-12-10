using System;
using System.IO;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Nucleo.Ferramentas;
using Syncro.Nucleo.InformacoesProjeto;
using Syncro.Nucleo.Planilhas;
using Syncro.Revit;

namespace Syncro.Comandos
{
    /// <summary>
    /// Preenche as Informações do projeto, os carimbos e as folhas a partir da planilha RELAÇÃO DE PROJETOS.
    /// Clicou, preencheu: não pergunta nada e não mostra janela (pedido em 2026-12-10). O que aconteceu vai para o
    /// log de uso. Substitui a rotina Dynamo PREENCHER INFORMAÇÕES DE PROJETO (MULTIDISCIPLINAR).
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class PreencherInformacoesProjetoComando : ComandoSyncro
    {
        /// <summary>Local da planilha (o mesmo da rotina Dynamo). O campo PlanilhaRelacaoProjetos do config.json muda, se um dia precisar.</summary>
        public const string PlanilhaPadrao = @"Z:\Publico\RELAÇÃO DE PROJETOS.xlsm";

        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto { get; } = new ManifestoFerramenta
        {
            Id = "preencher-informacoes-projeto",
            Nome = "Informações de projeto",
            Versao = "0.2.0",
            Autor = "Henrique Viana",
            Descricao = "Busca o projeto (CA- + Número do projeto) na RELAÇÃO DE PROJETOS e preenche as Informações do projeto, o responsável técnico, os carimbos CA_Formato, o logo do cliente e o Aprovado/Verificado por de todas as folhas.",
            Painel = "Documentação",
            VersoesRevit = "2022-2026",
            Icone = "informacoes",
        };

        /// <summary>Nem a tela de carregamento: só o cursor de espera do Revit.</summary>
        protected override bool MostraCarregamento => false;

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            // Problemas esperados voltam como Cancelado: o Revit não abre diálogo e o motivo fica no log de uso.
            var doc = dados.Application.ActiveUIDocument?.Document;
            if (doc == null || doc.IsFamilyDocument) return ResultadoComando.Cancelado("Sem projeto aberto");

            var numero = InformacoesProjetoRevit.NumeroProjeto(doc);
            if (numero.Length == 0) return ResultadoComando.Cancelado("Sem Número do projeto em Informações do projeto");

            var planilha = string.IsNullOrWhiteSpace(Contexto.Configuracao.PlanilhaRelacaoProjetos)
                ? PlanilhaPadrao : Contexto.Configuracao.PlanilhaRelacaoProjetos;

            LinhaRelacao linha;
            try
            {
                var aba = PlanilhaXlsx.Ler(planilha)
                    .FirstOrDefault(a => string.Equals(a.Nome, RelacaoProjetos.Aba, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException($"sem a aba \"{RelacaoProjetos.Aba}\"");
                linha = RelacaoProjetos.Buscar(aba.Linhas, numero, out _);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is System.Xml.XmlException)
            {
                return ResultadoComando.Cancelado($"Planilha {planilha}: {ex.Message}");
            }

            var codigo = RelacaoProjetos.Codigo(numero);
            if (linha == null) return ResultadoComando.Cancelado(codigo + " não encontrado na RELAÇÃO DE PROJETOS");

            var resultado = InformacoesProjetoRevit.Aplicar(doc, linha, InformacoesProjetoRevit.Disciplina(doc));
            return ResultadoComando.Sucesso($"{codigo}, linha {linha.LinhaExcel}: " + string.Join(" | ", resultado));
        }
    }
}
