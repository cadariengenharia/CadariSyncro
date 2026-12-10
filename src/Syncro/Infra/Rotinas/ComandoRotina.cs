using System.Windows.Input;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.UI;
using Syncro.Interface.Rotinas;
using Syncro.Nucleo.Ferramentas;
using Syncro.Nucleo.Rotinas;
using Syncro.Revit;

namespace Syncro.Infra.Rotinas
{
    /// <summary>
    /// Botão de uma rotina Dynamo (decisão 0007). Cada botão usa uma classe <c>RotinaSlotNNN</c> (gerada em
    /// SlotsRotina.cs), porque o Revit não diz qual botão foi clicado; o slot aponta para a rotina no
    /// <see cref="RegistroRotinas"/>. Passa pelo mesmo log e login das outras ferramentas.
    ///
    /// Ctrl+clique num botão da aba Personalização abre a edição da rotina (ícone, nome, remover) em vez de rodar.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public abstract class ComandoRotina : ComandoSyncro
    {
        /// <summary>Número do slot (1 a <see cref="Slots.Total"/>).</summary>
        protected abstract int Slot { get; }

        private RotinaDynamo Rotina => RegistroRotinas.DoSlot(Slot);

        /// <inheritdoc />
        public override ManifestoFerramenta Manifesto
        {
            get
            {
                var r = Rotina;
                return new ManifestoFerramenta
                {
                    Id = r?.Id ?? "rotina-sem-registro",
                    Nome = r?.Nome ?? "Rotina",
                    Versao = string.IsNullOrWhiteSpace(r?.Versao) ? "-" : r.Versao,
                    Autor = r?.Autor ?? "-",
                    Descricao = r?.Descricao ?? "Rotina Dynamo",
                    Aba = r?.Aba,
                    Painel = r?.Painel ?? AbasSyncro.Personalizacao,
                    Tipo = TipoFerramenta.Dynamo,
                    VersoesRevit = r?.VersoesRevit ?? "",
                };
            }
        }

        /// <summary>Edição pelo Ctrl+clique não precisa de login.</summary>
        protected override bool ExigeLogin => !PedeEdicao();

        /// <summary>A tela de carregamento ficaria por cima das janelas da rotina (Data-Shapes).</summary>
        protected override bool MostraCarregamento => false;

        private bool PedeEdicao() => Rotina?.Propria == true && (Keyboard.Modifiers & ModifierKeys.Control) != 0;

        /// <inheritdoc />
        protected override ResultadoComando Executar(ExternalCommandData dados)
        {
            var rotina = Rotina;
            if (rotina == null)
                return ResultadoComando.Erro("Este botão não tem rotina nesta sessão. Feche e abra o Revit de novo.");

            if (PedeEdicao())
            {
                EditarRotinaJanela.Abrir(rotina, dados.Application);
                return ResultadoComando.Sucesso("Ctrl+clique: edição da rotina");
            }
            return ExecutorDynamo.Executar(dados.Application, rotina);
        }
    }
}
