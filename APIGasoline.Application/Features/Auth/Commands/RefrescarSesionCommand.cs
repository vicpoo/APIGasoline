using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Sesiones;
using APIGasoline.Application.Features.Auth.Common;
using APIGasoline.Application.Features.Auth.DTOs;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Exceptions;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Common.Messaging;
using Microsoft.Extensions.Logging;

namespace APIGasoline.Application.Features.Auth.Commands;

/// <summary>
/// Renueva la sesión con el refresh token: devuelve un JWT de acceso nuevo y un refresh token nuevo.
///
/// Reglas de seguridad:
/// - Rotación: el refresh token usado deja de servir (el nuevo lo reemplaza).
/// - Reintento de la última rotación (H-02): si llega el token ANTERIOR dentro de Sesiones:GraciaReusoSegundos
///   (la respuesta con el nuevo se perdió o dos peticiones del mismo celular salieron juntas), se responde
///   200 con un JWT nuevo y el MISMO refresh vigente, sin rotar otra vez. El vigente se guarda cifrado.
/// - Reuso fuera de la gracia: alguien más tiene el token (robo) y se cierra la sesión completa.
/// - Se vuelve a validar que el usuario, su empleado y su empresa sigan activos.
/// Cada rechazo responde 401 con "codigo": SESION_INVALIDA, SESION_YA_RENOVADA o SESION_REVOCADA.
/// </summary>
public sealed record RefrescarSesionCommand(string RefreshToken, DatosClienteSesion? Cliente = null) : ICommand<SesionTokensDto>;

internal sealed class RefrescarSesionCommandHandler : ICommandHandler<RefrescarSesionCommand, SesionTokensDto>
{
    private const string MensajeSesionInvalida = "La sesión no es válida o ya expiró. Inicia sesión de nuevo.";
    private const string MensajeSesionRevocada = "La sesión se cerró. Inicia sesión de nuevo.";
    private const string MensajeSesionYaRenovada = "La sesión ya se renovó con otra petición. Usa el token más reciente.";

    private readonly IUnidadDeTrabajo _unidad;
    private readonly ISesionUsuarioRepository _sesionesUsuario;
    private readonly IUsuarioRepository _usuarios;
    private readonly PerfilUsuarioBuilder _perfiles;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly IDateTimeProvider _dateTime;
    private readonly SesionesSettings _sesiones;
    private readonly ICifradoTokens _cifrado;
    private readonly ILogger<RefrescarSesionCommandHandler> _logger;

    public RefrescarSesionCommandHandler(
        IUnidadDeTrabajo unidad,
        ISesionUsuarioRepository sesionesUsuario,
        IUsuarioRepository usuarios,
        PerfilUsuarioBuilder perfiles,
        IJwtTokenGenerator jwtTokenGenerator,
        IDateTimeProvider dateTime,
        SesionesSettings sesiones,
        ICifradoTokens cifrado,
        ILogger<RefrescarSesionCommandHandler> logger)
    {
        _unidad = unidad;
        _sesionesUsuario = sesionesUsuario;
        _usuarios = usuarios;
        _perfiles = perfiles;
        _jwtTokenGenerator = jwtTokenGenerator;
        _dateTime = dateTime;
        _sesiones = sesiones;
        _cifrado = cifrado;
        _logger = logger;
    }

    public async Task<SesionTokensDto> Handle(RefrescarSesionCommand request, CancellationToken cancellationToken)
    {
        if (!TokenRefresh.FormatoValido(request.RefreshToken))
            throw SesionInvalida();

        var ahora = _dateTime.UtcNow;
        var hash = TokenRefresh.Hash(request.RefreshToken.Trim());
        var cliente = request.Cliente ?? DatosClienteSesion.Vacio;

        // Si otra petición con el MISMO token gana la rotación un instante antes, se vuelve a leer la sesión
        // (una sola vez): ahora el token es el anterior y se responde como el reintento de esa rotación.
        for (var intento = 1; ; intento++)
        {
            var sesion = await _sesionesUsuario.GetByTokenHashAsync(hash, cancellationToken)
                ?? throw SesionInvalida();

            if (sesion.EsTokenAnterior(hash))
                return await RepetirRotacionAsync(sesion, hash, ahora, cancellationToken);

            if (!sesion.EstaActiva(ahora))
                throw sesion.EstaRevocada ? SesionRevocada() : SesionInvalida();

            var (usuario, acceso) = await ValidarAccesoAsync(sesion, ahora, cancellationToken);

            var nuevoRefreshToken = TokenRefresh.Generar();
            sesion.Rotar(
                TokenRefresh.Hash(nuevoRefreshToken),
                ahora,
                _sesiones.DuracionRefresh,
                cliente.Ip,
                cliente.UserAgent,
                _cifrado.Cifrar(nuevoRefreshToken));

            try
            {
                await _unidad.SaveChangesAsync(cancellationToken);
            }
            catch (ConflictoDeConcurrenciaException) when (intento == 1)
            {
                // token_hash es concurrency token: otra petición rotó primero. Los cambios ya se descartaron.
                continue;
            }
            catch (ConflictoDeConcurrenciaException)
            {
                throw SesionYaRenovada();
            }

            return Tokens(usuario, acceso, sesion, nuevoRefreshToken);
        }
    }

    /// <summary>
    /// Llegó un refresh token que ya había sido reemplazado.
    /// - Dentro de la gracia, con la sesión activa y el vigente guardado: se entrega otra vez el vigente.
    /// - Dentro de la gracia sin poder entregarlo (llaves de cifrado perdidas): 401 SESION_YA_RENOVADA, sin cerrar.
    /// - Fuera de la gracia: señal de robo, se cierra la sesión completa (401 SESION_REVOCADA).
    /// </summary>
    private async Task<SesionTokensDto> RepetirRotacionAsync(SesionUsuario sesion, string hash, DateTime ahora, CancellationToken cancellationToken)
    {
        if (sesion.EstaRevocada)
            throw SesionRevocada();

        if (!sesion.RotadaRecientemente(ahora, _sesiones.GraciaReuso))
        {
            _logger.LogWarning(
                "Reuso de refresh token detectado en la sesión {SesionId} del usuario {UsuarioId}: se cierra la sesión.",
                sesion.SesionUsuarioId, sesion.UsuarioId);

            await CerrarYRechazarAsync(sesion, MotivoRevocacionSesion.ReusoDetectado, ahora, MensajeSesionRevocada, cancellationToken);
        }

        var vigente = sesion.PuedeRepetirRotacion(hash, ahora, _sesiones.GraciaReuso)
            ? _cifrado.Descifrar(sesion.TokenCifrado!)
            : null;

        // El texto descifrado debe ser exactamente el token vigente (protege contra un valor alterado o viejo)
        if (vigente is null || !string.Equals(TokenRefresh.Hash(vigente), sesion.TokenHash, StringComparison.Ordinal))
            throw SesionYaRenovada();

        var (usuario, acceso) = await ValidarAccesoAsync(sesion, ahora, cancellationToken);

        _logger.LogInformation(
            "Reintento de renovación dentro de la gracia en la sesión {SesionId}: se entrega otra vez el token vigente.",
            sesion.SesionUsuarioId);

        return Tokens(usuario, acceso, sesion, vigente);
    }

    /// <summary>Mismas reglas que el login: usuario activo, empleado y empresa vigentes; roles actualizados.</summary>
    private async Task<(Usuario Usuario, AccesoUsuario Acceso)> ValidarAccesoAsync(SesionUsuario sesion, DateTime ahora, CancellationToken cancellationToken)
    {
        var usuario = await _usuarios.GetByIdAsync(sesion.UsuarioId, cancellationToken);

        if (usuario is null)
            await CerrarYRechazarAsync(sesion, MotivoRevocacionSesion.AccesoRevocado, ahora, MensajeSesionRevocada, cancellationToken);

        try
        {
            return (usuario!, await _perfiles.CargarAccesoAsync(usuario!, cancellationToken));
        }
        catch (ForbiddenException ex)
        {
            await CerrarYRechazarAsync(sesion, MotivoRevocacionSesion.AccesoRevocado, ahora, ex.Message, cancellationToken);
            throw; // inalcanzable: CerrarYRechazarAsync siempre lanza
        }
    }

    private SesionTokensDto Tokens(Usuario usuario, AccesoUsuario acceso, SesionUsuario sesion, string refreshToken)
    {
        var roles = acceso.Roles.Select(r => r.Nombre).ToList();
        var token = EmisionTokens.GenerarAcceso(_jwtTokenGenerator, usuario, acceso.Empleado, roles, sesion);

        return new SesionTokensDto(
            token.Token,
            "Bearer",
            token.ExpiraEnUtc,
            refreshToken,
            EmisionTokens.AUtc(sesion.ExpiraEn),
            sesion.SesionUsuarioId,
            acceso.VersionPrivilegios);
    }

    /// <summary>Cierra la sesión y responde 401 SESION_REVOCADA. Siempre lanza.</summary>
    private async Task CerrarYRechazarAsync(
        SesionUsuario sesion,
        MotivoRevocacionSesion motivo,
        DateTime ahora,
        string mensaje,
        CancellationToken cancellationToken)
    {
        sesion.Revocar(motivo, ahora);

        try
        {
            await _unidad.SaveChangesAsync(cancellationToken);
        }
        catch (ConflictoDeConcurrenciaException)
        {
            // Otra petición la modificó al mismo tiempo; el rechazo se mantiene
        }

        throw new UnauthorizedException(mensaje, CodigosError.SesionRevocada);
    }

    private static UnauthorizedException SesionInvalida() => new(MensajeSesionInvalida, CodigosError.SesionInvalida);

    private static UnauthorizedException SesionRevocada() => new(MensajeSesionRevocada, CodigosError.SesionRevocada);

    private static UnauthorizedException SesionYaRenovada() => new(MensajeSesionYaRenovada, CodigosError.SesionYaRenovada);
}
