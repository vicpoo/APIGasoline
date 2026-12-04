namespace APIGasoline.Infrastructure.Mantenimiento;

/// <summary>H-32: borra en lotes hasta que no quede nada (cada lote es su propio DELETE corto).</summary>
internal static class BorradoPorLotes
{
    /// <param name="borrarLote">Borra hasta <paramref name="tamanoLote"/> filas y devuelve cuántas borró.</param>
    public static async Task<int> EjecutarAsync(Func<int, CancellationToken, Task<int>> borrarLote, int tamanoLote, CancellationToken cancellationToken)
    {
        var total = 0;

        while (true)
        {
            var borradas = await borrarLote(tamanoLote, cancellationToken);
            total += borradas;

            if (borradas < tamanoLote)
                return total;
        }
    }
}
