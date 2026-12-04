using APIGasoline.Application.Common.Storage;
using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Features.Empleados.Common;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Common.Messaging;

namespace APIGasoline.Application.Features.Empleados.Commands;

/// <summary>
/// Quita la foto de perfil o la licencia: limpia la llave en BD y después elimina el archivo.
/// </summary>
public sealed record EliminarFotoEmpleadoCommand(Guid EmpleadoId, TipoFotoEmpleado Tipo) : ICommand, IRecursoPropio
{
    /// <summary>Sus propias fotos, o las de cualquiera con empleado.gestionar.</summary>
    public bool EsPropio(IUsuarioActual usuario)
        => EmpleadoId == usuario.EmpleadoId;

    public string PrivilegioParaOtros => Permisos.EmpleadoGestionar;
}

internal sealed class EliminarFotoEmpleadoCommandHandler : ICommandHandler<EliminarFotoEmpleadoCommand>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _dateTime;

    public EliminarFotoEmpleadoCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTime)
    {
        _unitOfWork = unitOfWork;
        _dateTime = dateTime;
    }

    public async Task Handle(EliminarFotoEmpleadoCommand request, CancellationToken cancellationToken)
    {
        var empleado = await _unitOfWork.Empleados.GetByIdAsync(request.EmpleadoId, cancellationToken)
            ?? throw new NotFoundException($"No existe un empleado con el id {request.EmpleadoId}.");

        var archivo = request.Tipo == TipoFotoEmpleado.Licencia ? empleado.FotoLicencia : empleado.FotoPerfil;

        if (archivo is null)
            throw new NotFoundException(request.Tipo == TipoFotoEmpleado.Licencia
                ? "El empleado no tiene licencia registrada."
                : "El empleado no tiene foto de perfil.");

        if (request.Tipo == TipoFotoEmpleado.Licencia)
            empleado.CambiarFotoLicencia(null);
        else
            empleado.CambiarFotoPerfil(null);

        // H-30a: el archivo se borra después del commit, con reintentos (outbox)
        await EliminacionArchivos.ProgramarAsync(_unitOfWork, empleado.EmpresaId, empleado.EmpleadoId, archivo, _dateTime.UtcNow, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
