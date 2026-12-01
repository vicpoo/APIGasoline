using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class SesionesEnMemoria : ISesionUsuarioRepository
{
    public List<SesionUsuario> Sesiones { get; } = [];

    public Task<SesionUsuario?> GetByIdAsync(Guid sesionUsuarioId, CancellationToken cancellationToken = default)
        => Task.FromResult(Sesiones.FirstOrDefault(s => s.SesionUsuarioId == sesionUsuarioId));

    public Task<SesionUsuario?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default)
        => Task.FromResult(Sesiones.FirstOrDefault(s => s.TokenHash == tokenHash || s.TokenHashAnterior == tokenHash));

    public Task<IReadOnlyList<SesionUsuario>> GetActivasByUsuarioAsync(Guid usuarioId, DateTime ahora, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<SesionUsuario>>(Sesiones
            .Where(s => s.UsuarioId == usuarioId && s.EstaActiva(ahora))
            .OrderByDescending(s => s.FechaUltimoUso)
            .ToList());

    public Task<IReadOnlyList<SesionUsuario>> GetActivasByEmpresaAsync(Guid empresaId, DateTime ahora, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<SesionUsuario>>(Sesiones.Where(s => s.EmpresaId == empresaId && s.EstaActiva(ahora)).ToList());

    public Task AddAsync(SesionUsuario sesion, CancellationToken cancellationToken = default)
    {
        Sesiones.Add(sesion);
        return Task.CompletedTask;
    }

    public Task<int> EliminarObsoletasAsync(DateTime limite, CancellationToken cancellationToken = default)
        => Task.FromResult(Sesiones.RemoveAll(s => s.ExpiraEn < limite || s.FechaRevocacion < limite));
}
