using APIGasoline.Application.Features.Carros.Commands;
using APIGasoline.Application.Features.Carros.DTOs;
using APIGasoline.Application.Features.Carros.Queries;
using APIGasoline.Contracts.Archivos;
using APIGasoline.Contracts.Carros;
using APIGasoline.Domain.Enums;
using APIGasoline.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using APIGasoline.Application.Common.Security;
using APIGasoline.Authorization;

namespace APIGasoline.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class CarrosController : ControllerBase
{
    private readonly ISender _sender;

    public CarrosController(ISender sender)
    {
        _sender = sender;
    }

    /// <summary>
    /// Lista los carros. Filtros opcionales: ?empresaId=1 y/o ?estado=disponible
    /// </summary>
    [RequierePrivilegio(Permisos.CarroVer)]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CarroDto>>> GetAll(
        [FromQuery] Guid? empresaId,
        [FromQuery] EstadoCarro? estado,
        [FromQuery] int? pagina,
        [FromQuery] int? tamanoPagina,
        CancellationToken cancellationToken)
    {
        var carros = await _sender.Send(new GetCarrosQuery(empresaId, estado, pagina, tamanoPagina), cancellationToken);
        return this.OkPaginado(carros);
    }

    [RequierePrivilegio(Permisos.CarroVerDetalle, Permisos.ViajeRegistrar)]
    [HttpGet("{carroId:guid}")]
    public async Task<ActionResult<CarroDto>> GetById(Guid carroId, CancellationToken cancellationToken)
    {
        var carro = await _sender.Send(new GetCarroByIdQuery(carroId), cancellationToken);
        return Ok(carro);
    }

    [RequierePrivilegio(Permisos.CarroCrear)]
    [HttpPost]
    public async Task<ActionResult<CarroDto>> Create(CreateCarroRequest request, CancellationToken cancellationToken)
    {
        var command = new CreateCarroCommand(
            request.EmpresaId,
            request.Marca,
            request.Modelo,
            request.Anio,
            request.Color,
            request.Placas,
            request.CapacidadTanque,
            request.KilometrajeActual!.Value,
            request.Estado,
            request.TipoVehiculo,
            request.FechaEdicion,
            request.CarroId);

        var carro = await _sender.Send(command, cancellationToken);

        return CreatedAtAction(nameof(GetById), new { carroId = carro.CarroId }, carro);
    }

    [RequierePrivilegio(Permisos.CarroEditar)]
    [HttpPut("{carroId:guid}")]
    public async Task<ActionResult<CarroDto>> Update(Guid carroId, UpdateCarroRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateCarroCommand(
            carroId,
            request.EmpresaId,
            request.Marca,
            request.Modelo,
            request.Anio,
            request.Color,
            request.Placas,
            request.CapacidadTanque,
            request.KilometrajeActual!.Value,
            request.TipoVehiculo,
            request.FechaEdicion);

        var carro = await _sender.Send(command, cancellationToken);

        return Ok(carro);
    }

    /// <summary>
    /// Sube o reemplaza la foto del vehículo (multipart/form-data, campo "archivo": jpg, png o webp, máx. 5 MB).
    /// </summary>
    [RequierePrivilegio(Permisos.CarroEditar)]
    [HttpPut("{carroId:guid}/foto")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(FormFileExtensions.LimiteCuerpoBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = FormFileExtensions.LimiteCuerpoBytes)]
    public async Task<ActionResult<CarroDto>> SubirFoto(Guid carroId, [FromForm] SubirArchivoRequest request, CancellationToken cancellationToken)
    {
        await using var contenido = request.Archivo!.OpenReadStream();

        var carro = await _sender.Send(
            new SubirFotoVehiculoCommand(carroId, request.Archivo.ToArchivoEntrada(contenido)),
            cancellationToken);

        return Ok(carro);
    }

    [RequierePrivilegio(Permisos.CarroEditar)]
    [HttpDelete("{carroId:guid}/foto")]
    public async Task<IActionResult> EliminarFoto(Guid carroId, CancellationToken cancellationToken)
    {
        await _sender.Send(new EliminarFotoVehiculoCommand(carroId), cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// HU-AST-03: da de baja el carro (no lo borra; su historial se conserva).
    /// No se puede si está en uso. Las solicitudes pendientes del carro se cancelan.
    /// </summary>
    [RequierePrivilegio(Permisos.CarroEliminar)]
    [HttpPost("{carroId:guid}/baja")]
    public async Task<ActionResult<CarroDto>> DarDeBaja(Guid carroId, DarDeBajaCarroRequest request, CancellationToken cancellationToken)
    {
        var carro = await _sender.Send(new DarDeBajaCarroCommand(carroId, request.FechaBaja, request.Motivo!), cancellationToken);
        return Ok(carro);
    }

    /// <summary>
    /// Borra físicamente un carro sin historial (capturado por error). Para retirarlo de la flota usa /baja.
    /// </summary>
    [RequierePrivilegio(Permisos.CarroEliminar)]
    [HttpDelete("{carroId:guid}")]
    public async Task<IActionResult> Delete(Guid carroId, CancellationToken cancellationToken)
    {
        await _sender.Send(new DeleteCarroCommand(carroId), cancellationToken);
        return NoContent();
    }
}
