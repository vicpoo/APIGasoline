using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Storage;
using APIGasoline.Domain.Enums;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Viajes.Commands;

/// <summary>
/// Borra físicamente el viaje. No se permite mientras está en curso.
/// H-32: la BD borra en cascada sus puntos GPS, pausas y ruta procesada, que no generan evento propio; el
/// evento de auditoría del viaje dice cuántos se borraron. H-30a: sus fotos del tablero se borran de MinIO.
/// </summary>
public sealed record DeleteViajeCommand(Guid ViajeId) : ICommand;

internal sealed class DeleteViajeCommandHandler : ICommandHandler<DeleteViajeCommand>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IContextoAuditoria _auditoria;
    private readonly IDateTimeProvider _dateTime;

    public DeleteViajeCommandHandler(IUnitOfWork unitOfWork, IContextoAuditoria auditoria, IDateTimeProvider dateTime)
    {
        _unitOfWork = unitOfWork;
        _auditoria = auditoria;
        _dateTime = dateTime;
    }

    public async Task Handle(DeleteViajeCommand request, CancellationToken cancellationToken)
    {
        var viaje = await _unitOfWork.Viajes.GetByIdAsync(request.ViajeId, cancellationToken)
            ?? throw new NotFoundException($"No existe un viaje con el id {request.ViajeId}.");

        if (viaje.EstaEnCurso)
            throw new ConflictException("No se puede eliminar un viaje en curso. Finalízalo o interrúmpelo primero.");

        if (await _unitOfWork.CargasCombustible.ExistsByViajeAsync(viaje.ViajeId, cancellationToken))
            throw new ConflictException("No se puede eliminar el viaje porque tiene cargas de combustible registradas.");

        if (await _unitOfWork.RevisionesAuditoria.ExistsByViajeAsync(viaje.ViajeId, cancellationToken))
            throw new ConflictException("No se puede eliminar el viaje porque tiene revisiones de auditoría.");

        if (await _unitOfWork.CambiosEstatusCarro.ExistsByViajeAsync(viaje.ViajeId, cancellationToken))
            throw new ConflictException("No se puede eliminar el viaje porque aparece en la bitácora de estatus del carro.");

        var puntos = await _unitOfWork.PuntosRuta.ContarByViajeAsync(viaje.ViajeId, cancellationToken);
        var pausas = (await _unitOfWork.ViajePausas.GetByViajesAsync([viaje.ViajeId], cancellationToken)).Count;
        var conRuta = await _unitOfWork.RutasProcesadas.GetByViajeAsync(viaje.ViajeId, cancellationToken) is not null;

        _auditoria.Registrar(viaje.ViajeId, AccionAuditoria.Eliminar,
            $"Se borraron también {puntos} puntos GPS, {pausas} pausas{(conRuta ? " y la ruta procesada" : "")}.");

        var ahora = _dateTime.UtcNow;
        await EliminacionArchivos.ProgramarAsync(_unitOfWork, viaje.EmpresaId, viaje.ViajeId, viaje.FotoTableroInicial, ahora, cancellationToken);
        await EliminacionArchivos.ProgramarAsync(_unitOfWork, viaje.EmpresaId, viaje.ViajeId, viaje.FotoTableroFinal, ahora, cancellationToken);

        _unitOfWork.Viajes.Remove(viaje);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
