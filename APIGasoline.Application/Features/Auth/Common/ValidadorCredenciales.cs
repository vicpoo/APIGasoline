using System.Diagnostics.CodeAnalysis;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Domain.Entities;

namespace APIGasoline.Application.Features.Auth.Common;

/// <summary>
/// Verifica la contraseña del login (H-15):
/// - Si la cuenta está en pausa por intentos fallidos, responde 429 sin revisar la contraseña (y lo mismo
///   si el correo no existe, para no revelar qué correos están registrados).
/// - Si el correo no existe se calcula igual un hash, para que el tiempo de respuesta no lo delate.
/// - Si el hash guardado usa parámetros viejos (menos iteraciones), lo actualiza con la contraseña correcta.
/// </summary>
public sealed class ValidadorCredenciales
{
    public const string CredencialesInvalidas = "Email o contraseña incorrectos.";

    private static string? _hashDeRelleno;

    private readonly IPasswordHasher _passwordHasher;
    private readonly IIntentosLogin _intentos;

    public ValidadorCredenciales(IPasswordHasher passwordHasher, IIntentosLogin intentos)
    {
        _passwordHasher = passwordHasher;
        _intentos = intentos;
    }

    /// <summary>Lanza 401 si el correo o la contraseña no coinciden, y 429 si la cuenta está en pausa.</summary>
    public void Exigir(string email, string? password, [NotNull] Usuario? usuario)
    {
        if (_intentos.PausaRestante(email) is { } pausa)
            throw new DemasiadosIntentosException(pausa);

        if (usuario is null)
        {
            _hashDeRelleno ??= _passwordHasher.Hash("relleno-para-tiempo-constante-1");
            _passwordHasher.Verify(password ?? string.Empty, _hashDeRelleno);
            _intentos.RegistrarFallo(email);
            throw new UnauthorizedException(CredencialesInvalidas);
        }

        if (!_passwordHasher.Verify(password ?? string.Empty, usuario.PasswordHash))
        {
            _intentos.RegistrarFallo(email);
            throw new UnauthorizedException(CredencialesInvalidas);
        }

        _intentos.RegistrarExito(email);

        // H-15: si cambiaron las iteraciones, el hash se renueva (se guarda con la sesión del login)
        if (_passwordHasher.NecesitaRehash(usuario.PasswordHash))
            usuario.CambiarPasswordHash(_passwordHasher.Hash(password!));
    }
}
