using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Syncro.Revit
{
    /// <summary>Um projeto aberto no Revit.</summary>
    public sealed class ProjetoAberto
    {
        /// <summary>Chave única (caminho do arquivo ou título).</summary>
        public string Chave { get; set; }

        /// <summary>Nome do arquivo, sem extensão.</summary>
        public string Nome { get; set; }

        /// <summary>É o projeto ativo.</summary>
        public bool Ativo { get; set; }

        /// <summary>Documento do Revit.</summary>
        public Document Documento { get; set; }
    }

    /// <summary>Dados de uma folha lidos do modelo, já sem tipos do Revit.</summary>
    public sealed class DadosFolha
    {
        /// <summary>Chave do projeto de origem.</summary>
        public string Documento { get; set; }

        /// <summary>Nome do projeto de origem.</summary>
        public string Projeto { get; set; }

        /// <summary>Id do ViewSheet.</summary>
        public long Id { get; set; }

        /// <summary>Número da folha.</summary>
        public string Numero { get; set; }

        /// <summary>Nome da folha.</summary>
        public string Nome { get; set; }

        /// <summary>Revisão atual.</summary>
        public string Revisao { get; set; }

        /// <summary>Valores disponíveis para o padrão de nome (campo -> valor).</summary>
        public Dictionary<string, string> Campos { get; set; }

        /// <summary>Chave única entre projetos: documento|id.</summary>
        public string Chave => Documento + "|" + Id;
    }

    /// <summary>Lê projetos abertos, folhas, conjuntos de folhas e configurações de exportação.</summary>
    public static class ColetorFolhas
    {
        /// <summary>Campos fixos oferecidos no padrão de nome, além dos parâmetros da folha.</summary>
        public static readonly string[] CamposFixos =
        {
            "Numero da folha", "Nome da folha", "Revisao", "Data da revisao",
            "Projeto", "Nome do projeto", "Numero do projeto", "Cliente",
            "Data", "Hora", "Usuario",
        };

        /// <summary>Projetos abertos (sem famílias e sem vínculos), o ativo primeiro.</summary>
        public static IList<ProjetoAberto> ProjetosAbertos(UIApplication app)
        {
            var ativo = app.ActiveUIDocument?.Document;
            var lista = new List<ProjetoAberto>();
            foreach (Document d in app.Application.Documents)
            {
                if (d.IsFamilyDocument || d.IsLinked) continue;
                lista.Add(new ProjetoAberto
                {
                    Chave = string.IsNullOrEmpty(d.PathName) ? d.Title : d.PathName,
                    Nome = string.IsNullOrEmpty(d.PathName) ? d.Title : Path.GetFileNameWithoutExtension(d.PathName),
                    Ativo = ativo != null && d.Equals(ativo),
                    Documento = d,
                });
            }
            return lista.OrderByDescending(p => p.Ativo).ThenBy(p => p.Nome).ToList();
        }

        /// <summary>Todas as folhas do projeto (sem marcadores de posição), ordenadas por número.</summary>
        public static IList<DadosFolha> Folhas(ProjetoAberto projeto)
        {
            var doc = projeto.Documento;
            var info = doc.ProjectInformation;
            var fixos = new Dictionary<string, string>
            {
                ["Projeto"] = projeto.Nome,
                ["Nome do projeto"] = info?.Name ?? "",
                ["Numero do projeto"] = info?.Number ?? "",
                ["Cliente"] = info?.ClientName ?? "",
            };
            foreach (var v in Syncro.Nucleo.Exportacao.VariaveisExportacao.Valores(System.DateTime.Now, System.Environment.UserName)) fixos[v.Key] = v.Value;

            return new FilteredElementCollector(doc)
                .OfClass(typeof(ViewSheet))
                .Cast<ViewSheet>()
                .Where(f => !f.IsPlaceholder && !f.IsTemplate)
                .Select(f => Ler(f, projeto, fixos))
                .OrderBy(f => f.Numero, Comparer<string>.Create(Syncro.Nucleo.OrdemNatural.Comparar))
                .ToList();
        }

        /// <summary>Conjuntos de folhas do projeto (nome -> chaves das folhas).</summary>
        public static IDictionary<string, HashSet<string>> ConjuntosDeFolhas(ProjetoAberto projeto)
        {
            var saida = new SortedDictionary<string, HashSet<string>>();
            foreach (var conjunto in new FilteredElementCollector(projeto.Documento).OfClass(typeof(ViewSheetSet)).Cast<ViewSheetSet>())
            {
                var chaves = new HashSet<string>();
                foreach (View v in conjunto.Views)
                    if (v is ViewSheet) chaves.Add(projeto.Chave + "|" + IdsRevit.Valor(v.Id));
                saida[conjunto.Name] = chaves;
            }
            return saida;
        }

        /// <summary>Nomes das configurações de exportação DWG salvas no projeto.</summary>
        public static IList<string> ConfiguracoesDwg(Document doc)
        {
            return BaseExportOptions.GetPredefinedSetupNames(doc)?.OrderBy(n => n).ToList() ?? new List<string>();
        }

        private static DadosFolha Ler(ViewSheet folha, ProjetoAberto projeto, Dictionary<string, string> fixos)
        {
            var campos = new Dictionary<string, string>(fixos, System.StringComparer.OrdinalIgnoreCase);

            // Parâmetros da folha pelo nome exato do modelo (ex.: CA_Disciplina).
            foreach (Parameter p in folha.Parameters)
            {
                var nome = p.Definition?.Name;
                if (string.IsNullOrEmpty(nome) || campos.ContainsKey(nome)) continue;
                campos[nome] = LeitorParametros.Texto(p);
            }

            var revisao = LeitorParametros.Texto(folha.get_Parameter(BuiltInParameter.SHEET_CURRENT_REVISION));
            campos["Numero da folha"] = folha.SheetNumber;
            campos["Nome da folha"] = folha.Name;
            campos["Revisao"] = revisao;
            campos["Data da revisao"] = LeitorParametros.Texto(folha.get_Parameter(BuiltInParameter.SHEET_CURRENT_REVISION_DATE));

            return new DadosFolha
            {
                Documento = projeto.Chave,
                Projeto = projeto.Nome,
                Id = IdsRevit.Valor(folha.Id),
                Numero = folha.SheetNumber,
                Nome = folha.Name,
                Revisao = revisao,
                Campos = campos,
            };
        }
    }
}
