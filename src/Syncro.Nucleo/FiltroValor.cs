using System;

namespace Syncro.Nucleo
{
    /// <summary>Como comparar o valor atual de um parâmetro.</summary>
    public enum ModoFiltro
    {
        /// <summary>Sem filtro.</summary>
        Todos,
        /// <summary>Contém o texto.</summary>
        Contem,
        /// <summary>Igual ao texto.</summary>
        Igual,
        /// <summary>Diferente do texto.</summary>
        Diferente,
        /// <summary>Começa com o texto.</summary>
        ComecaCom,
        /// <summary>Termina com o texto.</summary>
        TerminaCom,
        /// <summary>Sem valor.</summary>
        Vazio,
        /// <summary>Com algum valor.</summary>
        NaoVazio,
    }

    /// <summary>Filtro de elementos pelo valor atual de um parâmetro (Editar valores).</summary>
    public sealed class FiltroValor
    {
        /// <summary>Nomes para a tela, na ordem do enum.</summary>
        public static readonly string[] Nomes =
        {
            "Todos", "Contém", "Igual a", "Diferente de", "Começa com", "Termina com", "Vazio", "Não vazio",
        };

        /// <summary>Modo de comparação.</summary>
        public ModoFiltro Modo { get; set; }

        /// <summary>Texto procurado.</summary>
        public string Texto { get; set; } = "";

        /// <summary>Diferenciar maiúsculas.</summary>
        public bool DiferenciarMaiusculas { get; set; }

        /// <summary>O modo usa o texto.</summary>
        public bool UsaTexto => Modo != ModoFiltro.Todos && Modo != ModoFiltro.Vazio && Modo != ModoFiltro.NaoVazio;

        /// <summary>Verdadeiro se o valor passa no filtro. Espaços nas pontas são ignorados.</summary>
        public bool Aceita(string valor)
        {
            valor = (valor ?? "").Trim();
            var texto = (Texto ?? "").Trim();
            var cmp = DiferenciarMaiusculas ? StringComparison.CurrentCulture : StringComparison.CurrentCultureIgnoreCase;
            switch (Modo)
            {
                case ModoFiltro.Vazio: return valor.Length == 0;
                case ModoFiltro.NaoVazio: return valor.Length > 0;
                case ModoFiltro.Contem: return texto.Length == 0 || valor.IndexOf(texto, cmp) >= 0;
                case ModoFiltro.Igual: return string.Equals(valor, texto, cmp);
                case ModoFiltro.Diferente: return !string.Equals(valor, texto, cmp);
                case ModoFiltro.ComecaCom: return valor.StartsWith(texto, cmp);
                case ModoFiltro.TerminaCom: return valor.EndsWith(texto, cmp);
                default: return true;
            }
        }
    }
}
