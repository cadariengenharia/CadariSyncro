using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Syncro.Nucleo.Configuracao;
using Syncro.Nucleo.Rotinas;

namespace Syncro.Infra.Rotinas
{
    /// <summary>
    /// Rotinas Dynamo com botão nesta sessão do Revit (decisão 0007): as da equipe (catálogo da publicação) e as
    /// próprias da pessoa (aba Personalização). Guarda também qual slot (classe <c>RotinaSlotNNN</c>) cada uma usa.
    ///
    /// O slot muda de uma sessão para outra sem problema: o atalho de teclado do Revit fica preso ao nome interno
    /// do botão (<see cref="RotinaDynamo.NomeBotao"/>), não à classe.
    /// </summary>
    public static class RegistroRotinas
    {
        private static readonly Dictionary<int, RotinaDynamo> PorSlot = new Dictionary<int, RotinaDynamo>();
        private static readonly Dictionary<string, int> SlotDoId = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Rotinas da equipe que valem para esta versão do Revit.</summary>
        public static List<RotinaDynamo> Equipe { get; private set; } = new List<RotinaDynamo>();

        /// <summary>Rotinas próprias da pessoa (todas, inclusive as de outra versão do Revit).</summary>
        public static List<RotinaDynamo> Proprias { get; private set; } = new List<RotinaDynamo>();

        /// <summary>Itens dos catálogos que ficaram de fora e por quê (para o Sobre e o suporte).</summary>
        public static List<string> Problemas { get; } = new List<string>();

        /// <summary>Lê o catálogo da equipe e a lista própria. Nunca lança.</summary>
        public static void Carregar()
        {
            Problemas.Clear();
            var pasta = Contexto.Configuracao.PastaRotinasEfetiva;
            if (pasta != null)
            {
                var equipe = CatalogoRotinas.Ler(Path.Combine(pasta, CatalogoRotinas.ArquivoEquipe), false, out var pe);
                Problemas.AddRange(pe.Select(p => "Equipe: " + p));
                Equipe = equipe.Where(r => FaixaVersoes.Contem(r.VersoesRevit, Contexto.VersaoRevit)).ToList();
            }
            Proprias = CatalogoRotinas.Ler(ConfiguracaoSyncro.CaminhoRotinasProprias, true, out var pp);
            Problemas.AddRange(pp.Select(p => "Próprias: " + p));
        }

        /// <summary>Grava a lista própria (rotinas-proprias.json).</summary>
        public static void SalvarProprias() => CatalogoRotinas.Salvar(ConfiguracaoSyncro.CaminhoRotinasProprias, Proprias);

        /// <summary>Rotina própria pelo Id.</summary>
        public static RotinaDynamo Propria(string id) => Proprias.FirstOrDefault(r => r.Id == id);

        /// <summary>Rotina do slot (nula se o slot não foi usado nesta sessão).</summary>
        public static RotinaDynamo DoSlot(int slot) => PorSlot.TryGetValue(slot, out var r) ? r : null;

        /// <summary>
        /// Nome completo da classe do botão da rotina, reservando um slot se ela ainda não tiver.
        /// Nulo quando todos os slots já foram usados nesta sessão.
        /// </summary>
        public static string ClasseDo(RotinaDynamo rotina)
        {
            if (!SlotDoId.TryGetValue(rotina.Id, out var slot))
            {
                slot = Enumerable.Range(1, Slots.Total).FirstOrDefault(n => !PorSlot.ContainsKey(n));
                if (slot == 0) return null;
                SlotDoId[rotina.Id] = slot;
            }
            PorSlot[slot] = rotina; // a mesma rotina pode ter sido recarregada (nome, ícone novos)
            return $"{typeof(ComandoRotina).Namespace}.RotinaSlot{slot:000}";
        }
    }
}
