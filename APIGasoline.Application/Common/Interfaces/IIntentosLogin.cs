namespace APIGasoline.Application.Common.Interfaces;

/// <summary>
/// H-15: lleva la cuenta de contraseñas incorrectas por correo. La implementación vive en Infrastructure
/// (en memoria: la API corre en una sola instancia; con varias, cada una lleva su cuenta).
/// </summary>
public interface IIntentosLogin
{
    /// <summary>Cuánto falta para que el correo pueda volver a intentar (null = puede intentar ya).</summary>
    TimeSpan? PausaRestante(string email);

    void RegistrarFallo(string email);

    void RegistrarExito(string email);
}
