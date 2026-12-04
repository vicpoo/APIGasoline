namespace APIGasoline.Domain.Exceptions;

/// <summary>
/// H-14: otra petición modificó el mismo registro entre la lectura y el guardado (concurrency token o
/// rowversion). La lanza la unidad de trabajo al guardar, ya con los cambios pendientes descartados, para
/// que el handler pueda volver a leer. Si nadie la atrapa, la API responde 409 MODIFICADO_POR_OTRO.
/// Existe para que Application no dependa de EF Core (antes comparaba el nombre de la excepción de EF).
/// </summary>
public sealed class ConflictoDeConcurrenciaException : Exception
{
    public ConflictoDeConcurrenciaException()
        : base("Otro usuario modificó este registro al mismo tiempo.")
    {
    }

    public ConflictoDeConcurrenciaException(Exception innerException)
        : base("Otro usuario modificó este registro al mismo tiempo.", innerException)
    {
    }
}
