using System;
using System.Text.RegularExpressions;

namespace Syncro.Nucleo
{
    /// <summary>Comparação "natural" de textos: números dentro do texto são comparados pelo valor (A-2 antes de A-10).</summary>
    public static class OrdemNatural
    {
        private static readonly Regex Partes = new Regex(@"\d+|\D+");

        /// <summary>Compara dois textos em ordem natural, sem diferenciar maiúsculas.</summary>
        public static int Comparar(string x, string y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x == null) return -1;
            if (y == null) return 1;

            var a = Partes.Matches(x);
            var b = Partes.Matches(y);
            for (var i = 0; i < Math.Min(a.Count, b.Count); i++)
            {
                var pa = a[i].Value;
                var pb = b[i].Value;
                int c;
                if (char.IsDigit(pa[0]) && char.IsDigit(pb[0]))
                {
                    var na = pa.TrimStart('0');
                    var nb = pb.TrimStart('0');
                    c = na.Length != nb.Length ? na.Length.CompareTo(nb.Length) : string.CompareOrdinal(na, nb);
                }
                else
                {
                    c = string.Compare(pa, pb, StringComparison.CurrentCultureIgnoreCase);
                }
                if (c != 0) return c;
            }
            return a.Count.CompareTo(b.Count);
        }
    }
}
