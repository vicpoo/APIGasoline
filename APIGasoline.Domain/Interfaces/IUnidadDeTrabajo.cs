namespace APIGasoline.Domain.Interfaces;

/// <summary>
/// H-12: guardar y transacciones, sin los repositorios. Un handler recibe esto y los repositorios que usa
/// (ICarroRepository, IViajeRepository...), que se registran en DI desde la misma unidad de trabajo del
/// scope: comparten el DbContext y la transacción.
/// </summary>
public interface IUnidadDeTrabajo
{
    /// <summary>
    /// Guarda los cambios. Si otra petición modificó el mismo registro (concurrency token), descarta los
    /// cambios pendientes y lanza <see cref="Exceptions.ConflictoDeConcurrenciaException"/> (409 si nadie la atrapa).
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Como <see cref="SaveChangesAsync"/>, pero si choca con otra petición simultánea devuelve false
    /// y descarta los cambios pendientes, para que el handler vuelva a leer y lo intente otra vez
    /// (por ejemplo, responder como reintento idempotente). Choques que cubre:
    /// - Un índice único lo rechazó (otra petición guardó lo mismo un instante antes).
    /// - SQL Server eligió esta transacción como víctima de un interbloqueo (error 1205) y la deshizo.
    /// Cualquier otro error se lanza igual que en <see cref="SaveChangesAsync"/>.
    /// </summary>
    Task<bool> SaveChangesSalvoConcurrenciaAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// H-28: corre <paramref name="operacion"/> dentro de una transacción. Si termina bien guarda y confirma;
    /// si lanza, deshace todo y vuelve a lanzar. Si ya hay una transacción abierta, se suma a ella.
    /// Es la forma de usar transacciones en los handlers (en lugar de Begin/Commit/Rollback a mano).
    /// </summary>
    Task EjecutarEnTransaccionAsync(Func<CancellationToken, Task> operacion, CancellationToken cancellationToken = default);
}
