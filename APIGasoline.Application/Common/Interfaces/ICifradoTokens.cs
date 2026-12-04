namespace APIGasoline.Application.Common.Interfaces;

/// <summary>
/// Cifra y descifra el refresh token vigente para guardarlo en la sesión (H-02). Solo para repetir la
/// respuesta de una renovación que se perdió; el token nunca se guarda en claro.
/// La implementación (Infrastructure) usa ASP.NET Core Data Protection.
/// </summary>
public interface ICifradoTokens
{
    string Cifrar(string token);

    /// <summary>El token original, o null si no se puede descifrar (llaves rotadas o perdidas, texto alterado).</summary>
    string? Descifrar(string tokenCifrado);
}
