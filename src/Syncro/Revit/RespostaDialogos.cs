using System;
using System.Collections.Generic;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;

namespace Syncro.Revit
{
    /// <summary>
    /// Responde sozinho aos diálogos do Revit que param um lote (exportação, por exemplo), enquanto estiver ativo.
    /// Só os diálogos conhecidos (por <c>DialogId</c>) recebem resposta; os outros continuam aparecendo
    /// para a pessoa decidir e ficam registrados em <see cref="Desconhecidos"/>. Usar só durante o lote:
    /// <c>using (var d = new RespostaDialogos(uiapp, "Exportar folhas")) { ... }</c>.
    /// </summary>
    public sealed class RespostaDialogos : IDisposable
    {
        /// <summary>
        /// Diálogos conhecidos e a resposta dada (valor de <see cref="TaskDialogResult"/>).
        /// Para incluir um novo: rodar o lote, ver o id em <see cref="Desconhecidos"/> (vai para o log)
        /// e escolher a resposta que mantém o lote andando sem perder dados.
        /// </summary>
        private static readonly IDictionary<string, int> Conhecidos = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            // "Há vistas com modo temporário (ocultar/isolar, revelar ocultos...)". Opção 1 (CommandLink1) desliga
            // os modos temporários e exporta; opção 2 mantém. Desligar: o arquivo sai como a vista documentada,
            // sem elementos escondidos por um isolamento esquecido.
            ["TaskDialog_Really_Print_Or_Export_Temp_View_Modes"] = (int)TaskDialogResult.CommandLink1,
        };

        private readonly UIApplication _app;
        private readonly string _lote;

        /// <summary>Liga as respostas automáticas.</summary>
        /// <param name="app">Aplicação do Revit (interface).</param>
        /// <param name="lote">Nome do lote, só para o registro.</param>
        public RespostaDialogos(UIApplication app, string lote)
        {
            _app = app;
            _lote = lote;
            if (_app != null) _app.DialogBoxShowing += AoMostrarDialogo;
        }

        /// <summary>Diálogos respondidos ("id → resposta").</summary>
        public List<string> Respondidos { get; } = new List<string>();

        /// <summary>Diálogos sem resposta conhecida, deixados para a pessoa (id e texto, quando houver).</summary>
        public List<string> Desconhecidos { get; } = new List<string>();

        private void AoMostrarDialogo(object sender, DialogBoxShowingEventArgs e)
        {
            var id = e.DialogId ?? "";
            if (id.Length > 0 && Conhecidos.TryGetValue(id, out var resposta))
            {
                if (e.OverrideResult(resposta)) Respondidos.Add($"{id} → {resposta}");
                return;
            }
            var texto = e is TaskDialogShowingEventArgs td ? td.Message : e is MessageBoxShowingEventArgs mb ? mb.Message : "";
            Desconhecidos.Add(string.IsNullOrEmpty(texto) ? id : $"{id}: {texto}");
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_app != null) _app.DialogBoxShowing -= AoMostrarDialogo;
        }

        /// <summary>Lote em andamento (para mensagens).</summary>
        public override string ToString() => _lote;
    }
}
