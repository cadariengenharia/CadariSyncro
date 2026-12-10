using System;
using System.Collections.Concurrent;
using Autodesk.Revit.UI;

namespace Syncro.Infra
{
    /// <summary>
    /// Fila de ações que precisam da API do Revit, vindas de janelas que não travam o Revit (modeless).
    /// O Revit só aceita chamadas à API dentro de um comando ou de um ExternalEvent; esta classe é o
    /// ExternalEvent único do Syncro. As ações rodam na thread principal do Revit, a mesma das janelas WPF,
    /// então podem atualizar a tela e abrir mensagens normalmente.
    /// </summary>
    public sealed class ExecutorRevit : IExternalEventHandler
    {
        private static readonly ConcurrentQueue<Action> Fila = new ConcurrentQueue<Action>();
        private static ExternalEvent _evento;

        /// <summary>Verdadeiro enquanto o Syncro está dentro de um contexto válido da API (comando ou evento).</summary>
        public static bool EmContextoApi { get; internal set; }

        /// <summary>
        /// Aplicação do Revit (interface), guardada no último comando ou evento do Syncro.
        /// Usada para conferir o documento ativo e assinar eventos de interface (diálogos) durante lotes.
        /// </summary>
        public static UIApplication App { get; internal set; }

        /// <summary>Cria o ExternalEvent. Chamar no OnStartup do Revit.</summary>
        public static void Inicializar()
        {
            if (_evento == null) _evento = ExternalEvent.Create(new ExecutorRevit());
        }

        /// <summary>Executa a ação já (se estiver no contexto da API) ou coloca na fila do Revit.</summary>
        public static void Executar(Action acao)
        {
            if (EmContextoApi || _evento == null)
            {
                acao();
                return;
            }
            Fila.Enqueue(acao);
            _evento.Raise();
        }

        /// <inheritdoc />
        public void Execute(UIApplication app)
        {
            App = app;
            EmContextoApi = true;
            try
            {
                while (Fila.TryDequeue(out var acao))
                {
                    try { acao(); }
                    catch (Exception ex)
                    {
                        TaskDialog.Show("Syncro", "Erro ao executar no Revit: " + ex.Message);
                    }
                }
            }
            finally
            {
                EmContextoApi = false;
            }
        }

        /// <inheritdoc />
        public string GetName() => "Syncro";
    }
}
