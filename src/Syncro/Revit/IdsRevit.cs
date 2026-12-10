using Autodesk.Revit.DB;

namespace Syncro.Revit
{
    /// <summary>
    /// Converte ElementId para número e de volta. O Revit 2024+ usa long (Value);
    /// o 2022 usa int (IntegerValue). Mantém o resto do código igual nas duas compilações.
    /// </summary>
    public static class IdsRevit
    {
        /// <summary>Número do ElementId.</summary>
        public static long Valor(ElementId id)
        {
#if REVIT2025_OR_GREATER
            return id.Value;
#else
            return id.IntegerValue;
#endif
        }

        /// <summary>ElementId a partir do número.</summary>
        public static ElementId Criar(long valor)
        {
#if REVIT2025_OR_GREATER
            return new ElementId(valor);
#else
            return new ElementId((int)valor);
#endif
        }
    }
}
