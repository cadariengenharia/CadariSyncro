using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Syncro.Nucleo.Planilhas;

namespace Syncro.Revit
{
    /// <summary>Uma folha existente na aba "Folhas existentes": valores atuais e editados (em espera até aplicar).</summary>
    public sealed class InfoFolhaEditavel : Interface.ModeloNotificavel
    {
        private bool _marcada;
        private string _numero;
        private string _nome;
        private string _situacao = "";

        /// <summary>Id da folha.</summary>
        public long Id { get; set; }

        /// <summary>Número atual no modelo.</summary>
        public string NumeroOriginal { get; set; }

        /// <summary>Nome atual no modelo.</summary>
        public string NomeOriginal { get; set; }

        /// <summary>É marcador de posição.</summary>
        public bool Marcador { get; set; }

        /// <summary>"Marcador" ou "Folha".</summary>
        public string TipoTexto => Marcador ? "Marcador" : "Folha";

        /// <summary>Revisões da folha (números, separados por vírgula).</summary>
        public string Revisoes { get; set; }

        /// <summary>Marcada para as ações em lote.</summary>
        public bool Marcada { get => _marcada; set => Definir(ref _marcada, value); }

        /// <summary>Número (editável).</summary>
        public string Numero { get => _numero; set { if (Definir(ref _numero, (value ?? "").Trim())) AtualizarEstado(); } }

        /// <summary>Nome (editável).</summary>
        public string Nome { get => _nome; set { if (Definir(ref _nome, value ?? "")) AtualizarEstado(); } }

        /// <summary>Parâmetros alterados pela planilha (nome -> valor), aplicados junto.</summary>
        public Dictionary<string, string> Parametros { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Aviso ou resultado da linha.</summary>
        public string Situacao { get => _situacao; set => Definir(ref _situacao, value ?? ""); }

        /// <summary>Há alteração em espera.</summary>
        public bool Mudou => Numero != NumeroOriginal || Nome != NomeOriginal || Parametros.Count > 0;

        /// <summary>Texto da coluna "Alteração".</summary>
        public string Alteracao => Mudou ? "Pendente" : "";

        /// <summary>Desfaz as edições em espera.</summary>
        public void Descartar()
        {
            Numero = NumeroOriginal;
            Nome = NomeOriginal;
            Parametros.Clear();
            Situacao = "";
            Avisar(nameof(Alteracao));
        }

        /// <summary>Avisa a tela que as alterações mudaram (após preencher Parametros).</summary>
        public void AtualizarEstado()
        {
            Avisar(nameof(Mudou));
            Avisar(nameof(Alteracao));
        }
    }

    /// <summary>Uma revisão do projeto, para as listas.</summary>
    public sealed class InfoRevisao
    {
        /// <summary>Id.</summary>
        public long Id { get; set; }

        /// <summary>Texto para a lista: sequência, número, data e descrição.</summary>
        public string Texto { get; set; }

        /// <inheritdoc />
        public override string ToString() => Texto;
    }

    /// <summary>Edição em lote de folhas existentes, marcadores de posição, revisões e ida e volta pelo Excel.</summary>
    public static class EdicaoFolhas
    {
        private static readonly string[] Fixas = { "ID", "Número", "Nome", "Tipo" };

        /// <summary>Folhas e marcadores do projeto.</summary>
        public static IList<InfoFolhaEditavel> Listar(Document doc)
        {
            return new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Where(s => !s.IsTemplate)
                .Select(s => new InfoFolhaEditavel
                {
                    Id = IdsRevit.Valor(s.Id),
                    NumeroOriginal = s.SheetNumber,
                    NomeOriginal = s.Name,
                    Numero = s.SheetNumber,
                    Nome = s.Name,
                    Marcador = s.IsPlaceholder,
                    Revisoes = string.Join(", ", s.GetAllRevisionIds().Select(id => doc.GetElement(id) as Revision)
                        .Where(r => r != null).Select(NumeroRevisao)),
                })
                .OrderBy(s => s.NumeroOriginal, Comparer<string>.Create(Nucleo.OrdemNatural.Comparar))
                .ToList();
        }

        /// <summary>Confere números vazios ou repetidos (considerando as edições). Devolve quantas linhas têm problema.</summary>
        public static int Validar(IList<InfoFolhaEditavel> folhas)
        {
            var contagem = folhas.GroupBy(f => f.Numero ?? "", StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
            var problemas = 0;
            foreach (var f in folhas)
            {
                var s = string.IsNullOrWhiteSpace(f.Numero) ? "Sem número"
                    : contagem[f.Numero] > 1 ? "Número repetido"
                    : "";
                if (s.Length > 0) { f.Situacao = s; problemas++; }
                else if (f.Situacao == "Sem número" || f.Situacao == "Número repetido") f.Situacao = "";
            }
            return problemas;
        }

        /// <summary>
        /// Grava número, nome e parâmetros das folhas alteradas. Números passam por um nome temporário,
        /// para permitir trocas (A-101 vira A-102 e vice-versa). Chamar dentro de Transaction.
        /// </summary>
        public static (int, List<string>) Aplicar(Document doc, IList<InfoFolhaEditavel> folhas)
        {
            var alteradas = folhas.Where(f => f.Mudou).ToList();
            var falhas = new List<string>();
            var mudamNumero = alteradas.Where(f => f.Numero != f.NumeroOriginal).ToList();

            // 1ª passada: números temporários, para liberar os números de destino.
            foreach (var f in mudamNumero)
            {
                try { ((ViewSheet)doc.GetElement(IdsRevit.Criar(f.Id))).SheetNumber = "syncro-tmp-" + f.Id; }
                catch (Exception ex) { falhas.Add($"{f.NumeroOriginal}: {ex.Message}"); }
            }

            var ok = 0;
            foreach (var f in alteradas)
            {
                var folha = doc.GetElement(IdsRevit.Criar(f.Id)) as ViewSheet;
                if (folha == null) continue;
                try
                {
                    if (f.Numero != f.NumeroOriginal) folha.SheetNumber = f.Numero;
                    if (f.Nome != f.NomeOriginal) folha.Name = f.Nome;
                    foreach (var p in f.Parametros)
                        if (!LeitorParametros.Gravar(folha.LookupParameter(p.Key), p.Value))
                            falhas.Add($"{f.Numero}: valor \"{p.Value}\" não aceito em {p.Key}");
                    ok++;
                }
                catch (Exception ex)
                {
                    falhas.Add($"{f.NumeroOriginal}: {ex.Message}");
                    // Se o número novo falhou, devolve o original.
                    try { if (folha.SheetNumber.StartsWith("syncro-tmp-", StringComparison.Ordinal)) folha.SheetNumber = f.NumeroOriginal; } catch { }
                }
            }
            return (ok, falhas);
        }

        /// <summary>
        /// Converte marcadores de posição em folhas reais com o carimbo escolhido: a folha nova recebe
        /// número, nome e parâmetros do marcador, e o marcador é excluído. Chamar dentro de Transaction.
        /// </summary>
        public static (int, List<string>) ConverterMarcadores(Document doc, IEnumerable<long> ids, ElementId carimbo)
        {
            var ok = 0;
            var falhas = new List<string>();
            foreach (var id in ids)
            {
                if (!(doc.GetElement(IdsRevit.Criar(id)) is ViewSheet marcador) || !marcador.IsPlaceholder) continue;
                var numero = marcador.SheetNumber;
                try
                {
                    var valores = new List<(string, Parameter)>();
                    foreach (Parameter p in marcador.Parameters)
                        if (!p.IsReadOnly && p.HasValue && p.StorageType != StorageType.ElementId) valores.Add((p.Definition.Name, p));
                    var revisoes = marcador.GetAdditionalRevisionIds();
                    var nome = marcador.Name;
                    var copia = valores.Select(v => (v.Item1, LeitorParametros.Texto(v.Item2), v.Item2.StorageType, v.Item2.StorageType == StorageType.Double ? v.Item2.AsDouble() : 0, v.Item2.StorageType == StorageType.Integer ? v.Item2.AsInteger() : 0)).ToList();

                    marcador.SheetNumber = "syncro-tmp-" + id;
                    var folha = ViewSheet.Create(doc, carimbo ?? ElementId.InvalidElementId);
                    folha.SheetNumber = numero;
                    folha.Name = nome;
                    foreach (var (nomePar, texto, tipo, d, i) in copia)
                    {
                        var alvo = folha.LookupParameter(nomePar);
                        if (alvo == null || alvo.IsReadOnly) continue;
                        var bip = (alvo.Definition as InternalDefinition)?.BuiltInParameter ?? BuiltInParameter.INVALID;
                        if (bip == BuiltInParameter.SHEET_NUMBER || bip == BuiltInParameter.SHEET_NAME) continue;
                        try
                        {
                            if (tipo == StorageType.String) alvo.Set(texto);
                            else if (tipo == StorageType.Double) alvo.Set(d);
                            else if (tipo == StorageType.Integer) alvo.Set(i);
                        }
                        catch { /* parâmetro que não aceita cópia */ }
                    }
                    if (revisoes.Count > 0) folha.SetAdditionalRevisionIds(revisoes);
                    doc.Delete(marcador.Id);
                    ok++;
                }
                catch (Exception ex)
                {
                    falhas.Add($"{numero}: {ex.Message}");
                    try { if (marcador.IsValidObject && marcador.SheetNumber.StartsWith("syncro-tmp-", StringComparison.Ordinal)) marcador.SheetNumber = numero; } catch { }
                }
            }
            return (ok, falhas);
        }

        // ------------------------------------------------------------------ revisões

        /// <summary>Revisões do projeto, na ordem de sequência.</summary>
        public static IList<InfoRevisao> Revisoes(Document doc) =>
            Revision.GetAllRevisionIds(doc).Select(id => doc.GetElement(id) as Revision).Where(r => r != null)
                .Select(r => new InfoRevisao
                {
                    Id = IdsRevit.Valor(r.Id),
                    Texto = $"Seq. {r.SequenceNumber} · {NumeroRevisao(r)} · {r.RevisionDate} · {r.Description}" + (r.Issued ? " (emitida)" : ""),
                })
                .ToList();

        /// <summary>Cria uma revisão. Chamar dentro de Transaction.</summary>
        public static Revision CriarRevisao(Document doc, string descricao, string data, string emitidaPara, string emitidaPor)
        {
            var r = Revision.Create(doc);
            r.Description = descricao ?? "";
            r.RevisionDate = data ?? "";
            if (!string.IsNullOrWhiteSpace(emitidaPara)) r.IssuedTo = emitidaPara;
            if (!string.IsNullOrWhiteSpace(emitidaPor)) r.IssuedBy = emitidaPor;
            return r;
        }

        /// <summary>Acrescenta ou retira uma revisão das folhas. Chamar dentro de Transaction.</summary>
        public static (int, List<string>) AtribuirRevisao(Document doc, IEnumerable<long> folhas, long revisao, bool adicionar)
        {
            var revId = IdsRevit.Criar(revisao);
            var ok = 0;
            var falhas = new List<string>();
            foreach (var id in folhas)
            {
                if (!(doc.GetElement(IdsRevit.Criar(id)) is ViewSheet folha)) continue;
                try
                {
                    var lista = folha.GetAdditionalRevisionIds().ToList();
                    var tem = lista.Contains(revId);
                    if (adicionar && !tem) lista.Add(revId);
                    else if (!adicionar && tem) lista.Remove(revId);
                    else continue;
                    folha.SetAdditionalRevisionIds(lista);
                    ok++;
                }
                catch (Exception ex) { falhas.Add($"{folha.SheetNumber}: {ex.Message}"); }
            }
            return (ok, falhas);
        }

        private static string NumeroRevisao(Revision r)
        {
            try { return r.RevisionNumber; }
            catch { return r.SequenceNumber.ToString(CultureInfo.InvariantCulture); }
        }

        // ------------------------------------------------------------------ Excel

        /// <summary>Parâmetros editáveis comuns das folhas (texto, número, inteiro), por nome.</summary>
        private static IList<string> ParametrosEditaveis(Document doc)
        {
            var nomes = new SortedSet<string>(StringComparer.CurrentCulture);
            foreach (var s in new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Where(x => !x.IsTemplate).Take(200))
                foreach (Parameter p in s.Parameters)
                {
                    if (p.IsReadOnly || p.StorageType == StorageType.ElementId || p.StorageType == StorageType.None) continue;
                    var bip = (p.Definition as InternalDefinition)?.BuiltInParameter ?? BuiltInParameter.INVALID;
                    if (bip == BuiltInParameter.SHEET_NUMBER || bip == BuiltInParameter.SHEET_NAME) continue;
                    nomes.Add(p.Definition.Name);
                }
            return nomes.ToList();
        }

        /// <summary>Exporta as folhas para Excel (ID, Número, Nome, Tipo e parâmetros editáveis).</summary>
        public static int Exportar(Document doc, string caminho)
        {
            var parametros = ParametrosEditaveis(doc);
            var aba = new AbaPlanilha { Nome = "Folhas" };
            aba.Linhas.Add(Fixas.Concat(parametros).ToList());
            foreach (var s in new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().Where(x => !x.IsTemplate)
                         .OrderBy(x => x.SheetNumber, Comparer<string>.Create(Nucleo.OrdemNatural.Comparar)))
            {
                var r = aba.Linhas.Count;
                var linha = new List<string> { IdsRevit.Valor(s.Id).ToString(CultureInfo.InvariantCulture), s.SheetNumber, s.Name, s.IsPlaceholder ? "Marcador" : "Folha" };
                aba.DefinirEstilo(r, 0, EstiloCelula.SomenteLeitura);
                aba.DefinirEstilo(r, 3, EstiloCelula.SomenteLeitura);
                for (var i = 0; i < parametros.Count; i++)
                {
                    var p = s.LookupParameter(parametros[i]);
                    linha.Add(p == null ? "" : LeitorParametros.Texto(p));
                    if (p == null) aba.DefinirEstilo(r, Fixas.Length + i, EstiloCelula.Inexistente);
                    else if (p.IsReadOnly) aba.DefinirEstilo(r, Fixas.Length + i, EstiloCelula.SomenteLeitura);
                }
                aba.Linhas.Add(linha);
            }
            var leiame = new AbaPlanilha { Nome = "Leia-me" };
            leiame.Linhas.Add(new List<string> { "Folhas exportadas pelo Syncro (Criar folhas)" });
            leiame.DefinirEstilo(0, 0, EstiloCelula.Titulo);
            leiame.Linhas.Add(new List<string> { "Edite Número, Nome e os parâmetros e importe de volta. Não altere a coluna ID." });
            leiame.Linhas.Add(new List<string> { "Linha nova sem ID (com Número e Nome) vira folha nova, criada com o carimbo escolhido no Syncro." });
            leiame.Linhas.Add(new List<string> { "Colunas ID e Tipo são só informativas." });
            leiame.LargurasColunas.Add(100);
            PlanilhaXlsx.Escrever(caminho, new[] { aba, leiame });
            return aba.Linhas.Count - 1;
        }

        /// <summary>
        /// Lê a planilha: linhas com ID atualizam as folhas da lista (em espera); linhas sem ID viram folhas novas.
        /// </summary>
        /// <returns>(folhas atualizadas, folhas novas, avisos)</returns>
        public static (int, List<LinhaFolhaNova>, List<string>) Importar(IList<AbaPlanilha> abas, IList<InfoFolhaEditavel> folhas)
        {
            var avisos = new List<string>();
            var novas = new List<LinhaFolhaNova>();
            var porId = folhas.ToDictionary(f => f.Id);
            var atualizadas = 0;
            var aba = abas.FirstOrDefault(a => a.Linhas.Count > 0 && string.Equals((a.Linhas[0].FirstOrDefault() ?? "").Trim(), "ID", StringComparison.OrdinalIgnoreCase));
            if (aba == null) { avisos.Add("A planilha não tem uma aba começando pela coluna ID."); return (0, novas, avisos); }

            var cab = aba.Linhas[0].Select(c => (c ?? "").Trim()).ToList();
            int Col(string nome) => cab.FindIndex(c => string.Equals(c, nome, StringComparison.OrdinalIgnoreCase));
            int cNum = Col("Número"), cNome = Col("Nome");
            if (cNum < 0 || cNome < 0) { avisos.Add("Faltam as colunas Número e Nome."); return (0, novas, avisos); }

            for (var r = 1; r < aba.Linhas.Count; r++)
            {
                var l = aba.Linhas[r];
                string C(int i) => i >= 0 && i < l.Count ? l[i] ?? "" : "";
                var idTexto = C(0).Trim();
                var parametros = new Dictionary<string, string>();
                for (var c = 0; c < cab.Count; c++)
                    if (!Fixas.Contains(cab[c], StringComparer.OrdinalIgnoreCase) && cab[c].Length > 0) parametros[cab[c]] = C(c);

                if (idTexto.Length == 0)
                {
                    if (C(cNum).Trim().Length == 0) continue;
                    var nova = new LinhaFolhaNova { Numero = C(cNum).Trim(), Nome = C(cNome) };
                    foreach (var p in parametros.Where(p => p.Value.Length > 0)) nova.Parametros[p.Key] = p.Value;
                    novas.Add(nova);
                    continue;
                }
                if (!long.TryParse(idTexto, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) || !porId.TryGetValue(id, out var f))
                {
                    avisos.Add($"Linha {r + 1}: folha {idTexto} não existe mais no projeto");
                    continue;
                }
                f.Numero = C(cNum);
                f.Nome = C(cNome);
                f.Parametros.Clear();
                foreach (var p in parametros) f.Parametros[p.Key] = p.Value;
                f.AtualizarEstado();
                atualizadas++;
            }
            return (atualizadas, novas, avisos);
        }

        /// <summary>Remove dos parâmetros em espera os que já têm o mesmo valor no modelo (para não regravar tudo).</summary>
        public static void LimparParametrosIguais(Document doc, IEnumerable<InfoFolhaEditavel> folhas)
        {
            foreach (var f in folhas.Where(x => x.Parametros.Count > 0))
            {
                var folha = doc.GetElement(IdsRevit.Criar(f.Id));
                foreach (var nome in f.Parametros.Keys.ToList())
                {
                    var p = folha?.LookupParameter(nome);
                    if (p == null || p.IsReadOnly || LeitorParametros.Texto(p).Trim() == (f.Parametros[nome] ?? "").Trim()) f.Parametros.Remove(nome);
                }
                f.AtualizarEstado();
            }
        }
    }
}
