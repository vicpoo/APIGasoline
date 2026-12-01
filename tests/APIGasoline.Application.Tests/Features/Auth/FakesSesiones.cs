using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Tests.Features.Auth;

/// <summary>Excepción con el mismo nombre que la de EF, para simular el conflicto de concurrencia.</summary>
internal sealed class DbUpdateConcurrencyException : Exception;

internal sealed class RelojFijo(DateTime ahora) : IDateTimeProvider
{
    public DateTime Now { get; set; } = ahora;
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
