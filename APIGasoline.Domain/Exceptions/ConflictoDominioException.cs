namespace APIGasoline.Domain.Exceptions;

/// <summary>
/// La operación choca con el ESTADO actual de la entidad, no con los datos enviados (HTTP 409).
/// Ejemplo: finalizar un viaje que ya está cerrado. Los datos pueden ser correctos; lo que no permite
/// la operación es lo que ya pasó en el servidor (otro celular, un supervisor o un reintento).
/// <see cref="DomainException.Codigo"/> es obligatorio (ver <see cref="CodigosDominio"/>): la app decide con él
/// si el cambio ya estaba aplicado o si debe descartar el suyo. <see cref="Datos"/> viaja en el cuerpo del 409.
/// </summary>
public class ConflictoDominioException : DomainException
{
    public ConflictoDominioException(string message, string codigo, IReadOnlyDictionary<string, object?>? datos = null)
        : base(message, codigo)
    {
        Datos = datos;
    }

    /// <summary>Datos del estado actual (por ejemplo, "estado") para que la app no tenga que pedirlo.</summary>
    public IReadOnlyDictionary<string, object?>? Datos { get; }
}
