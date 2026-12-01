namespace APIGasoline.Domain.Exceptions;

/// <summary>
/// La operación choca con el ESTADO actual de la entidad, no con los datos enviados (HTTP 409).
/// Ejemplo: finalizar un viaje que ya está cerrado. Los datos pueden ser correctos; lo que no permite
/// la operación es lo que ya pasó en el servidor (otro celular, un supervisor o un reintento).
/// <see cref="DomainException.Codigo"/> es obligatorio: la app decide con él si el cambio ya estaba
/// aplicado o si debe descartar el suyo.
/// </summary>
public class ConflictoDominioException : DomainException
{
    public ConflictoDominioException(string message, string codigo) : base(message, codigo)
    {
    }
}
