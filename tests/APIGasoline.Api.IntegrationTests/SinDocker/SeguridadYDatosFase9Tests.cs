using System.Security.Claims;
using System.Security.Cryptography;
using APIGasoline.Api.IntegrationTests.Infraestructura;
using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Security;
using APIGasoline.Application.Features.Auth.Common;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;
using APIGasoline.Infrastructure.Auditoria;
using APIGasoline.Infrastructure.Mantenimiento;
using APIGasoline.Infrastructure.Persistence;
using APIGasoline.Infrastructure.Security;
using APIGasoline.Infrastructure.Storage;
using APIGasoline.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace APIGasoline.Api.IntegrationTests.SinDocker;

/// <summary>Fase 9: login (H-15), origen de auditoría (H-16), modelo de datos (H-31, H-32, H-33) y archivos (H-30).</summary>
public sealed class SeguridadYDatosFase9Tests(ApiSinBaseDatosFactory factory) : IClassFixture<ApiSinBaseDatosFactory>
{
    private const string Correo = "operador@ejemplo.com";
    private readonly Reloj _reloj = new(new DateTime(2026, 12, 2, 12, 0, 0));

    // ---------- H-15: pausa por cuenta ----------

    [Fact]
    public void Despues_de_5_fallos_la_cuenta_se_pausa_y_cada_fallo_duplica_la_pausa()
    {
        var intentos = Intentos();

        for (var i = 0; i < 4; i++)
            intentos.RegistrarFallo(Correo);
        Assert.Null(intentos.PausaRestante(Correo));

        intentos.RegistrarFallo(Correo);
        Assert.Equal(TimeSpan.FromSeconds(30), intentos.PausaRestante(Correo));

        intentos.RegistrarFallo(Correo);
        Assert.Equal(TimeSpan.FromSeconds(60), intentos.PausaRestante(Correo));

        _reloj.Ahora = _reloj.Ahora.AddSeconds(61);
        Assert.Null(intentos.PausaRestante(Correo));
    }

    [Fact]
    public void La_pausa_no_pasa_de_15_minutos_y_un_login_correcto_la_reinicia()
    {
        var intentos = Intentos();
        for (var i = 0; i < 30; i++)
            intentos.RegistrarFallo(" OPERADOR@ejemplo.com ");

        Assert.Equal(TimeSpan.FromMinutes(15), intentos.PausaRestante(Correo));

        intentos.RegistrarExito(Correo);
        Assert.Null(intentos.PausaRestante(Correo));
    }

    [Fact]
    public void Con_la_cuenta_en_pausa_ni_la_contrasena_correcta_entra_y_responde_429()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var usuario = Usuario.Crear(Correo, hasher.Hash("Correcta123"));
        var intentos = Intentos();
        var validador = new ValidadorCredenciales(hasher, intentos);

        for (var i = 0; i < 5; i++)
            Assert.Throws<UnauthorizedException>(() => validador.Exigir(Correo, "Incorrecta1", usuario));

        var pausa = Assert.Throws<DemasiadosIntentosException>(() => validador.Exigir(Correo, "Correcta123", usuario));
        Assert.Equal(TimeSpan.FromSeconds(30), pausa.ReintentarEn);
    }

    [Fact]
    public void Un_correo_que_no_existe_tambien_se_pausa_para_no_revelar_cuales_existen()
    {
        var validador = new ValidadorCredenciales(new Pbkdf2PasswordHasher(), Intentos());

        for (var i = 0; i < 5; i++)
            Assert.Throws<UnauthorizedException>(() => validador.Exigir("nadie@ejemplo.com", "x", null));

        Assert.Throws<DemasiadosIntentosException>(() => validador.Exigir("nadie@ejemplo.com", "x", null));
    }

    [Fact]
    public void Un_hash_con_menos_iteraciones_se_renueva_al_iniciar_sesion()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var viejo = HashConIteraciones("Correcta123", 100_000);
        var usuario = Usuario.Crear(Correo, viejo);

        Assert.True(hasher.NecesitaRehash(viejo));
        new ValidadorCredenciales(hasher, Intentos()).Exigir(Correo, "Correcta123", usuario);

        Assert.NotEqual(viejo, usuario.PasswordHash);
        Assert.StartsWith("PBKDF2-SHA256$600000$", usuario.PasswordHash);
        Assert.False(hasher.NecesitaRehash(usuario.PasswordHash));
        Assert.True(hasher.Verify("Correcta123", usuario.PasswordHash));
    }

    // ---------- H-16: origen de la auditoría ----------

    [Fact]
    public void El_origen_sale_de_la_sesion_aunque_el_encabezado_diga_otra_cosa()
    {
        var usuario = UsuarioActualCon(claimOrigen: "movil", encabezado: "web");

        Assert.Equal(OrigenAuditoria.Movil, usuario.Origen);
    }

    [Fact]
    public void Sin_origen_en_el_token_se_usa_el_encabezado_como_dato_informativo()
        => Assert.Equal(OrigenAuditoria.Movil, UsuarioActualCon(claimOrigen: null, encabezado: "movil").Origen);

    [Fact]
    public void Sin_peticion_el_origen_es_el_sistema()
        => Assert.Equal(OrigenAuditoria.Sistema, new UsuarioActual(new HttpContextAccessor()).Origen);

    // ---------- H-31, H-32, H-33: modelo de datos ----------

    [Theory]
    [InlineData(typeof(Viaje))]
    [InlineData(typeof(CargaCombustible))]
    [InlineData(typeof(SolicitudReserva))]
    public void Viaje_carga_y_solicitud_tienen_rowversion(Type entidad)
    {
        var version = Modelo().FindEntityType(entidad)!.FindProperty(TiposSql.PropiedadVersion);

        Assert.NotNull(version);
        Assert.True(version!.IsConcurrencyToken);
        Assert.Equal("rowversion", version.GetColumnType());
    }

    [Theory]
    [InlineData(typeof(UsuarioRol))]
    [InlineData(typeof(RolPrivilegio))]
    public void Las_asignaciones_de_roles_no_se_borran_en_cascada(Type entidad)
        => Assert.All(Modelo().FindEntityType(entidad)!.GetForeignKeys(), fk => Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior));

    [Theory]
    [InlineData("ix_viaje_empresa_id_estado_fecha_inicio")]
    [InlineData("ix_viaje_empresa_id_empleado_operador_id_fecha_inicio")]
    [InlineData("ix_solicitud_reserva_empresa_id_estado_fecha_solicitud")]
    [InlineData("ix_carga_combustible_empresa_id_fecha_carga")]
    [InlineData("ix_auditoria_evento_fecha_hora")]
    public void Existen_los_indices_de_las_consultas_frecuentes(string indice)
        => Assert.Contains(Modelo().GetEntityTypes().SelectMany(e => e.GetIndexes()), i => i.GetDatabaseName() == indice);

    [Theory]
    [InlineData("password_hash", true)]
    [InlineData("token_cifrado", true)]
    [InlineData("api_key", true)]
    [InlineData("placas", false)]
    [InlineData("clave", false)]
    public void La_auditoria_oculta_lo_que_parece_un_secreto(string columna, bool oculta)
        => Assert.Equal(oculta, AuditoriaInterceptor.EsSensible(columna));

    [Fact]
    public async Task El_borrado_por_lotes_sigue_hasta_que_queda_un_lote_incompleto()
    {
        var restantes = 2500;
        var llamadas = 0;

        var total = await BorradoPorLotes.EjecutarAsync((lote, _) =>
        {
            llamadas++;
            var borradas = Math.Min(lote, restantes);
            restantes -= borradas;
            return Task.FromResult(borradas);
        }, 1000, CancellationToken.None);

        Assert.Equal(2500, total);
        Assert.Equal(3, llamadas);
    }

    [Fact]
    public void Los_ids_se_parten_en_lotes_de_1000_para_no_pasar_los_2100_parametros()
        => Assert.Equal([1000, 1000, 500], LotesSql.De(Enumerable.Range(0, 2500).Select(_ => Guid.NewGuid())).Select(l => l.Count));

    // ---------- H-30c ----------

    [Theory]
    [InlineData(false, null, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    public void Las_URLs_publicas_tienen_su_propio_HTTPS(bool interno, bool? publico, bool esperado)
        => Assert.Equal(esperado, new MinioSettings { UseSsl = interno, PublicUseSsl = publico }.PublicUseSslEfectivo);

    private IntentosLoginEnMemoria Intentos()
        => new(new MemoryCache(new MemoryCacheOptions()), new BloqueoCuentaSettings(), _reloj);

    private Microsoft.EntityFrameworkCore.Metadata.IModel Modelo()
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<AppDbContext>().Model;
    }

    private static UsuarioActual UsuarioActualCon(string? claimOrigen, string encabezado)
    {
        var claims = new List<Claim> { new("sub", Guid.NewGuid().ToString()) };
        if (claimOrigen is not null)
            claims.Add(new Claim("origen", claimOrigen));

        var contexto = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer")) };
        contexto.Request.Headers[UsuarioActual.HeaderOrigen] = encabezado;

        return new UsuarioActual(new HttpContextAccessor { HttpContext = contexto });
    }

    private static string HashConIteraciones(string password, int iteraciones)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var llave = Rfc2898DeriveBytes.Pbkdf2(password, salt, iteraciones, HashAlgorithmName.SHA256, 32);
        return $"PBKDF2-SHA256${iteraciones}${Convert.ToBase64String(salt)}${Convert.ToBase64String(llave)}";
    }

    private sealed class Reloj(DateTime ahora) : IDateTimeProvider
    {
        public DateTime Ahora { get; set; } = ahora;

        public DateTime UtcNow => Ahora;
    }
}
