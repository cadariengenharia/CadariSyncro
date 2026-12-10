using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace Syncro.Revit
{
    /// <summary>Uma categoria com elementos no modelo.</summary>
    public sealed class InfoCategoria
    {
        /// <summary>Id da categoria (número).</summary>
        public long Id { get; set; }

        /// <summary>Nome da categoria (no idioma do Revit).</summary>
        public string Nome { get; set; }

        /// <summary>Quantidade de elementos.</summary>
        public int Quantidade { get; set; }
    }

    /// <summary>Um parâmetro encontrado nos elementos de uma ou mais categorias.</summary>
    public sealed class InfoParametro
    {
        /// <summary>Nome do parâmetro.</summary>
        public string Nome { get; set; }

        /// <summary>É parâmetro de tipo.</summary>
        public bool DeTipo { get; set; }

        /// <summary>Somente leitura em todos os elementos onde aparece.</summary>
        public bool SomenteLeitura { get; set; }

        /// <summary>Nome como aparece em listas e planilhas: "[Tipo] Nome" para tipo.</summary>
        public string Rotulo => DeTipo ? PrefixoTipo + Nome : Nome;

        /// <summary>Prefixo das colunas de parâmetros de tipo.</summary>
        public const string PrefixoTipo = "[Tipo] ";
    }

    /// <summary>Consultas de categorias, elementos e parâmetros usadas pelas ferramentas de dados.</summary>
    public static class Categorias
    {
        /// <summary>Categorias de modelo (e ambientes) com elementos no projeto ou na vista.</summary>
        public static IList<InfoCategoria> ComElementos(Document doc, ElementId vista = null)
        {
            return Coletor(doc, vista)
                .Where(e => e.Category != null && e.Category.CategoryType == CategoryType.Model && !(e is ElementType))
                .GroupBy(e => IdsRevit.Valor(e.Category.Id))
                .Select(g => new InfoCategoria { Id = g.Key, Nome = g.First().Category.Name, Quantidade = g.Count() })
                .OrderBy(c => c.Nome, StringComparer.CurrentCulture)
                .ToList();
        }

        /// <summary>Elementos das categorias (instâncias), no projeto ou só na vista.</summary>
        public static IList<Element> Elementos(Document doc, IEnumerable<long> categorias, ElementId vista = null)
        {
            var ids = new HashSet<long>(categorias);
            return Coletor(doc, vista)
                .Where(e => e.Category != null && ids.Contains(IdsRevit.Valor(e.Category.Id)) && !(e is ElementType))
                .ToList();
        }

        /// <summary>Parâmetros presentes nos elementos (instância e, se pedido, tipo), ordenados por nome.</summary>
        public static IList<InfoParametro> Parametros(Document doc, IEnumerable<Element> elementos, bool incluirTipo)
        {
            var instancia = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase); // nome -> todos somente leitura
            var tipo = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            var tiposVistos = new HashSet<long>();

            foreach (var e in elementos)
            {
                Acumular(e, instancia);
                if (!incluirTipo) continue;
                var tipoId = e.GetTypeId();
                if (tipoId == null || tipoId == ElementId.InvalidElementId || !tiposVistos.Add(IdsRevit.Valor(tipoId))) continue;
                var t = doc.GetElement(tipoId);
                if (t != null) Acumular(t, tipo);
            }

            return instancia.Select(kv => new InfoParametro { Nome = kv.Key, SomenteLeitura = kv.Value })
                .Concat(tipo.Select(kv => new InfoParametro { Nome = kv.Key, DeTipo = true, SomenteLeitura = kv.Value }))
                .OrderBy(p => p.DeTipo).ThenBy(p => p.Nome, StringComparer.CurrentCulture)
                .ToList();
        }

        /// <summary>Categorias que aceitam parâmetros de projeto.</summary>
        public static IList<Category> Vinculaveis(Document doc)
        {
            var lista = new List<Category>();
            foreach (Category c in doc.Settings.Categories)
                if (c.AllowsBoundParameters) lista.Add(c);
            return lista.OrderBy(c => c.Name, StringComparer.CurrentCulture).ToList();
        }

        private static void Acumular(Element e, Dictionary<string, bool> destino)
        {
            foreach (Parameter p in e.Parameters)
            {
                var nome = p.Definition?.Name;
                if (string.IsNullOrEmpty(nome)) continue;
                destino[nome] = destino.TryGetValue(nome, out var leitura) ? leitura && p.IsReadOnly : p.IsReadOnly;
            }
        }

        private static IEnumerable<Element> Coletor(Document doc, ElementId vista)
        {
            var c = vista == null ? new FilteredElementCollector(doc) : new FilteredElementCollector(doc, vista);
            return c.WhereElementIsNotElementType().ToElements();
        }
    }
}
