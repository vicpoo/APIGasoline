namespace APIGasoline.Infrastructure.Persistence;

/// <summary>
/// H-33: parte una lista de ids en lotes para los Contains de EF. SQL Server admite como máximo 2100
/// parámetros por consulta; con una revisión de 366 días los ids de viajes pueden pasar de ese número.
/// </summary>
internal static class LotesSql
{
    public const int TamanoLote = 1000;

    public static IEnumerable<List<Guid>> De(IEnumerable<Guid> ids)
        => ids.Distinct().Chunk(TamanoLote).Select(lote => lote.ToList());
}
