using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Syncro.Infra;
using Syncro.Interface.Tema;
using Syncro.Nucleo.Json;

namespace Syncro.Interface.Html
{
    /// <summary>
    /// Janela do Syncro com o conteúdo em HTML (decisão 0005). A barra de título continua a do
    /// <see cref="JanelaSyncro"/> (tema, minimizar, fechar); o resto é uma página de <c>src/Syncro/Web</c>,
    /// mostrada pelo WebView2 (motor do Edge) e servida da própria DLL em https://syncro.cadari/.
    ///
    /// A página conversa com o C# pelo <c>Syncro.chamar("metodo", dados)</c> do <c>base/syncro.js</c>, que devolve
    /// uma Promise. Do lado C#, cada método é registrado com <see cref="Registrar"/> (sem API do Revit) ou
    /// <see cref="RegistrarNoRevit"/> (usa a API: roda na fila do Revit, como o <c>NoRevit</c>).
    /// Para mandar algo para a página sem ela pedir: <see cref="Enviar"/>.
    ///
    /// Desenvolvimento: com a variável de ambiente <c>SYNCRO_WEB</c> apontando para a pasta <c>src\Syncro\Web</c>,
    /// as páginas são lidas do disco (F5 na janela recarrega sem compilar) e o F12 abre as ferramentas do navegador.
    /// </summary>
    public abstract class JanelaHtml : JanelaSyncro
    {
        /// <summary>Endereço fictício em que as páginas da DLL são servidas.</summary>
        public const string Host = "syncro.cadari";

        private static readonly string PastaDev = Environment.GetEnvironmentVariable("SYNCRO_WEB");
        private static Task<CoreWebView2Environment> _ambiente;
        private static Dictionary<string, string> _recursos;

        private readonly string _pagina;
        private readonly WebView2 _web;
        private readonly Grid _raiz;
        private readonly Dictionary<string, Func<object, object>> _metodos = new Dictionary<string, Func<object, object>>(StringComparer.Ordinal);
        private readonly HashSet<string> _usamApi = new HashSet<string>(StringComparer.Ordinal);
        private bool _pronta;

        /// <summary>Cria a janela que mostra a página (caminho dentro de Web/, ex.: "ferramentas/preencher-hierarquia.html").</summary>
        protected JanelaHtml(string pagina)
        {
            _pagina = pagina.TrimStart('/');
            // Visível desde o início (o fundo já vem na cor do tema, sem piscar branco): escondido, o WebView2 podia
            // ficar preto até a janela mudar de tamanho.
            _web = new WebView2();
            _raiz = new Grid();
            _raiz.Children.Add(_web);
            Content = _raiz;
            AjustarFundo(GerenciadorTema.Atual);

            Registrar("fechar", _ => { Dispatcher.BeginInvoke(new Action(Close)); return null; });

            GerenciadorTema.Mudou += AoMudarTema;
            Closed += (s, e) =>
            {
                GerenciadorTema.Mudou -= AoMudarTema;
                try { _web.Dispose(); } catch { /* já liberado */ }
            };
            Loaded += async (s, e) => await IniciarAsync();
        }

        /// <summary>Registra um método que a página chama e que não usa a API do Revit (roda na hora).</summary>
        protected void Registrar(string nome, Func<object, object> metodo) => _metodos[nome] = metodo;

        /// <summary>Registra um método que usa a API do Revit (roda na fila do Revit, como o NoRevit).</summary>
        protected void RegistrarNoRevit(string nome, Func<object, object> metodo)
        {
            _metodos[nome] = metodo;
            _usamApi.Add(nome);
        }

        /// <summary>Manda um evento para a página (<c>Syncro.ao(nome, funcao)</c> no JavaScript).</summary>
        protected void Enviar(string evento, object dados)
        {
            if (!_pronta) return;
            Postar(new Dictionary<string, object> { ["tipo"] = "evento", ["nome"] = evento, ["dados"] = dados });
        }

        // ------------------------------------------------------------------ inicialização

        private async Task IniciarAsync()
        {
            try
            {
                var ambiente = await Ambiente();
                await _web.EnsureCoreWebView2Async(ambiente);
                var core = _web.CoreWebView2;

                var dev = !string.IsNullOrEmpty(PastaDev);
                core.Settings.AreDevToolsEnabled = dev;
                core.Settings.AreDefaultContextMenusEnabled = dev;
                core.Settings.AreBrowserAcceleratorKeysEnabled = dev;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsGeneralAutofillEnabled = false;
                core.Settings.IsPasswordAutosaveEnabled = false;

                core.AddWebResourceRequestedFilter($"https://{Host}/*", CoreWebView2WebResourceContext.All);
                core.WebResourceRequested += (s, e) => Servir(ambiente, e);
                core.WebMessageReceived += (s, e) => Receber(e);
                core.NavigationStarting += (s, e) =>
                {
                    if (e.Uri.StartsWith($"https://{Host}/", StringComparison.OrdinalIgnoreCase)) return;
                    e.Cancel = true;
                    AbrirFora(e.Uri);
                };
                core.NewWindowRequested += (s, e) =>
                {
                    e.Handled = true;
                    AbrirFora(e.Uri);
                };
                core.NavigationCompleted += (s, e) =>
                {
                    _pronta = true;
                    _web.Visibility = Visibility.Visible;
                    Redesenhar();
                };

                core.Navigate($"https://{Host}/{_pagina}?tema={GerenciadorTema.Atual}");
            }
            catch (WebView2RuntimeNotFoundException)
            {
                MostrarFalha("Esta janela precisa do Microsoft Edge WebView2 Runtime, que não está instalado neste computador. " +
                             "Peça ao TI para instalar o \"Microsoft Edge WebView2 Runtime\" (Evergreen) e abra a ferramenta de novo.");
            }
            catch (Exception ex)
            {
                MostrarFalha("Não foi possível abrir a janela: " + ex.Message);
            }
        }

        /// <summary>
        /// Força o WebView2 a recalcular a área de desenho. Com a barra de título própria (WindowChrome), ele às vezes
        /// fica preto até a janela mudar de tamanho; mexer 1 px na margem e voltar resolve sem a pessoa ver.
        /// </summary>
        private void Redesenhar()
        {
            _web.Margin = new Thickness(0, 0, 1, 0);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _web.Margin = new Thickness(0);
                _web.InvalidateVisual();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        /// <summary>Ambiente do WebView2, um só para todas as janelas, com os dados do navegador na pasta local do Syncro.</summary>
        private static Task<CoreWebView2Environment> Ambiente()
        {
            if (_ambiente != null) return _ambiente;

            // Revit 2022 e 2023 não trazem o WebView2Loader.dll: usa o que vai junto com o Syncro.
            try
            {
                var pasta = Path.GetDirectoryName(typeof(JanelaHtml).Assembly.Location) ?? "";
                foreach (var candidata in new[] { pasta, Path.Combine(pasta, "runtimes", "win-x64", "native") })
                {
                    if (!File.Exists(Path.Combine(candidata, "WebView2Loader.dll"))) continue;
                    CoreWebView2Environment.SetLoaderDllFolderPath(candidata);
                    break;
                }
            }
            catch
            {
                // O Revit (2024 em diante) já carregou o dele: serve igual.
            }

            var dados = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cadari", "Syncro", "WebView2");
            _ambiente = CoreWebView2Environment.CreateAsync(null, dados);
            return _ambiente;
        }

        private void MostrarFalha(string texto)
        {
            _web.Visibility = Visibility.Collapsed;
            var bloco = new TextBlock
            {
                Text = texto,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(32),
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
            };
            bloco.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
            _raiz.Children.Add(bloco);
        }

        private static void AbrirFora(string uri)
        {
            try
            {
                if (uri.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
            }
            catch { /* sem navegador padrão */ }
        }

        // ------------------------------------------------------------------ arquivos da página

        private static void Servir(CoreWebView2Environment ambiente, CoreWebView2WebResourceRequestedEventArgs e)
        {
            var caminho = Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri) ? Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/') : "";
            var bytes = LerArquivo(caminho);
            if (bytes == null)
            {
                e.Response = ambiente.CreateWebResourceResponse(null, 404, "Not Found", "");
                return;
            }
            var cabecalho = $"Content-Type: {TipoConteudo(caminho)}\r\nCache-Control: no-store";
            e.Response = ambiente.CreateWebResourceResponse(new MemoryStream(bytes), 200, "OK", cabecalho);
        }

        /// <summary>Conteúdo de um arquivo de Web/ (do disco em desenvolvimento, da DLL no uso normal).</summary>
        private static byte[] LerArquivo(string caminho)
        {
            if (caminho.Contains("..")) return null;
            if (!string.IsNullOrEmpty(PastaDev))
            {
                var local = Path.Combine(PastaDev, caminho.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(local)) return File.ReadAllBytes(local);
            }

            var assembly = typeof(JanelaHtml).Assembly;
            if (_recursos == null)
            {
                const string prefixo = "Syncro.Web.";
                _recursos = assembly.GetManifestResourceNames()
                    .Where(n => n.StartsWith(prefixo, StringComparison.Ordinal))
                    .ToDictionary(n => n.Substring(prefixo.Length).Replace('\\', '/').ToLowerInvariant(), n => n);
            }
            if (!_recursos.TryGetValue(caminho.ToLowerInvariant(), out var nome)) return null;
            using (var s = assembly.GetManifestResourceStream(nome))
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        private static string TipoConteudo(string caminho)
        {
            switch (Path.GetExtension(caminho).ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".js": return "text/javascript; charset=utf-8";
                case ".svg": return "image/svg+xml";
                case ".png": return "image/png";
                case ".json": return "application/json; charset=utf-8";
                default: return "application/octet-stream";
            }
        }

        // ------------------------------------------------------------------ mensagens

        private void Receber(CoreWebView2WebMessageReceivedEventArgs e)
        {
            object msg;
            try { msg = JsonSimples.Ler(e.WebMessageAsJson); }
            catch { return; }

            var id = JsonSimples.Campo(msg, "id");
            var metodo = JsonSimples.Texto(msg, "metodo") ?? "";
            var dados = JsonSimples.Campo(msg, "dados");

            if (!_metodos.TryGetValue(metodo, out var funcao))
            {
                Responder(id, false, null, $"Método desconhecido: {metodo}");
                return;
            }

            void Executar()
            {
                if (_usamApi.Contains(metodo))
                {
                    var problema = ProblemaDocumento();
                    if (problema != null) { Responder(id, false, null, problema); return; }
                }
                try
                {
                    object r = null;
                    if (_usamApi.Contains(metodo)) ComCarregamento("Processando", Alca, () => r = funcao(dados));
                    else r = funcao(dados);
                    Responder(id, true, r, null);
                }
                catch (Exception ex) { Responder(id, false, null, ex.Message); }
            }

            if (_usamApi.Contains(metodo) && SemTravar) ExecutorRevit.Executar(Executar);
            else Executar();
        }

        private void Responder(object id, bool ok, object dados, string erro)
        {
            var resposta = new Dictionary<string, object> { ["tipo"] = "resposta", ["id"] = id, ["ok"] = ok };
            if (ok) resposta["dados"] = dados;
            else resposta["erro"] = erro;
            Postar(resposta);
        }

        private void Postar(object mensagem)
        {
            try { _web.CoreWebView2?.PostWebMessageAsJson(JsonSimples.Escrever(mensagem)); }
            catch { /* janela fechando */ }
        }

        // ------------------------------------------------------------------ tema

        private void AoMudarTema(TemaSyncro tema)
        {
            AjustarFundo(tema);
            Enviar("tema", tema.ToString());
        }

        /// <summary>Fundo do navegador na cor do tema, para não piscar branco ao abrir.</summary>
        private void AjustarFundo(TemaSyncro tema)
        {
            var cor = (Color)Paleta.Criar(tema)["CorCanvas"];
            try { _web.DefaultBackgroundColor = System.Drawing.Color.FromArgb(cor.R, cor.G, cor.B); }
            catch { /* versão antiga do WebView2 */ }
        }
    }
}
