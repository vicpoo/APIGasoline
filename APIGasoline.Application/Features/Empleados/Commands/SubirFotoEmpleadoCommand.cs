using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Models;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.Empleados.Common;
using APIGasoline.Application.Features.Empleados.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Empleados.Commands;

/// <summary>
/// Sube (o reemplaza) la foto de perfil o la licencia del empleado.
/// En la BD solo se guarda la llave del archivo.
/// </summary>
public sealed record SubirFotoEmpleadoCommand(Guid EmpleadoId, TipoFotoEmpleado Tipo, ArchivoEntrada Archivo) : ICommand<EmpleadoDto>, IRecursoPropio
{
    /// <summary>Sus propias fotos (perfil / licencia), o las de cualquiera con empleado.gestionar.</summary>
    public bool EsPropio(IUsuarioActual usuario)
        => EmpleadoId == usuario.EmpleadoId;

    public string PrivilegioParaOtros => Permisos.EmpleadoGestionar;
}

internal sealed class SubirFotoEmpleadoCommandHandler : ICommandHandler<SubirFotoEmpleadoCommand, EmpleadoDto>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _storage;
    private readonly IDateTimeProvider _dateTime;

    public SubirFotoEmpleadoCommandHandler(IUnitOfWork unitOfWork, IMapper mapper, IFileStorageService storage, IDateTimeProvider dateTime)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _storage = storage;
        _dateTime = dateTime;
    }

    public async Task<EmpleadoDto> Handle(SubirFotoEmpleadoCommand request, CancellationToken cancellationToken)
    {
        // La licencia puede ser foto o PDF; el perfil solo imagen
        var extension = request.Tipo == TipoFotoEmpleado.Licencia
            ? await ArchivoValidator.ValidarAsync(request.Archivo, TiposArchivo.ImagenesYPdf, "la licencia", cancellationToken)
            : await ArchivoValidator.ValidarAsync(request.Archivo, TiposArchivo.Imagenes, "la foto de perfil", cancellationToken);

        var empleado = await _unitOfWork.Empleados.GetByIdAsync(request.EmpleadoId, cancellationToken)
            ?? throw new NotFoundException($"No existe un empleado con el id {request.EmpleadoId}.");

        string? archivoAnterior;
        string llave;

        if (request.Tipo == TipoFotoEmpleado.Licencia)
        {
            archivoAnterior = empleado.FotoLicencia;
            llave = LlavesArchivo.FotoLicenciaEmpleado(empleado.EmpresaId, empleado.EmpleadoId, extension, Guid.NewGuid());
        }
        else
        {
            archivoAnterior = empleado.FotoPerfil;
            llave = LlavesArchivo.FotoPerfilEmpleado(empleado.EmpresaId, empleado.EmpleadoId, extension, Guid.NewGuid());
        }

        // Sube el archivo y guarda la llave en una transacción (con compensación si falla)
        // El archivo anterior se borra después del commit, con reintentos (H-30a, outbox en la misma transacción)
        await ArchivoTransaccion.SubirYGuardarAsync(_unitOfWork, _storage, request.Archivo, llave, async ct =>
        {
            if (request.Tipo == TipoFotoEmpleado.Licencia)
                empleado.CambiarFotoLicencia(llave, _dateTime.UtcNow); // HU-LOG-01: fecha de carga
            else
                empleado.CambiarFotoPerfil(llave);

            await EliminacionArchivos.ProgramarAsync(_unitOfWork, empleado.EmpresaId, empleado.EmpleadoId, archivoAnterior, _dateTime.UtcNow, ct);
        }, cancellationToken);

        return await _mapper.Map<EmpleadoDto>(empleado).ConUrlsAsync(_storage, cancellationToken);
    }
}
