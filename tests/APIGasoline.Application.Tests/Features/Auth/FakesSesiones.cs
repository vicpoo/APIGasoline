using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Tests.Features.Auth;

internal sealed class RelojFijo(DateTime ahora) : IDateTimeProvider
{
    public DateTime UtcNow { get; set; } = ahora;
}

internal sealed class JwtFalso : IJwtTokenGenerator
{
    public TokenUsuario? Ultimo { get; private set; }

    public TokenGenerado Generar(TokenUsuario usuario)
    {
        Ultimo = usuario;
        return new TokenGenerado($"jwt-{usuario.SesionId}", new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    }
}

internal sealed record UsuarioActualFalso(Guid? UsuarioId, Guid? SesionId, params string[] Privilegios) : IUsuarioActual
{
    public bool EstaAutenticado => UsuarioId is not null;
    public Guid? EmpleadoId { get; init; }
    public Guid? EmpresaId { get; init; }
    public IReadOnlyCollection<string> Roles => [];
    public OrigenAuditoria Origen => OrigenAuditoria.Movil;

    public Task<IReadOnlySet<string>> GetPrivilegiosAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>(Privilegios));

    public Task<bool> TienePrivilegioAsync(string clave, CancellationToken cancellationToken = default)
        => Task.FromResult(Privilegios.Contains(clave));
}

/// <summary>Cifrado reversible para pruebas. Con <see cref="Fallar"/> simula llaves perdidas (no descifra).</summary>
internal sealed class CifradoFalso : ICifradoTokens
{
    private const string Prefijo = "cifrado:";

    public bool Fallar { get; set; }

    public string Cifrar(string token) => Prefijo + new string(token.Reverse().ToArray());

    public string? Descifrar(string tokenCifrado)
        => Fallar || !tokenCifrado.StartsWith(Prefijo, StringComparison.Ordinal)
            ? null
            : new string(tokenCifrado[Prefijo.Length..].Reverse().ToArray());
}

/// <summary>Hasher de contraseñas sin costo: "hash:" + contraseña.</summary>
internal sealed class HasherFalso : IPasswordHasher
{
    public string Hash(string password) => "hash:" + password;

    public bool Verify(string password, string passwordHash) => passwordHash == Hash(password);
}

/// <summary>Reintentos sin esperar: anota cada espera pedida.</summary>
internal sealed class EsperaInstantanea : IEsperaReintentos
{
    public List<int> Intentos { get; } = [];

    public Task EsperarAsync(int intento, CancellationToken cancellationToken)
    {
        Intentos.Add(intento);
        return Task.CompletedTask;
    }
}
