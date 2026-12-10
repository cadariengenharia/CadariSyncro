using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Syncro.Nucleo.Telemetria;
using Syncro.Revit;

namespace Syncro.Infra
{
    /// <summary>
    /// Ao abrir um projeto, atualiza os textos das Tabelas do Excel marcadas como automáticas
    /// cuja planilha mudou. Nunca interrompe a abertura: qualquer erro só vai para o log.
    /// </summary>
    public static class AtualizacaoTabelas
    {
        /// <summary>Evento DocumentOpened do Revit.</summary>
        public static void AoAbrir(object sender, DocumentOpenedEventArgs e)
        {
            var doc = e.Document;
            if (doc == null || doc.IsFamilyDocument || doc.IsLinked || doc.IsReadOnly) return;

            var cronometro = Stopwatch.StartNew();
            var registro = new RegistroExecucao
            {
                DataHora = DateTime.UtcNow.ToString("o"),
                Usuario = Environment.UserName,
                Maquina = Environment.MachineName,
                VersaoRevit = Contexto.VersaoRevit,
                VersaoSyncro = Contexto.VersaoSyncro,
                FerramentaId = "tabela-excel",
                FerramentaVersao = "automatico",
                Documento = string.IsNullOrEmpty(doc.PathName) ? doc.Title : Path.GetFileName(doc.PathName),
                UsuarioSyncro = SessaoSyncro.Atual?.Email,
            };

            try
            {
                var pendentes = VinculoTabela.Todas(doc).Where(x => x.vinculo.Automatico && x.vinculo.Desatualizada).ToList();
                if (pendentes.Count == 0) return;

                var ok = 0;
                var falhas = 0;
                using (var t = new TransacaoSyncro(doc, "Syncro: Atualizar tabelas do Excel"))
                {
                    t.Start();
                    foreach (var (vista, vinculo) in pendentes)
                    {
                        try { TabelaDesenho.AtualizarDados(doc, vista, vinculo); ok++; }
                        catch { falhas++; }
                    }
                    t.Commit();
                }
                registro.Resultado = falhas == 0 ? nameof(ResultadoExecucao.Sucesso) : nameof(ResultadoExecucao.Erro);
                registro.Mensagem = $"Atualização automática: {ok} tabela(s) atualizada(s), {falhas} falha(s)";
            }
            catch (Exception ex)
            {
                registro.Resultado = nameof(ResultadoExecucao.Erro);
                registro.Mensagem = "Atualização automática falhou: " + ex.Message;
                registro.Detalhe = ex.ToString();
            }

            if (registro.Resultado == null) return; // nada para atualizar: não polui o log
            registro.DuracaoMs = cronometro.ElapsedMilliseconds;
            Contexto.Log.Registrar(registro);
        }
    }
}
