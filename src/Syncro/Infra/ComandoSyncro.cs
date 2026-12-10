using System;
using System.Diagnostics;
using System.IO;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Syncro.Nucleo.Ferramentas;
using Syncro.Nucleo.Telemetria;

namespace Syncro.Infra
{
    /// <summary>O que a ferramenta devolve ao terminar.</summary>
    public sealed class ResultadoComando
    {
        private ResultadoComando(ResultadoExecucao resultado, string mensagem)
        {
            Resultado = resultado;
            Mensagem = mensagem;
        }

        /// <summary>Sucesso, Cancelado ou Erro.</summary>
        public ResultadoExecucao Resultado { get; }

        /// <summary>Resumo para o log.</summary>
        public string Mensagem { get; }

        /// <summary>Terminou bem.</summary>
        public static ResultadoComando Sucesso(string mensagem = null) =>
            new ResultadoComando(ResultadoExecucao.Sucesso, mensagem);

        /// <summary>A pessoa desistiu.</summary>
        public static ResultadoComando Cancelado(string mensagem = null) =>
            new ResultadoComando(ResultadoExecucao.Cancelado, mensagem ?? "Cancelado pelo usuário");

        /// <summary>Erro esperado (sem exceção), já explicado para a pessoa.</summary>
        public static ResultadoComando Erro(string mensagem) =>
            new ResultadoComando(ResultadoExecucao.Erro, mensagem);

        /// <summary>Janela aberta sem travar o Revit: o log é gravado quando ela fechar.</summary>
        internal Interface.Tema.JanelaSyncro Janela { get; private set; }

        /// <summary>Resultado calculado quando a janela fecha.</summary>
        internal Func<ResultadoComando> AoFechar { get; private set; }

        /// <summary>Resultado adiado para o fechamento da janela.</summary>
        internal static ResultadoComando Adiado(Interface.Tema.JanelaSyncro janela, Func<ResultadoComando> aoFechar) =>
            new ResultadoComando(ResultadoExecucao.Sucesso, "Janela aberta") { Janela = janela, AoFechar = aoFechar };
    }

    /// <summary>
    /// Base de toda ferramenta C# do Syncro (decisão 0002). Cuida do log, do tempo de execução
    /// e do tratamento de erro; a ferramenta só implementa <see cref="Executar"/> e o <see cref="Manifesto"/>.
    /// Classes concretas são encontradas sozinhas pelo <see cref="CatalogoFerramentas"/>.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public abstract class ComandoSyncro : IExternalCommand
    {
        /// <summary>Descrição da ferramenta (nome, versão, painel...).</summary>
        public abstract ManifestoFerramenta Manifesto { get; }

        /// <summary>Trabalho da ferramenta. Exceções são registradas no log e mostradas em TaskDialog.</summary>
        protected abstract ResultadoComando Executar(ExternalCommandData dados);

        /// <summary>A ferramenta só roda com alguém conectado (padrão: sim).</summary>
        protected virtual bool ExigeLogin => true;

        /// <summary>
        /// Mostra a tela "Abrindo..." enquanto <see cref="Executar"/> roda (padrão: sim). Rotinas Dynamo desligam:
        /// as janelas das rotinas (Data-Shapes) não são do Syncro e ficariam atrás da tela.
        /// </summary>
        protected virtual bool MostraCarregamento => true;

        /// <summary>
        /// Abre a janela da ferramenta sem travar o Revit. Se ela já estiver aberta, só traz para a frente.
        /// O log da execução é gravado quando a janela fecha, com o resultado devolvido por <paramref name="aoFechar"/>.
        /// </summary>
        protected ResultadoComando AbrirSemTravar(Interface.Tema.JanelaSyncro janela, Document doc, IntPtr janelaRevit, Func<ResultadoComando> aoFechar)
        {
            janela.Ferramenta = Manifesto.Id;
            janela.Documento = doc;
            janela.ComDono(janelaRevit);
            janela.MostrarSemTravar();
            return ResultadoComando.Adiado(janela, aoFechar);
        }

        /// <summary>Se a janela da ferramenta já estiver aberta, traz para a frente e devolve verdadeiro.</summary>
        protected bool JaAberta() => Interface.Tema.JanelaSyncro.AtivarExistente(Manifesto.Id) != null;

        /// <inheritdoc />
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            var manifesto = Manifesto;
            var cronometro = Stopwatch.StartNew();
            var registro = new RegistroExecucao
            {
                DataHora = DateTime.UtcNow.ToString("o"),
                Usuario = Environment.UserName,
                Maquina = Environment.MachineName,
                VersaoRevit = Contexto.VersaoRevit,
                VersaoSyncro = Contexto.VersaoSyncro,
                FerramentaId = manifesto.Id,
                FerramentaVersao = manifesto.Versao,
                Documento = NomeDocumento(commandData),
            };

            Result retorno;
            ResultadoComando adiado = null;
            ExecutorRevit.EmContextoApi = true;
            ExecutorRevit.App = commandData.Application;
            try
            {
                if (ExigeLogin && !SessaoSyncro.Garantir(commandData.Application.MainWindowHandle))
                {
                    registro.Resultado = nameof(ResultadoExecucao.Cancelado);
                    registro.Mensagem = "Sem login";
                    return Result.Cancelled;
                }
                if (SessaoSyncro.Ativa) MontadorAba.AtualizarAbas(commandData.Application);
                registro.UsuarioSyncro = SessaoSyncro.Atual?.Email;
                registro.NomeSyncro = SessaoSyncro.Atual?.Nome;
                registro.SiglaSyncro = SessaoSyncro.Atual?.Sigla;

                ResultadoComando resultado = null;
                if (MostraCarregamento)
                    Interface.Tema.JanelaSyncro.ComCarregamento("Abrindo " + manifesto.Nome, commandData.Application.MainWindowHandle,
                        () => resultado = Executar(commandData));
                else resultado = Executar(commandData);
                resultado = resultado ?? ResultadoComando.Sucesso();
                if (resultado.Janela != null) adiado = resultado;
                registro.Resultado = resultado.Resultado.ToString();
                registro.Mensagem = resultado.Mensagem;
                retorno = resultado.Resultado == ResultadoExecucao.Cancelado ? Result.Cancelled
                    : resultado.Resultado == ResultadoExecucao.Erro ? Result.Failed
                    : Result.Succeeded;
                if (resultado.Resultado == ResultadoExecucao.Erro) message = resultado.Mensagem;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                registro.Resultado = nameof(ResultadoExecucao.Cancelado);
                registro.Mensagem = "Cancelado pelo usuário";
                retorno = Result.Cancelled;
            }
            catch (Exception ex)
            {
                registro.Resultado = nameof(ResultadoExecucao.Erro);
                registro.Mensagem = ex.Message;
                registro.Detalhe = ex.ToString();
                retorno = Result.Cancelled; // evita o diálogo genérico do Revit; o nosso explica melhor
                MostrarErro(manifesto, ex);
            }
            finally
            {
                ExecutorRevit.EmContextoApi = false;
                if (adiado == null)
                {
                    cronometro.Stop();
                    registro.DuracaoMs = cronometro.ElapsedMilliseconds;
                    Contexto.Log.Registrar(registro);
                }
                else
                {
                    // Janela sem travar: grava o log ao fechar, com o tempo total de uso.
                    adiado.Janela.Closed += (s, e) =>
                    {
                        try
                        {
                            var final = adiado.AoFechar?.Invoke() ?? ResultadoComando.Sucesso();
                            registro.Resultado = final.Resultado.ToString();
                            registro.Mensagem = final.Mensagem;
                        }
                        catch (Exception ex)
                        {
                            registro.Resultado = nameof(ResultadoExecucao.Erro);
                            registro.Mensagem = ex.Message;
                        }
                        cronometro.Stop();
                        registro.DuracaoMs = cronometro.ElapsedMilliseconds;
                        Contexto.Log.Registrar(registro);
                    };
                }
            }
            return retorno;
        }

        private static string NomeDocumento(ExternalCommandData dados)
        {
            try
            {
                var doc = dados?.Application?.ActiveUIDocument?.Document;
                if (doc == null) return null;
                return string.IsNullOrEmpty(doc.PathName) ? doc.Title : Path.GetFileName(doc.PathName);
            }
            catch
            {
                return null;
            }
        }

        private static void MostrarErro(ManifestoFerramenta manifesto, Exception ex)
        {
            var dialogo = new TaskDialog("Syncro")
            {
                MainInstruction = $"{manifesto.Nome} terminou com erro",
                MainContent = ex.Message,
                ExpandedContent = ex.ToString(),
                FooterText = "O detalhe foi gravado no log do Syncro (botão Log de uso).",
                MainIcon = TaskDialogIcon.TaskDialogIconError,
            };
            dialogo.Show();
        }
    }
}
