using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Syncro.Infra
{
    /// <summary>
    /// Lê os ícones embutidos na DLL (pasta Recursos/Icones). Arquivos seguem o padrão
    /// <c>nome_32.png</c> e <c>nome_16.png</c>. Ícone ausente cai no símbolo do Syncro.
    /// </summary>
    public static class Icones
    {
        /// <summary>Ícone padrão (símbolo do Syncro).</summary>
        public const string Padrao = "syncro";

        /// <summary>Carrega o ícone no tamanho pedido (16 ou 32).</summary>
        public static ImageSource Carregar(string nome, int tamanho)
        {
            return Ler($"{nome ?? Padrao}_{tamanho}.png") ?? Ler($"{Padrao}_{tamanho}.png");
        }

        /// <summary>Ícone padrão das rotinas Dynamo.</summary>
        public const string Rotina = "rotina";

        /// <summary>
        /// Carrega um .png do disco reduzido para o tamanho pedido (ícones das rotinas). Nulo se não existir ou não abrir.
        /// Lê para a memória: o arquivo não fica preso.
        /// </summary>
        public static ImageSource CarregarArquivo(string caminho, int tamanho)
        {
            if (string.IsNullOrWhiteSpace(caminho)) return null;
            try
            {
                if (!File.Exists(caminho)) return null;
                var imagem = new BitmapImage();
                imagem.BeginInit();
                imagem.CacheOption = BitmapCacheOption.OnLoad;
                imagem.StreamSource = new MemoryStream(File.ReadAllBytes(caminho));
                imagem.DecodePixelWidth = tamanho;
                imagem.DecodePixelHeight = tamanho;
                imagem.EndInit();
                imagem.Freeze();
                return imagem;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Imagem como data URI para as janelas HTML: o arquivo, se houver; senão o ícone padrão das rotinas (32 px).
        /// </summary>
        public static string DataUri(string caminhoArquivo)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(caminhoArquivo) && File.Exists(caminhoArquivo))
                {
                    var ext = Path.GetExtension(caminhoArquivo).ToLowerInvariant().TrimStart('.');
                    var tipo = ext == "jpg" || ext == "jpeg" ? "jpeg" : ext == "ico" ? "x-icon" : ext;
                    return $"data:image/{tipo};base64," + System.Convert.ToBase64String(File.ReadAllBytes(caminhoArquivo));
                }
            }
            catch { /* cai no padrão */ }
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream($"Syncro.Icones.{Rotina}_32.png") ?? asm.GetManifestResourceStream($"Syncro.Icones.{Padrao}_32.png"))
            using (var ms = new MemoryStream())
            {
                if (s == null) return null;
                s.CopyTo(ms);
                return "data:image/png;base64," + System.Convert.ToBase64String(ms.ToArray());
            }
        }

        /// <summary>Carrega uma imagem da marca (Recursos/Marca), ex.: assinatura_cor.</summary>
        public static ImageSource CarregarMarca(string nome) => Ler(nome + ".png", "Syncro.Marca.");

        private static ImageSource Ler(string arquivo, string prefixo = "Syncro.Icones.")
        {
            var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(prefixo + arquivo);
            if (stream == null) return null;
            using (stream)
            {
                var copia = new MemoryStream();
                stream.CopyTo(copia);
                copia.Position = 0;
                var imagem = new BitmapImage();
                imagem.BeginInit();
                imagem.CacheOption = BitmapCacheOption.OnLoad;
                imagem.StreamSource = copia;
                imagem.EndInit();
                imagem.Freeze();
                return imagem;
            }
        }
    }
}
