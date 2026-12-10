using System;
using System.Windows;
using System.Windows.Media;
using Syncro.Infra;

namespace Syncro.Interface.Tema
{
    /// <summary>
    /// Os três temas do Syncro. Os nomes internos ficam como estão porque já estão salvos no config.json
    /// de cada pessoa; o que a pessoa vê é <see cref="Paleta.Rotulo"/> (Branco, Preto, Azul).
    /// </summary>
    public enum TemaSyncro
    {
        /// <summary>Branco: fundo cinza claro, cartões brancos, azul Cadari no texto e no botão principal.</summary>
        Claro,
        /// <summary>Preto: azul quase preto do manual (seção 2.5), com os destaques em dourado.</summary>
        Escuro,
        /// <summary>Azul: fundo azul Cadari, dourado nos destaques.</summary>
        Azul,
    }

    /// <summary>
    /// Cores de cada tema, conforme o guia de identidade visual da Cadari (caminho A da seção 17.0:
    /// paleta oficial, seção 2; tema escuro, seção 2.5; componentes, seção 13). Os mesmos valores estão
    /// em <c>Web/base/syncro.css</c> para as janelas em HTML: mudou aqui, mude lá.
    /// As janelas usam sempre DynamicResource com estas chaves, nunca a cor direta.
    /// </summary>
    public static class Paleta
    {
        /// <summary>Nome do tema que a pessoa vê.</summary>
        public static string Rotulo(TemaSyncro tema) =>
            tema == TemaSyncro.Escuro ? "Preto" : tema == TemaSyncro.Azul ? "Azul" : "Branco";

        /// <summary>Cria o dicionário de cores e imagens do tema.</summary>
        public static ResourceDictionary Criar(TemaSyncro tema)
        {
            var d = new ResourceDictionary();
            switch (tema)
            {
                case TemaSyncro.Escuro:
                    Cores(d, canvas: "#060D11", surface: "#0B161C", surface2: "#08121A", ink: "#E8ECED", muted: "#9FB1B8",
                        fill: "#101F27", hover: "#13252E", line: "#1C2F39", lineSoft: "#13232B", lineStrong: "#2A4350",
                        primary: "#BCA985", primaryHover: "#AA9978", onPrimary: "#060D11",
                        accentText: "#BCA985", accentSoft: "#2A261D", focus: "#BCA985", danger: "#FF6961",
                        marca: "#FFFFFF", trilho: "#101F27");
                    break;
                case TemaSyncro.Azul:
                    Cores(d, canvas: "#10475C", surface: "#17546C", surface2: "#145066", ink: "#FFFFFF", muted: "#DCE5E9",
                        fill: "#10475C", hover: "#1D5F79", line: "#2A6680", lineSoft: "#1F5A72", lineStrong: "#3A7891",
                        primary: "#BCA985", primaryHover: "#AA9978", onPrimary: "#10475C",
                        accentText: "#FFFFFF", accentSoft: "#2A6680", focus: "#BCA985", danger: "#FFB4AE",
                        marca: "#FFFFFF", trilho: "#0E3F52");
                    break;
                default:
                    Cores(d, canvas: "#F1F2F2", surface: "#FFFFFF", surface2: "#F7F8F8", ink: "#10475C", muted: "#17546C",
                        fill: "#F1F2F2", hover: "#E8ECEE", line: "#DCE1E4", lineSoft: "#ECEFF0", lineStrong: "#C9CED2",
                        primary: "#10475C", primaryHover: "#17546C", onPrimary: "#FFFFFF",
                        accentText: "#10475C", accentSoft: "#DCE5E9", focus: "#BCA985", danger: "#B3261E",
                        marca: "#10475C", trilho: "#F1F2F2");
                    break;
            }

            d["Gold"] = Pincel("#BCA985");
            // Linhas com alteração pendente (grade do Gerenciar parâmetros): nova, alterada, a apagar.
            d["LinhaNova"] = Pincel("#40BCA985");
            d["LinhaAlterada"] = Pincel(tema == TemaSyncro.Claro ? "#2617546C" : "#3389B3C7");
            d["LinhaApagar"] = Pincel("#38E5534B");
            d["MarcaNova"] = Pincel("#BCA985");
            var escuro = tema != TemaSyncro.Claro;
            d["ImagemSimbolo"] = Icones.Carregar(escuro ? "syncro_branco" : "syncro", 32);
            d["ImagemAssinatura"] = Icones.CarregarMarca(escuro ? "assinatura_negativa" : "assinatura_cor");
            d["NomeTema"] = tema.ToString();
            return d;
        }

        /// <summary>Lê o tema salvo na configuração (padrão: Claro).</summary>
        public static TemaSyncro Ler(string texto) =>
            Enum.TryParse(texto, true, out TemaSyncro t) ? t : TemaSyncro.Claro;

        private static void Cores(ResourceDictionary d, string canvas, string surface, string surface2, string ink,
            string muted, string fill, string hover, string line, string lineSoft, string lineStrong, string primary,
            string primaryHover, string onPrimary, string accentText, string accentSoft, string focus, string danger,
            string marca, string trilho)
        {
            d["Canvas"] = Pincel(canvas);
            d["Surface"] = Pincel(surface);
            d["Surface2"] = Pincel(surface2);
            d["Ink"] = Pincel(ink);
            d["Muted"] = Pincel(muted);
            d["Fill"] = Pincel(fill);
            d["Hover"] = Pincel(hover);
            d["Line"] = Pincel(line);
            d["LineSoft"] = Pincel(lineSoft);
            d["LineStrong"] = Pincel(lineStrong);
            d["Primary"] = Pincel(primary);
            d["PrimaryHover"] = Pincel(primaryHover);
            d["OnPrimary"] = Pincel(onPrimary);
            d["AccentText"] = Pincel(accentText);
            d["AccentSoft"] = Pincel(accentSoft);
            d["Focus"] = Pincel(focus);
            d["DangerText"] = Pincel(danger);
            d["Marca"] = Pincel(marca);
            d["Trilho"] = Pincel(trilho);
            d["CorMarca"] = (Color)ColorConverter.ConvertFromString(marca);
            d["CorCanvas"] = (Color)ColorConverter.ConvertFromString(canvas);
        }

        private static SolidColorBrush Pincel(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }
}
