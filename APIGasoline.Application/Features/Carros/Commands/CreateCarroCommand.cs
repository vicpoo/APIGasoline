using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Fechas;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Features.Carros.Common;
using APIGasoline.Application.Features.Carros.DTOs;
using APIGasoline.Application.Features.Viajes.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Interfaces;
using AutoMapper;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Carros.Commands;

/// <summary>
/// Crea el carro sin foto. La foto se sube después con <see cref="SubirFotoVehiculoCommand"/>
/// (PUT /api/carros/{id}/foto), porque la llave del archivo usa el id del carro.
/// H-06: acepta el UUID generado en el teléfono (<c>CarroId</c>, opcional). Si ya existe ese mismo carro
/// (la respuesta anterior se perdió), se regresa en lugar de responder 409 por las placas.
/// </summary>
public sealed record CreateCarroCommand(
    Guid EmpresaId,
    string Marca,
    string Modelo,
    int? Anio,
    string? Color,
    string Placas,
    decimal? CapacidadTanque,
    decimal KilometrajeActual,
    EstadoCarro Estado,
    TipoVehiculo TipoVehiculo = TipoVehiculo.Carro,
    DateTime? FechaEdicion = null,
    Guid? CarroId = null) : ICommand<CarroDto>;

internal sealed class CreateCarroCommandHandler : ICommandHandler<CreateCarroCommand, CarroDto>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IDateTimeProvider _dateTime;

    private readonly IFileStorageService _storage;

    public CreateCarroCommandHandler(IUnitOfWork unitOfWork, IMapper mapper, IDateTimeProvider dateTime, IFileStorageService storage)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _dateTime = dateTime;
        _storage = storage;
    }

    public async Task<CarroDto> Handle(CreateCarroCommand request, CancellationToken cancellationToken)
    {
        // Reintento: el carro ya se creó pero la respuesta no llegó al teléfono
        if (request.CarroId is { } carroId
            && await _unitOfWork.Carros.GetByIdAsync(carroId, cancellationToken) is { } existente)
        {
            ReintentoRegistro.ValidarCarro(existente, request.EmpresaId, request.Placas);
            return await _mapper.Map<CarroDto>(existente).ConUrlsAsync(_storage, cancellationToken);
        }

        // El dominio valida y normaliza los datos
        var carro = Carro.Crear(
            request.EmpresaId,
            request.Marca,
            request.Modelo,
            request.Anio,
            request.Color,
            request.Placas,
            null, // foto: se sube con SubirFotoVehiculoCommand
            request.CapacidadTanque,
            request.KilometrajeActual,
            ZonaNegocio.Hoy(_dateTime.UtcNow).Year, // H-09: el año en curso en México, no en UTC
            request.Estado,
            request.TipoVehiculo,
            request.CarroId);
        // Hora del alta: si después otro celular lo edita, se compara contra esta
        carro.RegistrarEdicion(Carro.NormalizarFechaEdicion(request.FechaEdicion, _dateTime.UtcNow));

        // Las empresas eliminadas (soft delete) no cuentan como existentes
        if (!await _unitOfWork.Empresas.ExistsAsync(carro.EmpresaId, cancellationToken))
            throw new NotFoundException($"No existe una empresa con el id {carro.EmpresaId}.");

        if (await _unitOfWork.Carros.GetIdPorPlacasAsync(carro.EmpresaId, carro.Placas, null, cancellationToken) is { } otroId)
            throw PlacasDuplicadas.Crear($"Ya existe un carro con las placas '{carro.Placas}' en la empresa.", otroId);

        await _unitOfWork.Carros.AddAsync(carro, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // CarroId y FechaAlta ya vienen asignados por la base de datos
        return _mapper.Map<CarroDto>(carro);
    }
}
