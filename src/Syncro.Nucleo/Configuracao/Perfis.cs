using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Syncro.Nucleo.Configuracao
{
    /// <summary>Configurações salvas de uma ferramenta, com nome (ex.: "Entrega PCI - PDF A1").</summary>
    [DataContract]
    public sealed class Perfil
    {
        /// <summary>Nome do perfil.</summary>
        [DataMember(Order = 1)] public string Nome { get; set; }

        /// <summary>Id da ferramenta (manifesto).</summary>
        [DataMember(Order = 2)] public string Ferramenta { get; set; }

        /// <summary>Quem salvou.</summary>
        [DataMember(Order = 3)] public string Autor { get; set; }

        /// <summary>Data de gravação (UTC, ISO 8601).</summary>
        [DataMember(Order = 4)] public string SalvoEm { get; set; }

        /// <summary>Valores (campo -> texto).</summary>
        [DataMember(Order = 5)] public Dictionary<string, string> Valores { get; set; } = new Dictionary<string, string>();

        /// <summary>Veio da pasta da rede (somente leitura na tela).</summary>
        [IgnoreDataMember] public bool DaRede { get; set; }

        /// <summary>Texto da lista: nome e origem.</summary>
        public override string ToString() => DaRede ? Nome + " (rede)" : Nome;

        /// <summary>Valor de texto, ou o padrão.</summary>
        public string Texto(string campo, string padrao = "") =>
            Valores != null && Valores.TryGetValue(campo, out var v) ? v : padrao;

        /// <summary>Valor booleano, ou o padrão.</summary>
        public bool Sim(string campo, bool padrao = false) =>
            Valores != null && Valores.TryGetValue(campo, out var v) ? v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) : padrao;

        /// <summary>Valor inteiro, ou o padrão.</summary>
        public int Inteiro(string campo, int padrao = 0) =>
            Valores != null && Valores.TryGetValue(campo, out var v) && int.TryParse(v, out var i) ? i : padrao;
    }

    /// <summary>
    /// Guarda perfis em JSON: um arquivo por perfil em <c>pasta local\ferramenta\nome.json</c>.
    /// A pasta da rede (opcional) é só lida: perfis da equipe aparecem na lista e podem ser copiados.
    /// </summary>
    public sealed class RepositorioPerfis
    {
        private static readonly DataContractJsonSerializerSettings Ajustes = new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true };
        private readonly string _pastaLocal;
        private readonly string _pastaRede;

        /// <summary>Cria o repositório.</summary>
        /// <param name="pastaLocal">Pasta dos perfis da pessoa.</param>
        /// <param name="pastaRede">Pasta compartilhada da equipe (pode ser nula).</param>
        public RepositorioPerfis(string pastaLocal, string pastaRede = null)
        {
            _pastaLocal = pastaLocal;
            _pastaRede = string.IsNullOrWhiteSpace(pastaRede) ? null : pastaRede;
        }

        /// <summary>Perfis da ferramenta: locais primeiro, depois os da rede com nome diferente.</summary>
        public IList<Perfil> Listar(string ferramenta)
        {
            var locais = LerPasta(Path.Combine(_pastaLocal, ferramenta), false);
            var rede = _pastaRede == null ? new List<Perfil>() : LerPasta(Path.Combine(_pastaRede, ferramenta), true);
            var nomes = new HashSet<string>(locais.Select(p => p.Nome), StringComparer.CurrentCultureIgnoreCase);
            return locais.OrderBy(p => p.Nome, StringComparer.CurrentCulture)
                .Concat(rede.Where(p => !nomes.Contains(p.Nome)).OrderBy(p => p.Nome, StringComparer.CurrentCulture))
                .ToList();
        }

        /// <summary>Salva (ou substitui) um perfil local.</summary>
        public void Salvar(Perfil perfil)
        {
            if (string.IsNullOrWhiteSpace(perfil.Nome)) throw new ArgumentException("Perfil sem nome.");
            perfil.SalvoEm = DateTime.UtcNow.ToString("o");
            var pasta = Path.Combine(_pastaLocal, perfil.Ferramenta);
            Directory.CreateDirectory(pasta);
            using (var ms = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(Perfil), Ajustes).WriteObject(ms, perfil);
                File.WriteAllText(Path.Combine(pasta, NomeArquivo(perfil.Nome)), Encoding.UTF8.GetString(ms.ToArray()), new UTF8Encoding(false));
            }
        }

        /// <summary>Exclui um perfil local (perfis da rede não são excluídos daqui).</summary>
        public bool Excluir(string ferramenta, string nome)
        {
            var caminho = Path.Combine(_pastaLocal, ferramenta, NomeArquivo(nome));
            if (!File.Exists(caminho)) return false;
            File.Delete(caminho);
            return true;
        }

        private static string NomeArquivo(string nome) => PadraoNome.LimparNomeArquivo(nome) + ".json";

        private static List<Perfil> LerPasta(string pasta, bool daRede)
        {
            var lista = new List<Perfil>();
            try
            {
                if (!Directory.Exists(pasta)) return lista;
                foreach (var arquivo in Directory.GetFiles(pasta, "*.json"))
                {
                    try
                    {
                        using (var fs = File.OpenRead(arquivo))
                        {
                            var p = (Perfil)new DataContractJsonSerializer(typeof(Perfil), Ajustes).ReadObject(fs);
                            if (p == null || string.IsNullOrWhiteSpace(p.Nome)) continue;
                            p.Valores = p.Valores ?? new Dictionary<string, string>();
                            p.DaRede = daRede;
                            lista.Add(p);
                        }
                    }
                    catch { /* arquivo ilegível: ignora */ }
                }
            }
            catch { /* pasta inacessível (rede fora do ar): sem perfis dela */ }
            return lista;
        }
    }

    /// <summary>Uma parte do padrão de nome: um campo {Parametro} ou um texto fixo (separador).</summary>
    public sealed class ParteNome
    {
        /// <summary>É campo (parâmetro) ou texto fixo.</summary>
        public bool EhCampo { get; set; }

        /// <summary>Nome do campo ou o texto.</summary>
        public string Valor { get; set; }

        /// <summary>Texto da lista: "{Campo}" ou "texto" entre aspas.</summary>
        public override string ToString() => EhCampo ? "{" + Valor + "}" : "\"" + Valor + "\"";

        /// <summary>Divide um padrão em partes. Ex.: "{A} - {B}" vira [campo A, texto " - ", campo B].</summary>
        public static List<ParteNome> Dividir(string padrao)
        {
            var partes = new List<ParteNome>();
            if (string.IsNullOrEmpty(padrao)) return partes;
            var i = 0;
            while (i < padrao.Length)
            {
                var abre = padrao.IndexOf('{', i);
                var fecha = abre >= 0 ? padrao.IndexOf('}', abre) : -1;
                if (abre < 0 || fecha < 0)
                {
                    partes.Add(new ParteNome { Valor = padrao.Substring(i) });
                    break;
                }
                if (abre > i) partes.Add(new ParteNome { Valor = padrao.Substring(i, abre - i) });
                partes.Add(new ParteNome { EhCampo = true, Valor = padrao.Substring(abre + 1, fecha - abre - 1).Trim() });
                i = fecha + 1;
            }
            return partes;
        }

        /// <summary>Junta as partes de volta num padrão.</summary>
        public static string Juntar(IEnumerable<ParteNome> partes) =>
            string.Concat(partes.Select(p => p.EhCampo ? "{" + p.Valor + "}" : p.Valor));
    }
}
