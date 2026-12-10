using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Syncro.Nucleo.InformacoesProjeto;

namespace Syncro.Revit
{
    /// <summary>
    /// Grava no modelo o que a antiga rotina Dynamo PREENCHER INFORMAÇÕES DE PROJETO gravava, numa transação só:
    /// <list type="number">
    /// <item>Informações do projeto: nome, cliente, CA_Estado, endereço, CA_Nº da RRT/ART, CA_Cliente, CA_CNPJ, CA_Tensão;</item>
    /// <item>CA_Responsável Técnico e CA_CAU/CREA;</item>
    /// <item>parâmetro global CA_Estado (se existir);</item>
    /// <item>carimbos da família CA_Formato: CA_CREA/CA_CAU marcados conforme o responsável;</item>
    /// <item>CA_Imagem (logo da incorporadora), copiado do tipo de carimbo do logo;</item>
    /// <item>Aprovado por e Verificado por em todas as folhas.</item>
    /// </list>
    /// </summary>
    public static class InformacoesProjetoRevit
    {
        // GUIDs dos parâmetros compartilhados da Cadari, os mesmos da rotina.
        private static readonly Guid GuidEstado = new Guid("aa9a7b4e-e100-4aea-a2db-f0c58011c74b");
        private static readonly Guid GuidArtRrt = new Guid("2409b9db-e9fb-409c-940b-ff502f6c62e4");
        private static readonly Guid GuidCliente = new Guid("c30fb1a0-8b44-4e6c-88a6-033534cff0db");
        private static readonly Guid GuidCnpj = new Guid("b85e22cd-af6d-4f72-827e-023618b50164");
        private static readonly Guid GuidTensao = new Guid("1d314256-806e-451c-8467-e94f69daaf41");
        private static readonly Guid GuidResponsavel = new Guid("247c6b95-56fd-49ef-b202-d58f07e5cff5");
        private static readonly Guid GuidCauCrea = new Guid("9f8fd1f3-b9ae-40ad-8054-14fa0866f02f");

        /// <summary>Prefixo do nome das famílias de carimbo da Cadari.</summary>
        public const string FamiliaFormato = "CA_Formato";

        /// <summary>Parâmetro de imagem do logo (no tipo do carimbo do logo e nas Informações do projeto).</summary>
        public const string ParametroImagem = "CA_Imagem";

        /// <summary>Número do projeto (Informações do projeto).</summary>
        public static string NumeroProjeto(Document doc) =>
            doc.ProjectInformation?.get_Parameter(BuiltInParameter.PROJECT_NUMBER)?.AsString()?.Trim() ?? "";

        /// <summary>CA_Disciplina das Informações do projeto (texto como aparece).</summary>
        public static string Disciplina(Document doc)
        {
            var p = doc.ProjectInformation?.LookupParameter("CA_Disciplina");
            if (p == null) return "";
            return (p.StorageType == StorageType.String ? p.AsString() : p.AsValueString()) ?? "";
        }

        /// <summary>Grava tudo numa transação. Devolve uma linha por item (o que foi preenchido ou por que não).</summary>
        public static List<string> Aplicar(Document doc, LinhaRelacao linha, string caDisciplina)
        {
            var resultado = new List<string>();
            var responsavel = RegrasInformacoesProjeto.Responsavel(caDisciplina);
            var info = doc.ProjectInformation ?? throw new InvalidOperationException("O documento não tem Informações do projeto (é uma família?).");

            using (var t = new TransacaoSyncro(doc, "Syncro: Preencher informações de projeto"))
            {
                t.Start();

                foreach (var par in RegrasInformacoesProjeto.Valores(linha, caDisciplina))
                    resultado.Add(Gravar(info, par.Key, par.Value));

                resultado.Add(GravarTexto(info.get_Parameter(GuidResponsavel), "CA_Responsável Técnico", responsavel.NomeComTitulo));
                resultado.Add(GravarTexto(info.get_Parameter(GuidCauCrea), "CA_CAU/CREA", responsavel.Registro));

                var global = GlobalEstado(doc, RegrasInformacoesProjeto.Maiusculas(linha.Estado));
                if (global != null) resultado.Add(global);

                resultado.Add(Carimbos(doc, responsavel));
                resultado.Add(Logo(doc, info, linha.Cliente));
                resultado.Add(Folhas(doc, responsavel.Nome));

                t.Commit();
            }
            return resultado;
        }

        // ------------------------------------------------------------------ Informações do projeto

        private static string Gravar(ProjectInfo info, CampoInformacao campo, string valor)
        {
            var rotulo = Rotulo(campo);
            if (string.IsNullOrWhiteSpace(valor)) return $"{rotulo}: vazio na planilha (mantido)";
            var p = Parametro(info, campo);
            if (p == null) return $"{rotulo}: parâmetro não encontrado em Informações do projeto";
            if (p.IsReadOnly) return $"{rotulo}: somente leitura";
            try
            {
                bool ok;
                switch (p.StorageType)
                {
                    case StorageType.String: ok = p.Set(valor); break;
                    case StorageType.Double:
                        ok = double.TryParse(valor.Replace(",", "."), NumberStyles.Float, CultureInfo.InvariantCulture, out var volts)
                            ? p.Set(UnitUtils.ConvertToInternalUnits(volts, UnitTypeId.Volts))
                            : p.SetValueString(valor);
                        break;
                    case StorageType.Integer:
                        ok = int.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && p.Set(n);
                        break;
                    default: ok = false; break;
                }
                return $"{p.Definition.Name}: {(ok ? valor : "falha ao preencher")}";
            }
            catch (Exception ex) when (ex is Autodesk.Revit.Exceptions.ApplicationException || ex is ArgumentException)
            {
                return $"{rotulo}: erro - {ex.Message}";
            }
        }

        /// <summary>Parâmetro de cada campo, pelas mesmas chaves da rotina (parâmetro do Revit ou GUID).</summary>
        private static Parameter Parametro(ProjectInfo info, CampoInformacao campo)
        {
            switch (campo)
            {
                case CampoInformacao.NomeProjeto: return info.get_Parameter(BuiltInParameter.PROJECT_NAME);
                case CampoInformacao.NomeCliente: return info.get_Parameter(BuiltInParameter.CLIENT_NAME);
                case CampoInformacao.Endereco: return info.get_Parameter(BuiltInParameter.PROJECT_ADDRESS);
                case CampoInformacao.Estado: return info.get_Parameter(GuidEstado);
                case CampoInformacao.ArtRrt: return info.get_Parameter(GuidArtRrt);
                case CampoInformacao.Cnpj: return info.get_Parameter(GuidCnpj);
                case CampoInformacao.Tensao: return info.get_Parameter(GuidTensao);
                case CampoInformacao.Cliente:
                    // Alternativas da rotina, em ordem: GUID do CA_Cliente; GUID antigo com o nome "Cliente";
                    // qualquer compartilhado editável com "Cliente" no nome.
                    var p = info.get_Parameter(GuidCliente);
                    if (p != null) return p;
                    p = info.get_Parameter(GuidEstado);
                    if (p != null && p.Definition.Name == "Cliente") return p;
                    return info.Parameters.Cast<Parameter>().FirstOrDefault(x =>
                        x.IsShared && !x.IsReadOnly && x.Definition.Name.IndexOf("Cliente", StringComparison.OrdinalIgnoreCase) >= 0);
                default: return null;
            }
        }

        private static string Rotulo(CampoInformacao campo)
        {
            switch (campo)
            {
                case CampoInformacao.NomeProjeto: return "Nome do projeto";
                case CampoInformacao.NomeCliente: return "Nome do cliente";
                case CampoInformacao.Estado: return "CA_Estado";
                case CampoInformacao.Endereco: return "Endereço do projeto";
                case CampoInformacao.ArtRrt: return "CA_Nº da RRT/ART";
                case CampoInformacao.Cliente: return "CA_Cliente";
                case CampoInformacao.Cnpj: return "CA_CNPJ / CPF - Proprietário";
                case CampoInformacao.Tensao: return "CA_Tensão";
                default: return campo.ToString();
            }
        }

        private static string GravarTexto(Parameter p, string rotulo, string valor)
        {
            if (p == null) return $"{rotulo}: parâmetro não encontrado em Informações do projeto";
            if (p.IsReadOnly) return $"{rotulo}: somente leitura";
            if (p.StorageType != StorageType.String) return $"{rotulo}: parâmetro não é do tipo texto";
            return $"{p.Definition.Name}: {(p.Set(valor) ? valor : "falha ao preencher")}";
        }

        private static string GlobalEstado(Document doc, string uf)
        {
            if (string.IsNullOrWhiteSpace(uf) || !GlobalParametersManager.AreGlobalParametersAllowed(doc)) return null;
            var id = GlobalParametersManager.FindByName(doc, "CA_Estado");
            if (id == ElementId.InvalidElementId) return null;
            try
            {
                ((GlobalParameter)doc.GetElement(id)).SetValue(new StringParameterValue(uf));
                return "Parâmetro global CA_Estado: " + uf;
            }
            catch (Exception ex) when (ex is Autodesk.Revit.Exceptions.ApplicationException || ex is InvalidCastException)
            {
                return "Parâmetro global CA_Estado: erro - " + ex.Message;
            }
        }

        // ------------------------------------------------------------------ carimbos, logo e folhas

        private static List<FamilySymbol> TiposCarimbo(Document doc) => new FilteredElementCollector(doc)
            .OfCategory(BuiltInCategory.OST_TitleBlocks).WhereElementIsElementType().OfType<FamilySymbol>().ToList();

        private static string Carimbos(Document doc, ResponsavelTecnico r)
        {
            var formatos = TiposCarimbo(doc).Where(s => (s.FamilyName ?? "").StartsWith(FamiliaFormato, StringComparison.Ordinal)).ToList();
            if (formatos.Count == 0) return $"Carimbos: nenhuma família {FamiliaFormato} no projeto";
            var alterados = 0;
            foreach (var s in formatos)
            {
                var ok = SimNao(s, r.ConselhoDesmarcado, false);
                ok |= SimNao(s, r.ConselhoMarcado, true);
                if (ok) alterados++;
            }
            return $"Carimbos ({formatos.Count} tipo(s) {FamiliaFormato}): {r.ConselhoMarcado} marcado, {r.ConselhoDesmarcado} desmarcado em {alterados}";
        }

        private static bool SimNao(Element e, string nome, bool valor)
        {
            var p = e.LookupParameter(nome);
            return p != null && !p.IsReadOnly && p.StorageType == StorageType.Integer && p.Set(valor ? 1 : 0);
        }

        /// <summary>
        /// Logo: tipo de carimbo (fora das famílias CA_Formato) cujo nome tenha o nome da incorporadora; sem nenhum,
        /// a posição da incorporadora na lista desses tipos ordenada pelo nome (como a rotina fazia).
        /// </summary>
        private static string Logo(Document doc, ProjectInfo info, string cliente)
        {
            const string rotulo = ParametroImagem + " (logo)";
            var indice = RegrasInformacoesProjeto.IndiceLogo(cliente);
            if (indice < 0) return $"{rotulo}: cliente \"{cliente}\" sem logo cadastrado (mantido)";
            var destino = info.LookupParameter(ParametroImagem);
            if (destino == null) return $"{rotulo}: parâmetro não encontrado em Informações do projeto";
            if (destino.IsReadOnly || destino.StorageType != StorageType.ElementId) return $"{rotulo}: parâmetro não aceita imagem";

            var logos = TiposCarimbo(doc)
                .Where(s => !(s.FamilyName ?? "").StartsWith(FamiliaFormato, StringComparison.Ordinal))
                .OrderBy(s => s.Name, StringComparer.Ordinal)
                .ToList();
            var alvo = RegrasInformacoesProjeto.Comparavel(cliente);
            var tipo = logos.FirstOrDefault(s => RegrasInformacoesProjeto.Comparavel(s.Name).Contains(alvo))
                       ?? (indice < logos.Count ? logos[indice] : null);
            if (tipo == null) return $"{rotulo}: nenhum tipo de carimbo de logo para \"{cliente}\" (mantido)";

            var origem = tipo.LookupParameter(ParametroImagem);
            if (origem == null || origem.StorageType != StorageType.ElementId) return $"{rotulo}: o tipo \"{tipo.Name}\" não tem {ParametroImagem}";
            var imagem = origem.AsElementId();
            if (imagem == ElementId.InvalidElementId) return $"{rotulo}: o tipo \"{tipo.Name}\" está sem imagem";
            return destino.Set(imagem) ? $"{rotulo}: imagem do tipo \"{tipo.Name}\"" : $"{rotulo}: falha ao preencher";
        }

        private static string Folhas(Document doc, string nome)
        {
            var folhas = new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>().ToList();
            if (folhas.Count == 0) return "Folhas: nenhuma folha no projeto";
            var ok = 0;
            foreach (var f in folhas)
            {
                var a = f.get_Parameter(BuiltInParameter.SHEET_APPROVED_BY);
                var v = f.get_Parameter(BuiltInParameter.SHEET_CHECKED_BY);
                var gravou = false;
                if (a != null && !a.IsReadOnly) gravou |= a.Set(nome);
                if (v != null && !v.IsReadOnly) gravou |= v.Set(nome);
                if (gravou) ok++;
            }
            return $"Folhas: Aprovado por e Verificado por = {nome} em {ok} de {folhas.Count}";
        }
    }
}
