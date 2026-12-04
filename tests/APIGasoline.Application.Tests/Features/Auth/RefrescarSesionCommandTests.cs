using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Sesiones;
using APIGasoline.Application.Features.Auth.Commands;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Domain.Exceptions;
using Microsoft.Extensions.Logging.Abstractions;

namespace APIGasoline.Application.Tests.Features.Auth;

/// <summary>
/// POST /api/auth/refresh: rotación del refresh token, detección de reuso (robo), reintento de la última
/// rotación dentro del periodo de gracia (H-02), códigos de los 401 y nueva validación del usuario.
/// </summary>
public class RefrescarSesionCommandTests
{
    private static readonly DateTime Inicio = new(2026, 11, 6, 12, 0, 0, DateTimeKind.Local);
    private static readonly SesionesSettings Settings = new();

    private readonly RelojFijo _reloj = new(Inicio);
    private readonly JwtFalso _jwt = new();
    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly CifradoFalso _cifrado = new();
    private readonly RefrescarSesionCommandHandler _handler;

    public RefrescarSesionCommandTests()
    {
        _handler = new RefrescarSesionCommandHandler(
            _uow, _uow.Sesiones, _uow.Usuarios, ServiciosConRepositorios.Perfiles(_uow),
            _jwt, _reloj, Settings, _cifrado, NullLogger<RefrescarSesionCommandHandler>.Instance);
    }

    [Fact]
    public async Task Refrescar_TokenVigente_RotaYDevuelveTokensNuevos()
    {
        var (sesion, token) = SesionDe(UsuarioActivo());
        _reloj.UtcNow = Inicio.AddDays(5);

        var resultado = await Refrescar(token);

        Assert.NotEqual(token, resultado.RefreshToken);
        Assert.Equal(TokenRefresh.Hash(resultado.RefreshToken), sesion.TokenHash);
        Assert.Equal(TokenRefresh.Hash(token), sesion.TokenHashAnterior);
        Assert.Equal(sesion.SesionUsuarioId, resultado.SesionId);
        Assert.Equal(sesion.SesionUsuarioId, _jwt.Ultimo!.SesionId);
        Assert.Equal(Inicio.AddDays(5) + Settings.DuracionRefresh, sesion.ExpiraEn);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Refrescar_ConElTokenNuevo_VuelveARotar()
    {
        var (sesion, token) = SesionDe(UsuarioActivo());

        var primera = await Refrescar(token);
        _reloj.UtcNow = Inicio.AddHours(1);
        var segunda = await Refrescar(primera.RefreshToken);

        Assert.Equal(TokenRefresh.Hash(segunda.RefreshToken), sesion.TokenHash);
        Assert.False(sesion.EstaRevocada);
    }

    [Fact]
    public async Task Refrescar_TokenDesconocido_Lanza401()
    {
        SesionDe(UsuarioActivo());

        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar("token-que-no-existe"));

        Assert.Equal(CodigosError.SesionInvalida, ex.Codigo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Refrescar_TokenVacio_Lanza401(string token)
    {
        await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar(token));
    }

    [Fact]
    public async Task Refrescar_TokenAnteriorFueraDeLaGracia_CierraLaSesionCompleta()
    {
        var (sesion, robado) = SesionDe(UsuarioActivo());
        var renovado = await Refrescar(robado); // el dueño renueva
        _reloj.UtcNow = Inicio.AddMinutes(10);     // el atacante usa el token viejo más tarde

        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar(robado));

        Assert.Equal(CodigosError.SesionRevocada, ex.Codigo);
        Assert.True(sesion.EstaRevocada);
        Assert.Equal(MotivoRevocacionSesion.ReusoDetectado, sesion.MotivoRevocacion);
        Assert.Null(sesion.TokenCifrado);

        // El token "bueno" también deja de servir: hay que volver a iniciar sesión
        var bueno = await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar(renovado.RefreshToken));
        Assert.Equal(CodigosError.SesionRevocada, bueno.Codigo);
    }

    [Fact]
    public async Task Refrescar_TokenAnteriorDentroDeLaGracia_EntregaOtraVezElTokenVigente()
    {
        var (sesion, token) = SesionDe(UsuarioActivo());
        var renovado = await Refrescar(token);     // la respuesta se pierde en el camino
        _reloj.UtcNow = Inicio.AddSeconds(5);         // el celular repite con el token que tiene

        var reintento = await Refrescar(token);

        Assert.Equal(renovado.RefreshToken, reintento.RefreshToken);
        Assert.Equal(sesion.SesionUsuarioId, reintento.SesionId);
        Assert.False(sesion.EstaRevocada);
        Assert.Equal(1, _uow.Guardados); // no se volvió a rotar

        // El token entregado sigue sirviendo para la siguiente renovación
        _reloj.UtcNow = Inicio.AddHours(1);
        var siguiente = await Refrescar(reintento.RefreshToken);
        Assert.Equal(TokenRefresh.Hash(siguiente.RefreshToken), sesion.TokenHash);
    }

    [Fact]
    public async Task Refrescar_TokenAnteriorDentroDeLaGraciaSinPoderDescifrar_Lanza401YaRenovadaSinCerrar()
    {
        var (sesion, token) = SesionDe(UsuarioActivo());
        await Refrescar(token);
        _cifrado.Fallar = true; // por ejemplo, las llaves de cifrado cambiaron al reiniciar la API
        _reloj.UtcNow = Inicio.AddSeconds(5);

        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar(token));

        Assert.Equal(CodigosError.SesionYaRenovada, ex.Codigo);
        Assert.False(sesion.EstaRevocada);
    }

    [Fact]
    public async Task Refrescar_ReintentoDentroDeLaGraciaConElUsuarioDesactivado_CierraLaSesion()
    {
        var usuario = UsuarioActivo();
        var (sesion, token) = SesionDe(usuario);
        await Refrescar(token);
        usuario.Desactivar();
        _reloj.UtcNow = Inicio.AddSeconds(5);

        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar(token));

        Assert.Equal(CodigosError.SesionRevocada, ex.Codigo);
        Assert.Equal(MotivoRevocacionSesion.AccesoRevocado, sesion.MotivoRevocacion);
    }

    [Fact]
    public async Task Refrescar_SesionExpirada_Lanza401()
    {
        var (_, token) = SesionDe(UsuarioActivo());
        _reloj.UtcNow = Inicio + Settings.DuracionRefresh;

        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar(token));

        Assert.Equal(CodigosError.SesionInvalida, ex.Codigo);
    }

    [Fact]
    public async Task Refrescar_SesionCerrada_Lanza401()
    {
        var (sesion, token) = SesionDe(UsuarioActivo());
        sesion.Revocar(MotivoRevocacionSesion.CierreSesion, Inicio);

        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar(token));

        Assert.Equal(CodigosError.SesionRevocada, ex.Codigo);
    }

    [Fact]
    public async Task Refrescar_UsuarioDesactivado_CierraLaSesionYLanza401()
    {
        var usuario = UsuarioActivo();
        var (sesion, token) = SesionDe(usuario);
        usuario.Desactivar();

        await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar(token));

        Assert.Equal(MotivoRevocacionSesion.AccesoRevocado, sesion.MotivoRevocacion);
    }

    [Fact]
    public async Task Refrescar_UsuarioBorrado_CierraLaSesionYLanza401()
    {
        var usuario = UsuarioActivo();
        var (sesion, token) = SesionDe(usuario);
        _uow.Usuarios.Remove(usuario.UsuarioId);

        await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar(token));

        Assert.True(sesion.EstaRevocada);
    }

    [Fact]
    public async Task Refrescar_OtraPeticionGanoLaRotacion_RespondeConElTokenDeLaGanadora()
    {
        var usuario = UsuarioActivo();
        var (sesion, token) = SesionDe(usuario);
        var tokenGanador = TokenRefresh.Generar();

        // Al guardar, la BD ya tiene la rotación de la otra petición (con el mismo token)
        _uow.FallarAlGuardar = new ConflictoDeConcurrenciaException();
        _uow.AlFallarAlGuardar = () => ReemplazarEnBd(sesion, SesionRotadaPorOtra(usuario, token, tokenGanador));

        var resultado = await Refrescar(token);

        Assert.Equal(tokenGanador, resultado.RefreshToken);
    }

    [Fact]
    public async Task Refrescar_ChocaDosVeces_Lanza401YaRenovada()
    {
        var usuario = UsuarioActivo();
        var (sesion, token) = SesionDe(usuario);

        _uow.FallarAlGuardar = new ConflictoDeConcurrenciaException();
        _uow.AlFallarAlGuardar = () =>
        {
            ReemplazarEnBd(sesion, SesionSinRotar(usuario, token));
            _uow.FallarAlGuardar = new ConflictoDeConcurrenciaException();
        };

        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar(token));

        Assert.Equal(CodigosError.SesionYaRenovada, ex.Codigo);
    }

    [Fact]
    public async Task Refrescar_LlegaAlTopeAbsoluto_ExpiraAunqueSeUse()
    {
        var (sesion, token) = SesionDe(UsuarioActivo());

        for (var dia = 25; dia < Settings.RefreshMaxDias; dia += 25)
        {
            _reloj.UtcNow = Inicio.AddDays(dia);
            token = (await Refrescar(token)).RefreshToken;
        }

        Assert.Equal(sesion.ExpiraAbsolutaEn, sesion.ExpiraEn);
        _reloj.UtcNow = sesion.ExpiraAbsolutaEn;
        await Assert.ThrowsAsync<UnauthorizedException>(() => Refrescar(token));
    }

    private Task<Application.Features.Auth.DTOs.SesionTokensDto> Refrescar(string token)
        => _handler.Handle(new RefrescarSesionCommand(token), CancellationToken.None);

    private Usuario UsuarioActivo()
    {
        var usuario = Usuario.Crear("chofer@empresa.com", "hash");
        _uow.Usuarios[usuario.UsuarioId] = usuario;
        return usuario;
    }

    private SesionUsuario SesionSinRotar(Usuario usuario, string token)
        => SesionUsuario.Iniciar(
            usuario.UsuarioId, null, TokenRefresh.Hash(token), PlataformaDispositivo.Android, null, null, null,
            Inicio, Settings.DuracionRefresh, Settings.DuracionMaxima);

    private SesionUsuario SesionRotadaPorOtra(Usuario usuario, string token, string tokenGanador)
    {
        var sesion = SesionSinRotar(usuario, token);
        sesion.Rotar(TokenRefresh.Hash(tokenGanador), Inicio, Settings.DuracionRefresh, null, null, _cifrado.Cifrar(tokenGanador));
        return sesion;
    }

    private void ReemplazarEnBd(SesionUsuario anterior, SesionUsuario nueva)
    {
        _uow.Sesiones.Sesiones.Remove(anterior);
        _uow.Sesiones.Sesiones.Add(nueva);
    }

    private (SesionUsuario Sesion, string Token) SesionDe(Usuario usuario)
    {
        var token = TokenRefresh.Generar();
        var sesion = SesionUsuario.Iniciar(
            usuario.UsuarioId, null, TokenRefresh.Hash(token), PlataformaDispositivo.Android, null, null, null,
            Inicio, Settings.DuracionRefresh, Settings.DuracionMaxima);

        _uow.Sesiones.Sesiones.Add(sesion);
        return (sesion, token);
    }
}
