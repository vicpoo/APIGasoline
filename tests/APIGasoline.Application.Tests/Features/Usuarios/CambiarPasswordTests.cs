using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Features.Usuarios.Commands;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;

namespace APIGasoline.Application.Tests.Features.Usuarios;

/// <summary>
/// H-20: "contraseña actual incorrecta" responde 400 CONTRASENA_INCORRECTA. Con 401, un cliente con
/// renovación automática lo tomaba como sesión vencida y cerraba la sesión.
/// </summary>
public class CambiarPasswordTests
{
    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly HasherFalso _hasher = new();

    [Fact]
    public async Task La_contrasena_actual_incorrecta_es_400_y_no_401()
    {
        var usuario = Usuario.Crear("chofer@empresa.com", _hasher.Hash("Actual123"));
        _uow.Usuarios[usuario.UsuarioId] = usuario;
        var handler = new CambiarPasswordCommandHandler(_uow, _hasher, new UsuarioActualFalso(usuario.UsuarioId, null), new RelojFijo(new DateTime(2026, 12, 1, 10, 0, 0)));

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            handler.Handle(new CambiarPasswordCommand(usuario.UsuarioId, "NoEsLaActual1", "Nueva12345"), CancellationToken.None));

        Assert.Equal(CodigosError.ContrasenaIncorrecta, ex.Codigo);
        Assert.Equal(0, _uow.Guardados);
    }
}
