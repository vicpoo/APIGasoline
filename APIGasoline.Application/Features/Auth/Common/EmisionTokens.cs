using APIGasoline.Application.Common.Fechas;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Features.Auth.Common;

/// <summary>Arma el JWT de acceso de una sesión (lo comparten el login y la renovación).</summary>
internal static class EmisionTokens
{
    public static TokenGenerado GenerarAcceso(
        IJwtTokenGenerator jwtTokenGenerator,
        Usuario usuario,
        Empleado? empleado,
        IReadOnlyList<string> roles,
        SesionUsuario sesion)
        => jwtTokenGenerator.Generar(new TokenUsuario(
            usuario.UsuarioId,
            usuario.Email,
            empleado?.EmpleadoId,
            empleado?.EmpresaId,
            roles,
            sesion.SesionUsuarioId,
            OrigenDe(sesion.Plataforma)));

    /// <summary>
    /// H-16: el origen de la auditoría sale de la plataforma con la que se abrió la sesión (android/ios =
    /// móvil, web = web), no de un encabezado que el cliente cambia en cada petición.
    /// </summary>
    public static OrigenAuditoria? OrigenDe(PlataformaDispositivo? plataforma) => plataforma switch
    {
        PlataformaDispositivo.Android or PlataformaDispositivo.Ios => OrigenAuditoria.Movil,
        PlataformaDispositivo.Web => OrigenAuditoria.Web,
        _ => null,
    };

    /// <summary>H-09: la BD ya guarda UTC; solo asegura Kind = Utc para que el JSON lleve "Z".</summary>
    public static DateTime AUtc(DateTime fecha) => ZonaNegocio.ComoUtc(fecha);
}
