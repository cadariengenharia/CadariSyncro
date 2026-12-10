using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.UI;
using Syncro.Nucleo.Configuracao;
using Syncro.Nucleo.Rotinas;

namespace Syncro.Infra.Rotinas
{
    /// <summary>
    /// Adiciona, renomeia, troca o ícone e remove rotinas próprias (aba Personalização, decisão 0007).
    /// Grava a lista em rotinas-proprias.json e atualiza o botão na hora. Problemas esperados viram
    /// <see cref="System.InvalidOperationException"/> com a mensagem para a pessoa.
    /// </summary>
    public static class GestaoProprias
    {
        /// <summary>Extensões aceitas para o ícone.</summary>
        public static readonly string[] ExtensoesIcone = { ".png", ".jpg", ".jpeg", ".bmp", ".ico" };

        /// <summary>Nome sugerido a partir do arquivo: sem extensão, sem "_script" e sem tudo em maiúsculas.</summary>
        public static string NomeSugerido(string arquivo)
        {
            var nome = Path.GetFileNameWithoutExtension(arquivo ?? "").Trim();
            foreach (var sufixo in new[] { "_script", ".script", " script" })
                if (nome.EndsWith(sufixo, StringComparison.OrdinalIgnoreCase)) nome = nome.Substring(0, nome.Length - sufixo.Length).Trim();
            if (nome.Length > 1 && !nome.Any(char.IsLower))
                nome = nome.Substring(0, 1) + nome.Substring(1).ToLowerInvariant();
            return nome.Length == 0 ? "Rotina" : nome;
        }

        /// <summary>Rotina da equipe que usa o mesmo arquivo (nula se nenhuma).</summary>
        public static RotinaDynamo DaEquipeComArquivo(string arquivo) =>
            RegistroRotinas.Equipe.FirstOrDefault(r => MesmoArquivo(r.CaminhoArquivo, arquivo));

        /// <summary>Adiciona a rotina e põe o botão na aba Personalização.</summary>
        public static RotinaDynamo Adicionar(UIApplication app, string arquivo, string nome, string icone)
        {
            if (string.IsNullOrWhiteSpace(arquivo) || !File.Exists(arquivo)) throw new InvalidOperationException("Arquivo .dyn não encontrado.");
            if (!arquivo.EndsWith(".dyn", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Escolha um arquivo .dyn.");
            var daEquipe = DaEquipeComArquivo(arquivo);
            if (daEquipe != null) throw new InvalidOperationException($"Esta rotina já é padrão da equipe: botão \"{daEquipe.Nome}\" na aba {daEquipe.Aba}.");
            var repetida = RegistroRotinas.Proprias.FirstOrDefault(r => MesmoArquivo(r.CaminhoArquivo, arquivo));
            if (repetida != null) throw new InvalidOperationException($"Esta rotina já está na Personalização, com o nome \"{repetida.Nome}\".");
            nome = Limpar(nome) ?? NomeSugerido(arquivo);

            var rotina = new RotinaDynamo
            {
                Id = CatalogoRotinas.NovoIdProprio(nome, RegistroRotinas.Proprias.Select(r => r.Id)),
                Nome = nome,
                Arquivo = arquivo,
                CaminhoArquivo = arquivo,
                Painel = AbasSyncro.Personalizacao,
                Propria = true,
            };
            if (!string.IsNullOrWhiteSpace(icone)) GravarIcone(rotina, icone);

            RegistroRotinas.Proprias.Add(rotina);
            RegistroRotinas.SalvarProprias();
            if (!MontadorAba.AdicionarPropria(app, rotina))
                throw new InvalidOperationException("A rotina foi salva, mas o botão só aparece ao reabrir o Revit (todos os botões de rotina desta sessão estão em uso).");
            return rotina;
        }

        /// <summary>Troca o texto do botão.</summary>
        public static void Renomear(string id, string nome)
        {
            var r = Exigir(id);
            nome = Limpar(nome) ?? throw new InvalidOperationException("Digite um nome.");
            r.Nome = nome;
            RegistroRotinas.SalvarProprias();
            MontadorAba.AtualizarBotao(r);
        }

        /// <summary>Troca o ícone (nulo ou vazio: volta ao padrão).</summary>
        public static void TrocarIcone(string id, string icone)
        {
            var r = Exigir(id);
            var anterior = r.CaminhoIcone;
            if (string.IsNullOrWhiteSpace(icone))
            {
                r.Icone = r.CaminhoIcone = null;
            }
            else GravarIcone(r, icone);
            if (anterior != null && !string.Equals(anterior, r.CaminhoIcone, StringComparison.OrdinalIgnoreCase)) ApagarIcone(anterior);
            RegistroRotinas.SalvarProprias();
            MontadorAba.AtualizarBotao(r);
        }

        /// <summary>Tira a rotina da Personalização (o .dyn não é apagado).</summary>
        public static void Remover(string id)
        {
            var r = Exigir(id);
            RegistroRotinas.Proprias.Remove(r);
            RegistroRotinas.SalvarProprias();
            if (r.CaminhoIcone != null) ApagarIcone(r.CaminhoIcone);
            MontadorAba.EsconderBotao(id);
        }

        // ------------------------------------------------------------------ apoio

        private static RotinaDynamo Exigir(string id) =>
            RegistroRotinas.Propria(id) ?? throw new InvalidOperationException("Rotina não encontrada (já foi removida?).");

        /// <summary>Copia a imagem para a pasta do Syncro (o original pode sumir ou mudar sem afetar o botão).</summary>
        private static void GravarIcone(RotinaDynamo r, string origem)
        {
            if (!File.Exists(origem)) throw new InvalidOperationException("Imagem não encontrada.");
            var ext = Path.GetExtension(origem).ToLowerInvariant();
            if (!ExtensoesIcone.Contains(ext)) throw new InvalidOperationException("Use uma imagem PNG, JPG, BMP ou ICO.");
            if (Icones.CarregarArquivo(origem, 32) == null) throw new InvalidOperationException("Não foi possível abrir a imagem.");
            Directory.CreateDirectory(ConfiguracaoSyncro.PastaIconesProprios);
            // Nome novo a cada troca: o Revit pode ainda estar mostrando a imagem anterior.
            var destino = Path.Combine(ConfiguracaoSyncro.PastaIconesProprios, $"{r.Id}-{DateTime.Now:yyyyMMddHHmmss}{ext}");
            File.Copy(origem, destino, true);
            r.Icone = r.CaminhoIcone = destino;
        }

        private static void ApagarIcone(string caminho)
        {
            try
            {
                if (caminho.StartsWith(ConfiguracaoSyncro.PastaIconesProprios, StringComparison.OrdinalIgnoreCase) && File.Exists(caminho))
                    File.Delete(caminho);
            }
            catch { /* sobra de ícone não atrapalha */ }
        }

        private static string Limpar(string nome)
        {
            var n = string.Join(" ", (nome ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
            if (n.Length > 60) n = n.Substring(0, 60).Trim();
            return n.Length == 0 ? null : n;
        }

        private static bool MesmoArquivo(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        }

        /// <summary>Resumo de uma rotina para as janelas HTML.</summary>
        public static Dictionary<string, object> Resumo(RotinaDynamo r) => new Dictionary<string, object>
        {
            ["id"] = r.Id,
            ["nome"] = r.Nome,
            ["arquivo"] = r.CaminhoArquivo,
            ["existe"] = r.CaminhoArquivo != null && File.Exists(r.CaminhoArquivo),
            ["icone"] = Icones.DataUri(r.CaminhoIcone),
            ["usaPadrao"] = string.IsNullOrEmpty(r.CaminhoIcone),
            ["oculta"] = !FaixaVersoes.Contem(r.VersoesRevit, Contexto.VersaoRevit),
        };
    }
}
