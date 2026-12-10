using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.Revit.UI;
using Syncro.Infra;
using Syncro.Interface.Carregamento;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Rotinas;

namespace Syncro.Revit
{
    /// <summary>
    /// Roda um .dyn no Dynamo do próprio Revit (decisão 0007), como o pyRevit: cria o comando do DynamoRevit com
    /// os dados de diário (journal data) que dizem qual arquivo abrir e como rodar. Tudo por reflexão, sem
    /// referência de compilação ao Dynamo (cada versão do Revit traz o seu).
    ///
    /// Antes de abrir o Dynamo, confere a versão em que a rotina foi salva e instala os pacotes que faltam.
    /// </summary>
    public static class ExecutorDynamo
    {
        /// <summary>Chaves do diário do DynamoRevit (classe Dynamo.Applications.JournalKeys), conferidas do 2022 ao 2026.</summary>
        private static class Chaves
        {
            public const string Caminho = "dynPath";
            public const string MostrarDynamo = "dynShowUI";
            public const string Automatico = "dynAutomation";
            public const string Executar = "dynPathExecute";
            public const string ForcarManual = "dynForceManualRun";
            public const string FecharModelo = "dynModelShutDown";
        }

        /// <summary>Roda a rotina. Problemas esperados viram mensagem para a pessoa e <see cref="ResultadoComando.Erro"/>.</summary>
        public static ResultadoComando Executar(UIApplication app, RotinaDynamo rotina)
        {
            var arquivo = rotina.CaminhoArquivo;
            if (string.IsNullOrWhiteSpace(arquivo) || !File.Exists(arquivo))
                return Falhar(rotina, "Arquivo da rotina não encontrado", $"O Syncro não achou o arquivo:\n{arquivo}\n\n" +
                    (rotina.Propria ? "Ctrl+clique no botão para remover a rotina ou adicione de novo apontando para o arquivo certo."
                                    : "Avise quem mantém o catálogo de rotinas da equipe."), "Arquivo não encontrado: " + arquivo);

            ArquivoDyn info;
            try { info = ArquivoDyn.Ler(arquivo); }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException)
            {
                return Falhar(rotina, "Não foi possível ler a rotina", ex.Message, ex.Message);
            }

            var pastaDynamo = PastaDynamo();
            var versaoDynamo = VersaoInstalada(pastaDynamo);
            if (versaoDynamo == null)
                return Falhar(rotina, "Dynamo não encontrado", "Este Revit não tem o Dynamo instalado (pasta AddIns\\DynamoForRevit).", "Dynamo não encontrado");

            var salva = VersoesDynamo.Ler(info.VersaoDynamo);
            var atual = VersoesDynamo.Ler(versaoDynamo);
            if (salva != null && atual != null && salva.Major > atual.Major)
                return Falhar(rotina, "Rotina de um Dynamo mais novo",
                    $"Esta rotina foi salva no Dynamo {VersoesDynamo.Pasta(info.VersaoDynamo)}, e este Revit {Contexto.VersaoRevit} tem o Dynamo {VersoesDynamo.Pasta(versaoDynamo)}. " +
                    "Use um Revit mais novo ou salve uma cópia da rotina na versão do Dynamo deste Revit.",
                    $"Dynamo {info.VersaoDynamo} > {versaoDynamo}");

            if (info.Pacotes.Count > 0)
            {
                List<string> falhas, instalados;
                using (var tela = TelaCarregamento.MostrarSeDemorar("Conferindo os pacotes do Dynamo", app.MainWindowHandle))
                    falhas = PacotesDynamo.Garantir(info.Pacotes, versaoDynamo, t => tela.Texto = t, out instalados);
                if (falhas.Count > 0)
                    return Falhar(rotina, "Faltam pacotes do Dynamo",
                        "Não foi possível instalar:\n• " + string.Join("\n• ", falhas) +
                        "\n\nInstale pelo Dynamo (Pacotes > Gerenciador de pacotes) e clique no botão de novo.",
                        "Pacotes: " + string.Join("; ", falhas));
                if (instalados.Count > 0 && DynamoIniciado())
                    Mensagem.Mostrar(null, "Pacotes instalados",
                        "Instalados agora: " + string.Join(", ", instalados) + ".\n\nO Dynamo já estava aberto nesta sessão e só enxerga pacotes novos ao reabrir o Revit. " +
                        "Se a rotina reclamar de nós faltando, feche e abra o Revit.");
            }

            var dados = new Dictionary<string, string>
            {
                [Chaves.Caminho] = arquivo,
                [Chaves.MostrarDynamo] = "False",
                // Rotina com janela (Data-Shapes) roda sem automação, senão a janela não aparece da 2ª vez em diante.
                [Chaves.Automatico] = info.ComJanela ? "False" : "True",
                [Chaves.Executar] = "True",
                [Chaves.ForcarManual] = "False",
                // Mantém o Dynamo carregado entre execuções: só a primeira é lenta.
                [Chaves.FecharModelo] = "False",
            };

            var resultado = Chamar(app, pastaDynamo, dados);
            switch (resultado)
            {
                case Result.Succeeded: return ResultadoComando.Sucesso("Rotina executada");
                case Result.Cancelled: return ResultadoComando.Cancelado("Cancelado no Dynamo");
                default: return ResultadoComando.Erro("O Dynamo terminou com falha");
            }
        }

        // ------------------------------------------------------------------ Dynamo do Revit

        /// <summary>Pasta AddIns\DynamoForRevit do Revit em uso.</summary>
        private static string PastaDynamo()
        {
            var revit = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule?.FileName ?? "") ?? "";
            return Path.Combine(revit, "AddIns", "DynamoForRevit");
        }

        /// <summary>Versão do DynamoCore.dll instalado (ex.: 3.3.0.6316). Nula sem Dynamo.</summary>
        private static string VersaoInstalada(string pastaDynamo)
        {
            var core = Path.Combine(pastaDynamo, "DynamoCore.dll");
            return File.Exists(core) ? FileVersionInfo.GetVersionInfo(core).FileVersion : null;
        }

        /// <summary>A DLL DynamoRevitDS já carregada pelo Revit (ou carregada agora da pasta do Dynamo).</summary>
        private static Assembly DynamoRevit(string pastaDynamo)
        {
            var carregada = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => string.Equals(a.GetName().Name, "DynamoRevitDS", StringComparison.OrdinalIgnoreCase));
            if (carregada != null) return carregada;
            var dll = Path.Combine(pastaDynamo, "Revit", "DynamoRevitDS.dll");
            if (!File.Exists(dll)) throw new FileNotFoundException("DynamoRevitDS.dll não encontrado", dll);
            return Assembly.LoadFrom(dll);
        }

        /// <summary>O Dynamo já iniciou nesta sessão (DynamoRevit.RevitDynamoModel preenchido).</summary>
        private static bool DynamoIniciado()
        {
            try
            {
                var asm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, "DynamoRevitDS", StringComparison.OrdinalIgnoreCase));
                var tipo = asm?.GetType("Dynamo.Applications.DynamoRevit");
                var prop = tipo?.GetProperty("RevitDynamoModel", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                return prop?.GetValue(null) != null;
            }
            catch
            {
                return false;
            }
        }

        private static Result Chamar(UIApplication app, string pastaDynamo, Dictionary<string, string> diario)
        {
            var asm = DynamoRevit(pastaDynamo);
            var tipoComando = asm.GetType("Dynamo.Applications.DynamoRevit", true);
            var tipoDados = asm.GetType("Dynamo.Applications.DynamoRevitCommandData", true);

            var dados = Activator.CreateInstance(tipoDados);
            tipoDados.GetProperty("Application").SetValue(dados, app);
            tipoDados.GetProperty("JournalData").SetValue(dados, diario);

            var comando = Activator.CreateInstance(tipoComando);
            var executar = tipoComando.GetMethod("ExecuteCommand", new[] { tipoDados })
                           ?? throw new MissingMethodException("Dynamo.Applications.DynamoRevit", "ExecuteCommand");
            try
            {
                return (Result)executar.Invoke(comando, new[] { dados });
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw; // não chega aqui
            }
        }

        private static ResultadoComando Falhar(RotinaDynamo rotina, string titulo, string texto, string log)
        {
            Mensagem.Mostrar(null, titulo, texto);
            return ResultadoComando.Erro(log);
        }
    }
}
