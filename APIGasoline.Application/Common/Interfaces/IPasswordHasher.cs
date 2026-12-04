namespace APIGasoline.Application.Common.Interfaces;

/// <summary>
/// Hash de contraseñas. La implementación vive en Infrastructure.
/// </summary>
public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);

    /// <summary>H-15: true si el hash se generó con parámetros distintos a los actuales (se renueva al iniciar sesión).</summary>
    bool NecesitaRehash(string passwordHash) => false;
}
