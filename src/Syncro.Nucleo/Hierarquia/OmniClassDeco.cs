using System;
using System.Collections.Generic;
using System.Linq;

namespace Syncro.Nucleo.Hierarquia
{
    /// <summary>Número e título OmniClass (Tabela 23, a que o Revit usa em "Número OmniClass" da família).</summary>
    public sealed class OmniClass
    {
        /// <summary>Número, como no Revit (ex.: 23.75.35.17.24).</summary>
        public string Numero { get; set; }

        /// <summary>Título em inglês, como no arquivo de taxonomia do Revit.</summary>
        public string Titulo { get; set; }

        /// <inheritdoc />
        public override string ToString() => string.IsNullOrEmpty(Numero) ? "" : $"{Numero} {Titulo}";
    }

    /// <summary>
    /// OmniClass de cada linha do DECO (planilha CA_Ordem-Hieraquica-BIM). A planilha não tem coluna de OmniClass;
    /// esta tabela liga cada CA_Código ao item mais próximo da Tabela 23 que vem com o Revit
    /// (OmniClassTaxonomy.txt). Se a planilha ganhar uma coluna "OmniClass", ela vale mais que esta tabela.
    /// Códigos novos do DECO caem na regra por prefixo (ex.: EQ-AR-UC- = unidade condensadora).
    /// </summary>
    public static class OmniClassDeco
    {
        private static OmniClass O(string numero, string titulo) => new OmniClass { Numero = numero, Titulo = titulo };

        private static readonly OmniClass CondensadoraRefrigerante = O("23.75.10.24.21.11", "Refrigerant Condensing Units");
        private static readonly OmniClass SplitSystem = O("23.75.10.24.21.27.27", "Split System Air Conditioning Units");
        private static readonly OmniClass FanCoil = O("23.75.70.17.27", "Fan Coil Units");
        private static readonly OmniClass DutoMetalico = O("23.75.70.14.31", "Metal Ducts");
        private static readonly OmniClass Dutos = O("23.75.70.14", "Air Ductwork");
        private static readonly OmniClass DutoFlexivel = O("23.75.70.14.24", "Flexible Ducts");
        private static readonly OmniClass AcessorioDuto = O("23.75.70.14.34", "Air Duct Accessories");
        private static readonly OmniClass ConexaoDuto = O("23.75.70.14.14", "Couplings for Air Ductwork");
        private static readonly OmniClass RedeFrigorigena = O("23.75.10.24.21.31", "Cooling/Freeze Plant Accessories");
        private static readonly OmniClass Bomba = O("23.65.55.11", "Supply Pumps and Compressors");
        private static readonly OmniClass ValvulaBloqueio = O("23.65.55.14.14", "Isolation Valves for Liquid Services");
        private static readonly OmniClass ValvulaControle = O("23.65.55.14.17", "Adjusting/Controlling Valves for Liquid Services");
        private static readonly OmniClass Grelha = O("23.75.70.21.27.11", "Diffusers, Registers, and Grilles");
        private static readonly OmniClass Damper = O("23.75.70.11.14.14", "Dampers for Air Ductwork");
        private static readonly OmniClass Filtro = O("23.75.50.17.11", "Air Filters");

        /// <summary>OmniClass por CA_Código exato.</summary>
        public static readonly IReadOnlyDictionary<string, OmniClass> PorCodigo = new Dictionary<string, OmniClass>(StringComparer.OrdinalIgnoreCase)
        {
            // Centrais de água gelada
            ["EQ-AR-CA-TOR"] = O("23.75.10.37.11", "Mechanical-Draft Cooling Towers"),
            ["EQ-AR-CA-CHI"] = O("23.75.10.24.21.21", "Packaged Water Chillers"),
            ["EQ-AR-CA-BAG"] = Bomba,
            ["EQ-AR-CA-BAC"] = Bomba,
            // Evaporadoras hidrônicas (fancoil e similares)
            ["EQ-AR-UE-FAN"] = FanCoil,
            ["EQ-AR-UE-HHW"] = FanCoil,
            ["EQ-AR-UE-HK7"] = FanCoil,
            ["EQ-AR-UE-HPT"] = FanCoil,
            ["EQ-AR-UE-HBU"] = FanCoil,
            // Ventiladores
            ["EQ-VT-VA-MVP"] = O("23.75.35.17.27", "Centrifugal Fans"),
            ["EQ-VT-VA-MVI"] = O("23.75.35.17.27", "Centrifugal Fans"),
            ["EQ-VT-VA-MVE"] = O("23.75.35.17.27", "Centrifugal Fans"),
            ["EQ-VT-VA-GBI"] = O("23.75.35.17.11", "Fans for Air Ductwork"),
            ["EQ-VT-VA-GBE"] = O("23.75.35.17.11", "Fans for Air Ductwork"),
            ["EQ-VT-VB-VIA"] = O("23.75.35.17.24", "Axial Fans"),
            ["EQ-VT-VB-VEA"] = O("23.75.35.17.24", "Axial Fans"),
            ["EQ-VT-VB-EXA"] = O("23.75.35.21.21", "Power Ventilators"),
            ["EQ-VT-VB-COR"] = O("23.75.35.17.21", "Air Curtains"),
            // Rede de dutos
            ["RD-CM-DT-GAL"] = DutoMetalico,
            ["RD-CM-DT-INO"] = DutoMetalico,
            ["RD-CM-DT-CPR"] = DutoMetalico,
            ["RD-PV-DT-PVC"] = Dutos,
            ["RD-DF-DT-DFL"] = DutoFlexivel,
            ["RD-MP-DT-MPU"] = Dutos,
            ["RD-ID-ID-IDT"] = AcessorioDuto,
            ["RD-DV-DV-CDP"] = ConexaoDuto,
            ["RD-DV-DV-CDM"] = ConexaoDuto,
            ["RD-DV-DV-JFL"] = ConexaoDuto,
            // Válvulas e acessórios de tubo
            ["RF-AT-AT-VBL"] = ValvulaBloqueio,
            ["RF-AT-AT-VES"] = ValvulaBloqueio,
            ["RF-AT-AT-VBO"] = ValvulaBloqueio,
            ["RF-AT-AT-VCO"] = ValvulaControle,
            ["RF-AT-AT-VBA"] = ValvulaControle,
            ["RF-AT-AT-V2V"] = ValvulaControle,
            ["RF-AT-AT-VRE"] = O("23.65.55.14.21", "Non-Return Valves for Liquid Services"),
            ["RF-AT-AT-VPU"] = O("23.65.55.14.11.14", "Bleeding Valves for Liquid Services"),
            ["RF-AT-AT-FIY"] = O("23.65.50.11.11.11", "Water Filters"),
            ["RF-AT-AT-TER"] = O("23.75.65.14.14.11", "Temperature Controls"),
            ["RF-AT-AT-ATU"] = O("23.75.65.14.14.17", "Flow Controls"),
            // Filtros, terminais e acessórios de duto
            ["AC-FL-FIL"] = Filtro,
            ["AC-FL-FMB"] = Filtro,
            ["AC-TE-GRE"] = Grelha,
            ["AC-TE-DIF"] = Grelha,
            ["AC-TE-DIL"] = Grelha,
            ["AC-TE-VEZ"] = O("23.75.70.21.27.17", "Intake and Relief Ventilators"),
            ["AC-AD-LFD"] = DutoFlexivel,
            ["AC-AD-RVD"] = Damper,
            ["AC-AD-RGD"] = Damper,
            ["AC-AD-RVA"] = O("23.75.70.21.24.11", "Constant Volume Air Terminal Units"),
            ["AC-AD-DCF"] = O("23.75.70.11.14.17", "Fire Shutters for Air Ductwork"),
            ["AC-AD-ACE"] = AcessorioDuto,
        };

        /// <summary>Regra por prefixo do CA_Código, para linhas novas do DECO (o mais longo vence).</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, OmniClass>> PorPrefixo = new[]
        {
            new KeyValuePair<string, OmniClass>("EQ-AR-UC-", CondensadoraRefrigerante),
            new KeyValuePair<string, OmniClass>("EQ-AR-UE-", SplitSystem),
            new KeyValuePair<string, OmniClass>("EQ-AR-CA-", O("23.75.10.24.11", "Chilled Water Plant")),
            new KeyValuePair<string, OmniClass>("EQ-VT-", O("23.75.35.17", "Fans")),
            new KeyValuePair<string, OmniClass>("RD-DV-", ConexaoDuto),
            new KeyValuePair<string, OmniClass>("RD-", Dutos),
            new KeyValuePair<string, OmniClass>("RF-AT-", ValvulaControle),
            new KeyValuePair<string, OmniClass>("RF-", RedeFrigorigena),
            new KeyValuePair<string, OmniClass>("AC-TE-", Grelha),
            new KeyValuePair<string, OmniClass>("AC-AD-", AcessorioDuto),
            new KeyValuePair<string, OmniClass>("AC-FL-", Filtro),
        };

        /// <summary>
        /// OmniClass do item: a coluna OmniClass da planilha (se houver), senão o CA_Código exato, senão o prefixo.
        /// Unidades condensadoras e evaporadoras de expansão direta (VRF, mini-VRF, multi-split e split) vêm pelo prefixo.
        /// Nulo quando não há correspondência.
        /// </summary>
        public static OmniClass Buscar(ItemHierarquia item)
        {
            if (item == null) return null;
            if (!string.IsNullOrWhiteSpace(item.OmniClass))
                return new OmniClass { Numero = item.OmniClass.Trim(), Titulo = item.OmniClassTitulo ?? "" };
            var codigo = (item.Codigo ?? "").Trim();
            if (codigo.Length == 0) return null;
            if (PorCodigo.TryGetValue(codigo, out var exato)) return exato;
            return PorPrefixo.Where(p => codigo.StartsWith(p.Key, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p.Key.Length).Select(p => p.Value).FirstOrDefault();
        }
    }
}
