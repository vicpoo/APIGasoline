using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;

namespace APIGasoline.Application.Tests.EnMemoria;

internal sealed class EmpresasEnMemoria : IEmpresaRepository
{
    public List<Empresa> Empresas { get; } = [];

    public Task<Empresa?> GetByIdAsync(Guid empresaId, CancellationToken cancellationToken = default)
        => Task.FromResult(Empresas.FirstOrDefault(e => e.EmpresaId == empresaId));

    public Task<IReadOnlyList<Empresa>> GetAllAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Empresa>>(Empresas.ToList());

    public Task<bool> ExistsAsync(Guid empresaId, CancellationToken cancellationToken = default)
        => Task.FromResult(Empresas.Any(e => e.EmpresaId == empresaId));

    public Task AddAsync(Empresa empresa, CancellationToken cancellationToken = default)
    {
        Empresas.Add(empresa);
        return Task.CompletedTask;
    }
}
