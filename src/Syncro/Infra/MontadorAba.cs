using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.UI;
using Syncro.Infra.Rotinas;
using Syncro.Nucleo.Rotinas;

namespace Syncro.Infra
{
    /// <summary>
    /// Monta as abas do Syncro no Revit (decisões 0002 e 0007):
    /// <list type="bullet">
    /// <item><b>Syncro</b>: ferramentas gerais, para todos;</item>
    /// <item><b>Sy-BIM, Sy-HID, Sy-PCI...</b>: ferramentas C# com <c>Aba</c> no manifesto e as rotinas Dynamo da
    /// equipe, só para quem é da disciplina (lista da equipe) ou ligou a aba;</item>
    /// <item><b>Personalização</b>: rotinas próprias da pessoa.</item>
    /// </list>
    /// Abas sem nenhum botão não são criadas. Abas novas (login, rotina adicionada) entram com o Revit aberto;
    /// a API não apaga aba nem botão, então tirar só vale ao reabrir o Revit (botões removidos ficam ocultos).
    /// </summary>
    public static class MontadorAba
    {
        /// <summary>Nome da aba geral.</summary>
        public const string NomeAba = AbasSyncro.Syncro;

        /// <summary>Painel das rotinas próprias na aba Personalização.</summary>
        public const string PainelProprias = "Minhas rotinas";

        /// <summary>Ordem dos painéis das ferramentas C#. Painéis fora da lista entram depois, em ordem alfabética.</summary>
        public static readonly string[] OrdemPaineis = { "Syncro", "Documentação", "Família", "Modelagem", "Dados", "Personalização" };

        /// <summary>Ferramentas que ficam na gaveta do painel (seta embaixo do nome), não na faixa.</summary>
        public static readonly string[] NaGaveta = { "sobre" };

        private static readonly HashSet<string> AbasMontadas = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, RibbonItem> BotoesRotinas = new Dictionary<string, RibbonItem>(StringComparer.Ordinal);
        private static IList<FerramentaRegistrada> _ferramentas = new List<FerramentaRegistrada>();

        /// <summary>Monta as abas ao abrir o Revit, com as disciplinas guardadas da última pessoa conectada.</summary>
        public static void Montar(UIControlledApplication aplicacao, IList<FerramentaRegistrada> ferramentas)
        {
            _ferramentas = ferramentas;
            RegistroRotinas.Carregar();
            var faixa = new FaixaRevit(aplicacao);
            MontarAba(faixa, NomeAba);
            foreach (var aba in AbasPermitidas()) MontarAba(faixa, aba);
            MontarAba(faixa, AbasSyncro.Personalizacao);
        }

        /// <summary>
        /// Cria as abas Sy-* que a pessoa passou a ver (depois do login ou ao ligar a Sy-BIM). Barato quando nada mudou.
        /// </summary>
        public static void AtualizarAbas(UIApplication app)
        {
            try
            {
                var faltam = AbasPermitidas().Where(a => !AbasMontadas.Contains(a)).ToList();
                if (faltam.Count == 0) return;
                var faixa = new FaixaRevit(app);
                foreach (var aba in faltam) MontarAba(faixa, aba);
            }
            catch
            {
                // Aba nova é conforto: nunca impede a ferramenta de rodar.
            }
        }

        /// <summary>Abas Sy-* da pessoa: disciplinas da sessão (ou as guardadas) e a escolha de ver a Sy-BIM.</summary>
        public static List<string> AbasPermitidas()
        {
            var disciplinas = SessaoSyncro.Atual?.Disciplinas;
            if (disciplinas == null || disciplinas.Count == 0)
                disciplinas = AbasSyncro.LerDisciplinas(Contexto.Configuracao.DisciplinasSalvas);
            return AbasSyncro.AbasDaPessoa(disciplinas, Contexto.Configuracao.MostrarSyBim);
        }

        /// <summary>Verdadeiro se a aba já está no Revit nesta sessão.</summary>
        public static bool Montada(string aba) => AbasMontadas.Contains(aba);

        // ------------------------------------------------------------------ rotinas próprias (com o Revit aberto)

        /// <summary>Põe o botão de uma rotina própria nova na aba Personalização (cria a aba se preciso).</summary>
        /// <returns>Falso se não havia slot livre.</returns>
        public static bool AdicionarPropria(UIApplication app, RotinaDynamo rotina)
        {
            var faixa = new FaixaRevit(app);
            if (!AbasMontadas.Contains(AbasSyncro.Personalizacao))
                MontarAba(faixa, AbasSyncro.Personalizacao);
            else
            {
                var painel = faixa.Painel(AbasSyncro.Personalizacao, PainelProprias);
                var dados = DadosRotina(rotina);
                if (dados != null) BotoesRotinas[rotina.Id] = painel.AddItem(dados);
            }
            if (!BotoesRotinas.ContainsKey(rotina.Id)) return false;
            AtivarAba(AbasSyncro.Personalizacao);
            return true;
        }

        /// <summary>
        /// Traz a aba para a frente na faixa de opções (AdWindows, por reflexão: a Revit API não tem isso).
        /// Usado ao adicionar uma rotina, para a pessoa ver o botão novo. Falhar não atrapalha nada.
        /// </summary>
        public static void AtivarAba(string aba)
        {
            try
            {
                var gerente = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => a.GetName().Name == "AdWindows")?.GetType("Autodesk.Windows.ComponentManager");
                var faixa = gerente?.GetProperty("Ribbon")?.GetValue(null);
                var tab = faixa?.GetType().GetMethod("FindTab", new[] { typeof(string) })?.Invoke(faixa, new object[] { aba });
                tab?.GetType().GetProperty("IsActive")?.SetValue(tab, true);
            }
            catch
            {
                // só conforto visual
            }
        }

        /// <summary>Atualiza texto, dica e ícone do botão de uma rotina própria já na aba.</summary>
        public static void AtualizarBotao(RotinaDynamo rotina)
        {
            if (!BotoesRotinas.TryGetValue(rotina.Id, out var item)) return;
            RegistroRotinas.ClasseDo(rotina); // o slot passa a apontar para os dados novos
            item.ItemText = QuebrarTexto(rotina.Nome);
            item.ToolTip = DicaRotina(rotina);
            if (item is PushButton botao)
            {
                botao.LargeImage = IconeRotina(rotina, 32);
                botao.Image = IconeRotina(rotina, 16);
            }
        }

        /// <summary>Esconde o botão de uma rotina removida (a API não apaga; some de vez ao reabrir o Revit).</summary>
        public static void EsconderBotao(string id)
        {
            if (BotoesRotinas.TryGetValue(id, out var item)) item.Visible = false;
        }

        // ------------------------------------------------------------------ montagem

        private static void MontarAba(FaixaRevit faixa, string aba)
        {
            if (AbasMontadas.Contains(aba)) return;

            var ferramentas = aba == AbasSyncro.Personalizacao
                ? new List<FerramentaRegistrada>()
                : _ferramentas.Where(f => string.Equals(f.Manifesto.Aba ?? NomeAba, aba, StringComparison.Ordinal)).ToList();
            var rotinas = aba == AbasSyncro.Personalizacao
                ? RegistroRotinas.Proprias.Where(r => FaixaVersoes.Contem(r.VersoesRevit, Contexto.VersaoRevit)).ToList()
                : RegistroRotinas.Equipe.Where(r => r.Aba == aba).ToList();
            if (ferramentas.Count == 0 && rotinas.Count == 0) return;

            faixa.GarantirAba(aba);
            AbasMontadas.Add(aba);

            foreach (var grupo in ferramentas.GroupBy(f => f.Manifesto.Painel)
                         .OrderBy(g => PosicaoPainel(g.Key))
                         .ThenBy(g => g.Key, StringComparer.CurrentCulture))
            {
                var painel = faixa.Painel(aba, grupo.Key);
                var ordenadas = grupo.OrderBy(f => f.Manifesto.Nome, StringComparer.CurrentCulture).ToList();
                foreach (var f in ordenadas.Where(f => !NaGaveta.Contains(f.Manifesto.Id)))
                    AdicionarFerramenta(painel, f);
                var gaveta = ordenadas.Where(f => NaGaveta.Contains(f.Manifesto.Id)).ToList();
                if (gaveta.Count > 0)
                {
                    painel.AddSlideOut();
                    foreach (var f in gaveta) AdicionarFerramenta(painel, f);
                }
            }

            if (aba == AbasSyncro.Personalizacao)
            {
                var painel = faixa.Painel(aba, PainelProprias);
                foreach (var r in rotinas) AdicionarRotina(painel, r);
                return;
            }

            // Rotinas da equipe: painéis e botões na ordem do catálogo; mesma Pilha = botões empilhados.
            foreach (var porPainel in rotinas.GroupBy(r => r.Painel))
            {
                var painel = faixa.Painel(aba, porPainel.Key);
                var feitas = new HashSet<string>();
                foreach (var r in porPainel)
                {
                    if (feitas.Contains(r.Id)) continue;
                    var pilha = string.IsNullOrEmpty(r.Pilha)
                        ? new List<RotinaDynamo> { r }
                        : porPainel.Where(x => x.Pilha == r.Pilha).ToList();
                    foreach (var x in pilha) feitas.Add(x.Id);
                    if (pilha.Count == 2 || pilha.Count == 3) AdicionarPilha(painel, pilha);
                    else foreach (var x in pilha) AdicionarRotina(painel, x);
                }
            }
        }

        private static void AdicionarFerramenta(RibbonPanel painel, FerramentaRegistrada f)
        {
            var m = f.Manifesto;
            var dados = new PushButtonData("Syncro_" + m.Id, QuebrarTexto(m.Nome), Contexto.CaminhoAssembly, f.Classe.FullName)
            {
                ToolTip = m.Descricao,
                LongDescription = $"Versão {m.Versao} · {m.Autor} · Revit {m.VersoesRevit}",
                LargeImage = Icones.Carregar(m.Icone, 32),
                Image = Icones.Carregar(m.Icone, 16),
            };
            var botao = (PushButton)painel.AddItem(dados);
            if (!string.IsNullOrWhiteSpace(m.ProcedimentoInterno))
                botao.SetContextualHelp(new ContextualHelp(ContextualHelpType.Url, m.ProcedimentoInterno));
        }

        private static void AdicionarRotina(RibbonPanel painel, RotinaDynamo r)
        {
            var dados = DadosRotina(r);
            if (dados != null) BotoesRotinas[r.Id] = painel.AddItem(dados);
        }

        private static void AdicionarPilha(RibbonPanel painel, IList<RotinaDynamo> pilha)
        {
            var dados = pilha.Select(DadosRotina).ToList();
            if (dados.Any(d => d == null))
            {
                foreach (var r in pilha) AdicionarRotina(painel, r);
                return;
            }
            var itens = dados.Count == 2 ? painel.AddStackedItems(dados[0], dados[1]) : painel.AddStackedItems(dados[0], dados[1], dados[2]);
            for (var i = 0; i < itens.Count && i < pilha.Count; i++) BotoesRotinas[pilha[i].Id] = itens[i];
        }

        /// <summary>Dados do botão de uma rotina; nulo se não há slot livre.</summary>
        private static PushButtonData DadosRotina(RotinaDynamo r)
        {
            var classe = RegistroRotinas.ClasseDo(r);
            if (classe == null)
            {
                RegistroRotinas.Problemas.Add($"Sem slot livre para a rotina {r.Id} (máximo {Slots.Total} por sessão).");
                return null;
            }
            return new PushButtonData(r.NomeBotao, QuebrarTexto(r.Nome), Contexto.CaminhoAssembly, classe)
            {
                ToolTip = DicaRotina(r),
                LongDescription = DescricaoLonga(r),
                LargeImage = IconeRotina(r, 32),
                Image = IconeRotina(r, 16),
            };
        }

        private static string DicaRotina(RotinaDynamo r) => string.IsNullOrWhiteSpace(r.Descricao) ? "Rotina Dynamo: " + r.Nome : r.Descricao;

        private static string DescricaoLonga(RotinaDynamo r)
        {
            var partes = new List<string> { "Rotina Dynamo" };
            if (!string.IsNullOrWhiteSpace(r.Autor)) partes.Add(r.Autor);
            if (!string.IsNullOrWhiteSpace(r.Versao)) partes.Add("versão " + r.Versao);
            var texto = string.Join(" · ", partes) + "\n" + System.IO.Path.GetFileName(r.CaminhoArquivo ?? r.Arquivo ?? "");
            if (r.Propria) texto += "\n\nCtrl+clique: trocar ícone, renomear ou remover.";
            return texto;
        }

        private static System.Windows.Media.ImageSource IconeRotina(RotinaDynamo r, int tamanho) =>
            Icones.CarregarArquivo(r.CaminhoIcone, tamanho) ?? Icones.Carregar(Icones.Rotina, tamanho);

        private static int PosicaoPainel(string painel)
        {
            var i = Array.IndexOf(OrdemPaineis, painel);
            return i < 0 ? OrdemPaineis.Length : i;
        }

        /// <summary>Quebra nomes de duas palavras em duas linhas, como os botões nativos do Revit.</summary>
        private static string QuebrarTexto(string nome)
        {
            var i = nome.IndexOf(' ');
            return i > 0 ? nome.Substring(0, i) + "\n" + nome.Substring(i + 1) : nome;
        }

        /// <summary>
        /// Faixa de opções do Revit vista do mesmo jeito ao abrir (UIControlledApplication) e com o Revit aberto
        /// (UIApplication): as duas criam abas e painéis, mas não têm interface comum.
        /// </summary>
        private sealed class FaixaRevit
        {
            private readonly Action<string> _criarAba;
            private readonly Func<string, string, RibbonPanel> _criarPainel;
            private readonly Func<string, IList<RibbonPanel>> _paineis;

            public FaixaRevit(UIControlledApplication a)
            {
                _criarAba = a.CreateRibbonTab;
                _criarPainel = a.CreateRibbonPanel;
                _paineis = a.GetRibbonPanels;
            }

            public FaixaRevit(UIApplication a)
            {
                _criarAba = a.CreateRibbonTab;
                _criarPainel = a.CreateRibbonPanel;
                _paineis = a.GetRibbonPanels;
            }

            public void GarantirAba(string aba)
            {
                try { _criarAba(aba); }
                catch (Autodesk.Revit.Exceptions.ArgumentException) { /* aba já existe */ }
            }

            public RibbonPanel Painel(string aba, string nome)
            {
                GarantirAba(aba);
                return _paineis(aba).FirstOrDefault(p => p.Name == nome) ?? _criarPainel(aba, nome);
            }
        }
    }
}
