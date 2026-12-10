using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Autodesk.Revit.UI;
using Microsoft.Win32;
using Syncro.Infra;
using Syncro.Infra.Rotinas;
using Syncro.Interface.Html;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Json;
using Syncro.Nucleo.Rotinas;

namespace Syncro.Interface.Rotinas
{
    /// <summary>
    /// Personalização de Rotinas (página Web/ferramentas/personalizacao-rotinas.html, decisão 0007): adiciona
    /// rotinas Dynamo próprias à aba Personalização, troca ícone e nome, remove, liga a aba Sy-BIM e abre a tela
    /// de atalhos de teclado do Revit. A mesma classe serve a janelinha do Ctrl+clique (<see cref="EditarRotinaJanela"/>).
    ///
    /// Métodos para a página: iniciar, escolherDyn, escolherIcone, adicionar, renomear, trocarIcone, remover,
    /// mostrarSyBim, atalhos, abrirPasta.
    /// </summary>
    public class PersonalizacaoRotinasJanela : JanelaHtml
    {
        private static string _ultimaPastaDyn;
        private static string _ultimaPastaIcone;

        private readonly string _foco;

        /// <summary>Rotinas adicionadas enquanto a janela esteve aberta (para o log).</summary>
        public int Adicionadas { get; private set; }

        /// <summary>Alterações (nome, ícone, remoção, abas) feitas enquanto a janela esteve aberta.</summary>
        public int Alteracoes { get; private set; }

        /// <summary>Abre a tela completa.</summary>
        public PersonalizacaoRotinasJanela() : this("ferramentas/personalizacao-rotinas.html", null)
        {
            Title = "Personalização de Rotinas";
            Width = 900;
            Height = 680;
            MinWidth = 700;
            MinHeight = 520;
        }

        /// <summary>Abre uma página de rotinas, com foco numa rotina (janelinha do Ctrl+clique).</summary>
        protected PersonalizacaoRotinasJanela(string pagina, string foco) : base(pagina)
        {
            _foco = foco;
            ExigeDocumentoAtivo = false;

            Registrar("iniciar", _ => Estado());
            Registrar("escolherDyn", _ => EscolherDyn());
            Registrar("escolherIcone", _ => EscolherIcone());
            RegistrarNoRevit("adicionar", d =>
            {
                var r = GestaoProprias.Adicionar(App(), JsonSimples.Texto(d, "arquivo"), JsonSimples.Texto(d, "nome"), JsonSimples.Texto(d, "icone"));
                Adicionadas++;
                return new Dictionary<string, object> { ["estado"] = Estado(), ["id"] = r.Id };
            });
            RegistrarNoRevit("renomear", d =>
            {
                GestaoProprias.Renomear(JsonSimples.Texto(d, "id"), JsonSimples.Texto(d, "nome"));
                Alteracoes++;
                return Estado();
            });
            RegistrarNoRevit("trocarIcone", d =>
            {
                GestaoProprias.TrocarIcone(JsonSimples.Texto(d, "id"), JsonSimples.Texto(d, "icone"));
                Alteracoes++;
                return Estado();
            });
            RegistrarNoRevit("remover", d =>
            {
                var id = JsonSimples.Texto(d, "id");
                var r = RegistroRotinas.Propria(id);
                if (r == null) return Estado();
                if (!Mensagem.Confirmar(this, "Remover rotina", $"Tirar \"{r.Nome}\" da aba Personalização?\n\nO arquivo .dyn continua onde está. O botão some agora e sai da aba de vez ao reabrir o Revit.", "Remover"))
                    return null;
                GestaoProprias.Remover(id);
                Alteracoes++;
                return Estado();
            });
            RegistrarNoRevit("mostrarSyBim", d =>
            {
                Contexto.Configuracao.MostrarSyBim = JsonSimples.Booleano(d, "valor");
                Contexto.Configuracao.Salvar();
                MontadorAba.AtualizarAbas(App());
                Alteracoes++;
                return Estado();
            });
            RegistrarNoRevit("atalhos", _ =>
            {
                App().PostCommand(RevitCommandId.LookupPostableCommandId(PostableCommand.KeyboardShortcuts));
                return null;
            });
            Registrar("abrirPasta", d =>
            {
                var arquivo = RegistroRotinas.Propria(JsonSimples.Texto(d, "id"))?.CaminhoArquivo;
                if (arquivo != null && File.Exists(arquivo))
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{arquivo}\"") { UseShellExecute = true });
                return null;
            });
        }

        private static UIApplication App() =>
            ExecutorRevit.App ?? throw new InvalidOperationException("O Revit ainda não liberou a faixa de opções. Tente de novo.");

        // ------------------------------------------------------------------ estado

        private object Estado()
        {
            var disciplinas = SessaoSyncro.Atual?.Disciplinas ?? AbasSyncro.LerDisciplinas(Contexto.Configuracao.DisciplinasSalvas);
            return new Dictionary<string, object>
            {
                ["foco"] = _foco,
                ["proprias"] = RegistroRotinas.Proprias.Select(GestaoProprias.Resumo).ToList(),
                ["iconePadrao"] = Icones.DataUri(null),
                ["disciplinas"] = disciplinas,
                ["abas"] = MontadorAba.AbasPermitidas(),
                ["syBimEquipe"] = AbasSyncro.SyBimPelaEquipe(disciplinas),
                ["mostrarSyBim"] = Contexto.Configuracao.MostrarSyBim,
                ["syBimMontada"] = MontadorAba.Montada(AbasSyncro.AbaDa("BIM")),
                ["equipe"] = RegistroRotinas.Equipe.Count,
                ["problemas"] = RegistroRotinas.Problemas.ToList(),
            };
        }

        private object EscolherDyn()
        {
            var dialogo = new OpenFileDialog { Title = "Rotina Dynamo", Filter = "Rotina Dynamo (*.dyn)|*.dyn" };
            if (!string.IsNullOrEmpty(_ultimaPastaDyn) && Directory.Exists(_ultimaPastaDyn)) dialogo.InitialDirectory = _ultimaPastaDyn;
            if (dialogo.ShowDialog(this) != true) return null;
            var arquivo = dialogo.FileName;
            _ultimaPastaDyn = Path.GetDirectoryName(arquivo);

            var previa = new Dictionary<string, object>
            {
                ["arquivo"] = arquivo,
                ["nome"] = GestaoProprias.NomeSugerido(arquivo),
            };
            var daEquipe = GestaoProprias.DaEquipeComArquivo(arquivo);
            if (daEquipe != null) previa["equipe"] = $"Já é padrão da equipe: botão \"{daEquipe.Nome}\" na aba {daEquipe.Aba}.";
            try
            {
                var info = ArquivoDyn.Ler(arquivo);
                previa["versaoDynamo"] = VersoesDynamo.Pasta(info.VersaoDynamo);
                previa["pacotes"] = info.Pacotes.Select(p => p.ToString()).ToList();
                previa["comJanela"] = info.ComJanela;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException)
            {
                previa["erro"] = ex.Message;
            }
            return previa;
        }

        private object EscolherIcone()
        {
            var dialogo = new OpenFileDialog { Title = "Ícone do botão", Filter = "Imagem (*.png;*.jpg;*.jpeg;*.bmp;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.ico" };
            if (!string.IsNullOrEmpty(_ultimaPastaIcone) && Directory.Exists(_ultimaPastaIcone)) dialogo.InitialDirectory = _ultimaPastaIcone;
            if (dialogo.ShowDialog(this) != true) return null;
            _ultimaPastaIcone = Path.GetDirectoryName(dialogo.FileName);
            if (Icones.CarregarArquivo(dialogo.FileName, 32) == null) throw new InvalidOperationException("Não foi possível abrir a imagem.");
            return new Dictionary<string, object> { ["caminho"] = dialogo.FileName, ["icone"] = Icones.DataUri(dialogo.FileName) };
        }
    }

    /// <summary>Janelinha do Ctrl+clique num botão da aba Personalização: trocar ícone, renomear ou remover.</summary>
    public sealed class EditarRotinaJanela : PersonalizacaoRotinasJanela
    {
        private EditarRotinaJanela(RotinaDynamo rotina) : base("ferramentas/editar-rotina.html", rotina.Id)
        {
            Title = rotina.Nome;
            Width = 440;
            Height = 400;
            MinWidth = 380;
            MinHeight = 360;
            ResizeMode = System.Windows.ResizeMode.NoResize;
        }

        /// <summary>Abre a janelinha da rotina sem travar o Revit (uma por vez).</summary>
        public static void Abrir(RotinaDynamo rotina, UIApplication app)
        {
            const string ferramenta = "editar-rotina";
            var aberta = AtivarExistente(ferramenta);
            if (aberta != null) aberta.Close();
            var janela = new EditarRotinaJanela(rotina) { Ferramenta = ferramenta };
            janela.ComDono(app.MainWindowHandle);
            janela.MostrarSemTravar();
        }
    }
}
