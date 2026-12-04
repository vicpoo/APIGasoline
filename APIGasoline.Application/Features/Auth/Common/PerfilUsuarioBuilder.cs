using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.Auth.DTOs;
using APIGasoline.Application.Features.Empleados.DTOs;
using APIGasoline.Application.Features.Usuarios.DTOs;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using CalculoVersion = APIGasoline.Application.Common.Security.VersionPrivilegios;

namespace APIGasoline.Application.Features.Auth.Common;

/// <summary>Empleado, roles activos y claves de privilegios efectivos de un usuario.</summary>
internal record AccesoUsuario(Empleado? Empleado, IReadOnlyList<Rol> Roles, IReadOnlyList<string> Privilegios)
{
    public string VersionPrivilegios => CalculoVersion.Calcular(Privilegios);
}

/// <summary>
/// Arma el perfil del usuario (empleado, roles y privilegios) y valida que pueda entrar.
/// Se comparte entre el login, la renovación de sesión, el endpoint de perfil y el de privilegios.
/// H-12: es un servicio (scoped) con los repositorios que usa, no un helper que recibe todo el IUnitOfWork.
/// </summary>
internal sealed class PerfilUsuarioBuilder
{
    private readonly IEmpleadoRepository _empleados;
    private readonly IEmpresaRepository _empresas;
    private readonly IRolRepository _roles;
    private readonly IPrivilegioRepository _privilegios;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _storage;

    public PerfilUsuarioBuilder(
        IEmpleadoRepository empleados,
        IEmpresaRepository empresas,
        IRolRepository roles,
        IPrivilegioRepository privilegios,
        IMapper mapper,
        IFileStorageService storage)
    {
        _empleados = empleados;
        _empresas = empresas;
        _roles = roles;
        _privilegios = privilegios;
        _mapper = mapper;
        _storage = storage;
    }

    /// <summary>
    /// Valida usuario/empleado/empresa y calcula los privilegios efectivos:
    /// unión de los privilegios ACTIVOS de los roles ACTIVOS del usuario que sean globales
    /// o de su propia empresa (un rol de otra empresa nunca da permisos, aunque esté asignado).
    /// </summary>
    public async Task<AccesoUsuario> CargarAccesoAsync(
        Usuario usuario,
        CancellationToken cancellationToken)
    {
        if (!usuario.EstaActivo)
            throw new ForbiddenException("El usuario está inactivo.");

        // Un usuario tiene como máximo un empleado (1:1). Puede no tener (ej. administrador interno).
        var empleado = await _empleados.GetByUsuarioIdAsync(usuario.UsuarioId, cancellationToken);

        if (empleado is null && await _empleados.UsuarioAsignadoAsync(usuario.UsuarioId, null, cancellationToken))
            throw new ForbiddenException("El empleado ligado a este usuario fue dado de baja.");

        // La empresa debe existir y estar activa (F009). Sin empleado cuenta la empresa de la cuenta.
        var empresaId = empleado?.EmpresaId ?? usuario.EmpresaId;

        if (empresaId is not null)
        {
            var empresa = await _empresas.GetByIdAsync(empresaId.Value, cancellationToken)
                ?? throw new ForbiddenException("La empresa del empleado fue dada de baja.");

            if (!empresa.Activo)
                throw new ForbiddenException("La empresa está inactiva. Pide a la plataforma que la reactive.");
        }

        var roles = await _roles.GetActivosByUsuarioAsync(usuario.UsuarioId, empleado?.EmpresaId, cancellationToken);

        var privilegios = await _privilegios.GetClavesActivasByRolesAsync(
            roles.Select(r => r.RolId).ToList(), cancellationToken);

        return new AccesoUsuario(empleado, roles, privilegios);
    }

    public async Task<(PerfilUsuarioDto Perfil, Empleado? Empleado)> ConstruirAsync(
        Usuario usuario,
        CancellationToken cancellationToken)
    {
        var acceso = await CargarAccesoAsync(usuario, cancellationToken);

        var empleadoDto = acceso.Empleado is null
            ? null
            : await _mapper.Map<EmpleadoDto>(acceso.Empleado).ConUrlsAsync(_storage, cancellationToken);

        var perfil = new PerfilUsuarioDto(
            _mapper.Map<UsuarioDto>(usuario),
            empleadoDto,
            acceso.Roles.Select(r => r.Nombre).ToList(),
            acceso.Privilegios,
            acceso.VersionPrivilegios);

        return (perfil, acceso.Empleado);
    }
}
