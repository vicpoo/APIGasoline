using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Models;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.Carros.DTOs;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Carros.Commands;

/// <summary>
/// Sube (o reemplaza) la foto del vehículo. En la BD solo se guarda la llave del archivo.
/// </summary>
public sealed record SubirFotoVehiculoCommand(Guid CarroId, ArchivoEntrada Archivo) : ICommand<CarroDto>;

internal sealed class SubirFotoVehiculoCommandHandler : ICommandHandler<SubirFotoVehiculoCommand, CarroDto>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _storage;
    private readonly IDateTimeProvider _dateTime;

    public SubirFotoVehiculoCommandHandler(IUnitOfWork unitOfWork, IMapper mapper, IFileStorageService storage, IDateTimeProvider dateTime)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _storage = storage;
        _dateTime = dateTime;
    }

    public async Task<CarroDto> Handle(SubirFotoVehiculoCommand request, CancellationToken cancellationToken)
    {
        var extension = await ArchivoValidator.ValidarAsync(request.Archivo, TiposArchivo.Imagenes, "la foto del vehículo", cancellationToken);

        var carro = await _unitOfWork.Carros.GetByIdAsync(request.CarroId, cancellationToken)
            ?? throw new NotFoundException($"No existe un carro con el id {request.CarroId}.");

        var fotoAnterior = carro.FotoVehiculo;
        var llave = LlavesArchivo.FotoVehiculo(carro.EmpresaId, carro.CarroId, extension, Guid.NewGuid());

        // Sube el archivo y guarda la llave en una transacción (con compensación si falla)
        // La foto anterior se borra después del commit, con reintentos (H-30a, outbox en la misma transacción)
        await ArchivoTransaccion.SubirYGuardarAsync(_unitOfWork, _storage, request.Archivo, llave, async ct =>
        {
            carro.CambiarFotoVehiculo(llave); // el dominio valida la longitud
            await EliminacionArchivos.ProgramarAsync(_unitOfWork, carro.EmpresaId, carro.CarroId, fotoAnterior, _dateTime.UtcNow, ct);
        }, cancellationToken);

        return await _mapper.Map<CarroDto>(carro).ConUrlsAsync(_storage, cancellationToken);
    }
}
