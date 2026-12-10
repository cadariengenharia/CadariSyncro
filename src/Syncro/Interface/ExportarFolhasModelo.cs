using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Syncro.Nucleo;
using Syncro.Nucleo.Exportacao;
using Syncro.Revit;

namespace Syncro.Interface
{
    /// <summary>Uma linha da lista de folhas.</summary>
    public sealed class ItemFolha : ModeloNotificavel
    {
        private bool _marcada;
        private string _nomeArquivo;

        /// <summary>Cria a linha a partir dos dados lidos do modelo.</summary>
        public ItemFolha(DadosFolha dados) { Dados = dados; }

        /// <summary>Dados da folha.</summary>
        public DadosFolha Dados { get; }

        /// <summary>Projeto de origem.</summary>
        public string Projeto => Dados.Projeto;

        /// <summary>Número da folha.</summary>
        public string Numero => Dados.Numero;

        /// <summary>Nome da folha.</summary>
        public string Nome => Dados.Nome;

        /// <summary>Revisão atual.</summary>
        public string Revisao => Dados.Revisao;

        /// <summary>Marcada para exportar.</summary>
        public bool Marcada { get => _marcada; set => Definir(ref _marcada, value); }

        /// <summary>Nome de arquivo resultante do padrão.</summary>
        public string NomeArquivo { get => _nomeArquivo; set => Definir(ref _nomeArquivo, value); }
    }

    /// <summary>Um projeto aberto na lista "Projetos abertos".</summary>
    public sealed class ItemProjeto : ModeloNotificavel
    {
        private bool _incluido;

        /// <summary>Chave do documento.</summary>
        public string Chave { get; set; }

        /// <summary>Nome do arquivo.</summary>
        public string Nome { get; set; }

        /// <summary>Texto da caixa: nome + quantidade de folhas.</summary>
        public string Texto { get; set; }

        /// <summary>Entra na exportação.</summary>
        public bool Incluido { get => _incluido; set => Definir(ref _incluido, value); }
    }

    /// <summary>Estado da tela Exportar folhas. Não chama a API do Revit.</summary>
    public sealed class ExportarFolhasModelo : ModeloNotificavel
    {
        /// <summary>Texto do conjunto que representa "todas as folhas".</summary>
        public const string TodasAsFolhas = "(todas as folhas)";

        /// <summary>Texto da configuração DWG padrão do Revit.</summary>
        public const string DwgPadrao = "(padrão do Revit)";

        private readonly IDictionary<string, HashSet<string>> _conjuntos;
        private string _filtro = "";
        private string _conjunto = TodasAsFolhas;
        private string _padrao;
        private string _pasta;

        /// <summary>Monta o estado inicial.</summary>
        /// <param name="projetos">Projetos abertos (o ativo primeiro).</param>
        /// <param name="folhas">Folhas de todos os projetos.</param>
        /// <param name="conjuntos">Conjuntos de folhas (nome -> chaves).</param>
        /// <param name="configuracoesDwg">Configurações DWG disponíveis.</param>
        /// <param name="padraoNome">Último padrão usado.</param>
        /// <param name="pasta">Pasta inicial.</param>
        public ExportarFolhasModelo(IList<ProjetoAberto> projetos, IList<DadosFolha> folhas,
            IDictionary<string, HashSet<string>> conjuntos, IList<string> configuracoesDwg, string padraoNome, string pasta)
        {
            _conjuntos = conjuntos;
            Projetos = projetos.Select(p => new ItemProjeto
            {
                Chave = p.Chave,
                Nome = p.Nome,
                Texto = $"{p.Nome}{(p.Ativo ? " (ativo)" : "")} · {folhas.Count(f => f.Documento == p.Chave)} folhas",
                Incluido = p.Ativo,
            }).ToList();
            if (!Projetos.Any(p => p.Incluido) && Projetos.Count > 0) Projetos[0].Incluido = true;
            foreach (var p in Projetos)
                p.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(ItemProjeto.Incluido)) AplicarFiltro(); };

            Todas = folhas.Select(f => new ItemFolha(f)).ToList();
            foreach (var item in Todas)
                item.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(ItemFolha.Marcada)) Avisar(nameof(Resumo)); };

            Conjuntos = new[] { TodasAsFolhas }.Concat(conjuntos.Keys).ToList();
            ConfiguracoesDwg = new[] { DwgPadrao }.Concat(configuracoesDwg).ToList();
            ConfiguracaoDwg = DwgPadrao;

            Campos = ColetorFolhas.CamposFixos
                .Concat(folhas.SelectMany(f => f.Campos.Keys))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => Array.IndexOf(ColetorFolhas.CamposFixos, c) is var i && i >= 0 ? i : int.MaxValue)
                .ThenBy(c => c, StringComparer.CurrentCulture)
                .ToList();

            _padrao = string.IsNullOrWhiteSpace(padraoNome) ? "{Numero da folha} - {Nome da folha}" : padraoNome;
            _pasta = pasta;
            NomePdfCombinado = projetos.FirstOrDefault()?.Nome ?? "";
            AtualizarNomes();
            AplicarFiltro();
        }

        /// <summary>Projetos abertos.</summary>
        public IList<ItemProjeto> Projetos { get; }

        /// <summary>Mais de um projeto aberto: mostra a lista de projetos e a coluna Projeto.</summary>
        public bool VariosProjetos => Projetos.Count > 1;

        /// <summary>Texto do aviso de vários projetos.</summary>
        public string AvisoProjetos =>
            $"Há {Projetos.Count} projetos abertos. Marque os que entram nesta exportação.";

        /// <summary>Todas as folhas de todos os projetos.</summary>
        public IList<ItemFolha> Todas { get; }

        /// <summary>Folhas visíveis depois do filtro, do conjunto e dos projetos incluídos.</summary>
        public ObservableCollection<ItemFolha> Visiveis { get; } = new ObservableCollection<ItemFolha>();

        /// <summary>Conjuntos de folhas.</summary>
        public IList<string> Conjuntos { get; }

        /// <summary>Campos disponíveis para o padrão de nome.</summary>
        public IList<string> Campos { get; }

        /// <summary>Configurações DWG.</summary>
        public IList<string> ConfiguracoesDwg { get; }

        /// <summary>Texto de busca (número ou nome).</summary>
        public string Filtro { get => _filtro; set { if (Definir(ref _filtro, value ?? "")) AplicarFiltro(); } }

        /// <summary>Conjunto selecionado; ao trocar, marca as folhas do conjunto.</summary>
        public string Conjunto
        {
            get => _conjunto;
            set
            {
                if (!Definir(ref _conjunto, value)) return;
                if (value != TodasAsFolhas && _conjuntos.TryGetValue(value, out var chaves))
                    foreach (var f in Todas) f.Marcada = chaves.Contains(f.Dados.Chave);
                AplicarFiltro();
            }
        }

        /// <summary>Padrão de nome dos arquivos.</summary>
        public string Padrao { get => _padrao; set { if (Definir(ref _padrao, value)) AtualizarNomes(); } }

        /// <summary>Pasta de destino.</summary>
        public string Pasta { get => _pasta; set => Definir(ref _pasta, value); }

        /// <summary>Criar subpastas PDF e DWG.</summary>
        public bool SubpastaPorFormato { get; set; } = true;

        /// <summary>Criar uma subpasta por projeto.</summary>
        public bool SubpastaPorProjeto { get; set; } = true;

        /// <summary>Exportar PDF.</summary>
        public bool Pdf { get; set; } = true;

        /// <summary>Juntar em um único PDF (por projeto).</summary>
        public bool PdfCombinado { get; set; }

        /// <summary>Nome do PDF combinado.</summary>
        public string NomePdfCombinado { get; set; }

        /// <summary>Índice do modo de cor (0 colorido, 1 tons de cinza, 2 preto e branco).</summary>
        public int IndiceCor { get; set; }

        /// <summary>Ocultar elementos auxiliares no PDF.</summary>
        public bool OcultarAuxiliares { get; set; } = true;

        /// <summary>Exportar DWG.</summary>
        public bool Dwg { get; set; }

        /// <summary>Configuração DWG escolhida.</summary>
        public string ConfiguracaoDwg { get; set; }

        /// <summary>DWG com vistas mescladas.</summary>
        public bool DwgMesclado { get; set; } = true;

        /// <summary>Folhas marcadas em projetos incluídos.</summary>
        public IList<ItemFolha> Selecionadas
        {
            get
            {
                var incluidos = new HashSet<string>(Projetos.Where(p => p.Incluido).Select(p => p.Chave));
                return Todas.Where(f => f.Marcada && incluidos.Contains(f.Dados.Documento)).ToList();
            }
        }

        /// <summary>Texto do rodapé.</summary>
        public string Resumo
        {
            get
            {
                var sel = Selecionadas;
                var projetos = sel.Select(f => f.Dados.Documento).Distinct().Count();
                return $"{sel.Count} folha(s) marcada(s)" + (projetos > 1 ? $" em {projetos} projetos" : "");
            }
        }

        /// <summary>Configurações atuais, para salvar como perfil (as folhas marcadas não entram).</summary>
        public Dictionary<string, string> ParaPerfil()
        {
            string B(bool v) => v ? "1" : "0";
            return new Dictionary<string, string>
            {
                ["Padrao"] = Padrao ?? "",
                ["Pasta"] = Pasta ?? "",
                ["SubpastaPorFormato"] = B(SubpastaPorFormato),
                ["SubpastaPorProjeto"] = B(SubpastaPorProjeto),
                ["Pdf"] = B(Pdf),
                ["PdfCombinado"] = B(PdfCombinado),
                ["NomePdfCombinado"] = NomePdfCombinado ?? "",
                ["Cor"] = IndiceCor.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["OcultarAuxiliares"] = B(OcultarAuxiliares),
                ["Dwg"] = B(Dwg),
                ["ConfiguracaoDwg"] = ConfiguracaoDwg ?? "",
                ["DwgMesclado"] = B(DwgMesclado),
                ["OrdenarPor"] = OrdenarPor ?? "",
                ["AgruparPor"] = AgruparPor ?? "",
            };
        }

        /// <summary>Aplica um perfil salvo. Campos ausentes mantêm o valor atual.</summary>
        public void AplicarPerfil(Nucleo.Configuracao.Perfil p)
        {
            Padrao = p.Texto("Padrao", Padrao);
            var pasta = p.Texto("Pasta", "");
            if (pasta.Length > 0) Pasta = pasta;
            SubpastaPorFormato = p.Sim("SubpastaPorFormato", SubpastaPorFormato);
            SubpastaPorProjeto = p.Sim("SubpastaPorProjeto", SubpastaPorProjeto);
            Pdf = p.Sim("Pdf", Pdf);
            PdfCombinado = p.Sim("PdfCombinado", PdfCombinado);
            var combinado = p.Texto("NomePdfCombinado", "");
            if (combinado.Length > 0) NomePdfCombinado = combinado;
            IndiceCor = p.Inteiro("Cor", IndiceCor);
            OcultarAuxiliares = p.Sim("OcultarAuxiliares", OcultarAuxiliares);
            Dwg = p.Sim("Dwg", Dwg);
            var dwg = p.Texto("ConfiguracaoDwg", "");
            ConfiguracaoDwg = ConfiguracoesDwg.Contains(dwg) ? dwg : DwgPadrao;
            DwgMesclado = p.Sim("DwgMesclado", DwgMesclado);
            var ordenar = p.Texto("OrdenarPor", "");
            if (OpcoesOrdenar.Contains(ordenar)) OrdenarPor = ordenar;
            var agrupar = p.Texto("AgruparPor", "");
            AgruparPor = OpcoesAgrupar.Contains(agrupar) ? agrupar : SemAgrupar;
        }

        /// <summary>Marca ou desmarca as folhas visíveis.</summary>
        public void MarcarVisiveis(bool marcar)
        {
            foreach (var f in Visiveis) f.Marcada = marcar;
        }

        /// <summary>Insere um campo no fim do padrão de nome.</summary>
        public void InserirCampo(string campo)
        {
            if (string.IsNullOrEmpty(campo)) return;
            Padrao = (Padrao ?? "") + "{" + campo + "}";
        }

        /// <summary>Confere se dá para exportar; devolve a mensagem do problema ou nulo.</summary>
        public string Validar()
        {
            if (!Projetos.Any(p => p.Incluido)) return "Marque ao menos um projeto.";
            if (Selecionadas.Count == 0) return "Marque ao menos uma folha.";
            if (!Pdf && !Dwg) return "Escolha PDF, DWG ou os dois.";
            if (string.IsNullOrWhiteSpace(Pasta)) return "Escolha a pasta de destino.";
            return null;
        }

        /// <summary>Converte o estado da tela nas opções do exportador.</summary>
        public OpcoesExportacao ParaOpcoes()
        {
            var opcoes = new OpcoesExportacao
            {
                Pasta = Nucleo.Exportacao.VariaveisExportacao.ResolverPasta(Pasta, DateTime.Now, Environment.UserName),
                AgruparPor = AgruparPor == SemAgrupar ? null : AgruparPor,
                SubpastaPorFormato = SubpastaPorFormato,
                SubpastaPorProjeto = SubpastaPorProjeto && Selecionadas.Select(f => f.Dados.Documento).Distinct().Count() > 1,
                Pdf = Pdf,
                PdfCombinado = PdfCombinado,
                NomePdfCombinado = PadraoNome.LimparNomeArquivo(NomePdfCombinado),
                Cor = (CorPdf)Math.Max(0, Math.Min(2, IndiceCor)),
                OcultarElementosAuxiliares = OcultarAuxiliares,
                Dwg = Dwg,
                ConfiguracaoDwg = ConfiguracaoDwg == DwgPadrao ? null : ConfiguracaoDwg,
                DwgMesclado = DwgMesclado,
            };

            // Ordem escolhida (vale para a fila e para as páginas do PDF combinado).
            var ordenadas = OrdenarPor == OrdemDaLista ? Selecionadas
                : Nucleo.Exportacao.VariaveisExportacao.Ordenar(Selecionadas, f => Campo(f, OrdenarPor));

            // Nomes únicos dentro de cada pasta de destino (por projeto quando há subpasta).
            foreach (var grupo in ordenadas.GroupBy(f => opcoes.SubpastaPorProjeto ? f.Dados.Documento : ""))
            {
                var lista = grupo.ToList();
                var nomes = PadraoNome.TornarUnicos(lista.Select(f => f.NomeArquivo));
                for (var i = 0; i < lista.Count; i++)
                    opcoes.Folhas.Add(new FolhaParaExportar
                    {
                        Documento = lista[i].Dados.Documento,
                        Projeto = lista[i].Projeto,
                        Id = lista[i].Dados.Id,
                        Numero = lista[i].Numero,
                        NomeArquivo = nomes[i],
                        Grupo = opcoes.AgruparPor == null ? "" : PadraoNome.LimparNomeArquivo(Campo(lista[i], opcoes.AgruparPor)).Replace("sem_nome", ""),
                    });
            }
            return opcoes;
        }

        private static string Campo(ItemFolha f, string campo) =>
            f.Dados.Campos.TryGetValue(campo, out var v) ? v ?? "" : "";

        /// <summary>Texto da opção "sem agrupamento".</summary>
        public const string SemAgrupar = "(um PDF por projeto)";

        /// <summary>Texto da opção "ordem da lista".</summary>
        public const string OrdemDaLista = "(ordem da lista)";

        /// <summary>Opções de ordenação: ordem da lista + campos.</summary>
        public IList<string> OpcoesOrdenar => new[] { OrdemDaLista }.Concat(Campos).ToList();

        /// <summary>Opções de agrupamento do PDF combinado: um por projeto + campos.</summary>
        public IList<string> OpcoesAgrupar => new[] { SemAgrupar }.Concat(Campos).ToList();

        /// <summary>Campo usado para ordenar a exportação.</summary>
        public string OrdenarPor { get; set; } = "Numero da folha";

        /// <summary>Campo que separa o PDF combinado em vários.</summary>
        public string AgruparPor { get; set; } = SemAgrupar;

        private void AtualizarNomes()
        {
            foreach (var f in Todas) f.NomeArquivo = PadraoNome.Aplicar(_padrao, f.Dados.Campos);
        }

        private void AplicarFiltro()
        {
            HashSet<string> chaves = null;
            if (_conjunto != TodasAsFolhas) _conjuntos.TryGetValue(_conjunto, out chaves);
            var incluidos = new HashSet<string>(Projetos.Where(p => p.Incluido).Select(p => p.Chave));

            Visiveis.Clear();
            foreach (var f in Todas)
            {
                if (!incluidos.Contains(f.Dados.Documento)) continue;
                if (chaves != null && !chaves.Contains(f.Dados.Chave)) continue;
                if (_filtro.Length > 0
                    && (f.Numero ?? "").IndexOf(_filtro, StringComparison.CurrentCultureIgnoreCase) < 0
                    && (f.Nome ?? "").IndexOf(_filtro, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                Visiveis.Add(f);
            }
            Avisar(nameof(Resumo));
        }
    }
}
