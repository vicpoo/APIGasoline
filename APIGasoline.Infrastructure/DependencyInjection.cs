using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Outbox;
using APIGasoline.Application.Common.Sesiones;
using APIGasoline.Application.Features.Auditoria.Common;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Infrastructure.Auditoria;
using APIGasoline.Infrastructure.Authentication;
using APIGasoline.Infrastructure.Outbox;
using APIGasoline.Infrastructure.Persistence;
using APIGasoline.Infrastructure.Push;
using APIGasoline.Infrastructure.Security;
using APIGasoline.Infrastructure.Services;
using APIGasoline.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using APIGasoline.Infrastructure.Mantenimiento;
using APIGasoline.Application.Features.Reportes.Common;
using APIGasoline.Infrastructure.Reportes;
using Microsoft.AspNetCore.DataProtection;

namespace APIGasoline.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString, JwtSettings jwtSettings, SesionesSettings sesionesSettings, MinioSettings minioSettings, OutboxSettings outboxSettings, PushSettings pushSettings, string? connectionStringMigraciones = null)
    {
        // Auditoría: el interceptor agrega un auditoria_evento por cada cambio en el mismo SaveChanges.
        // Requiere que la API registre IUsuarioActual (usuario del token).
        services.AddScoped<IContextoAuditoria, ContextoAuditoria>();
        services.AddScoped<AuditoriaInterceptor>();

        // Aislamiento entre empresas: el filtro global de AppDbContext limita las lecturas y este
        // guardián las escrituras (va ANTES que la auditoría: si rechaza, no se registra nada).
        services.AddScoped<AislamientoEmpresaInterceptor>();

        // Row-Level Security: cada conexión le dice a SQL Server de qué empresa es la petición
        services.AddScoped<ContextoSesionSqlInterceptor>();

        // SQL Server. Los Guid se guardan como binary(16) en orden RFC 4122 (ver AppDbContext.ConfigureConventions).
        // Sin EnableRetryOnFailure: la API abre transacciones manuales (IUnitOfWork.EjecutarEnTransaccionAsync)
        // y la estrategia de reintentos de EF no las permite.
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
            options
                .UseSqlServer(connectionString)
                .AddInterceptors(
                    serviceProvider.GetRequiredService<ContextoSesionSqlInterceptor>(),
                    serviceProvider.GetRequiredService<AislamientoEmpresaInterceptor>(),
                    serviceProvider.GetRequiredService<AuditoriaInterceptor>()));

        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // H-12: los handlers migrados reciben solo lo que usan. IUnidadDeTrabajo y cada repositorio salen de la
        // MISMA unidad de trabajo del scope: comparten el DbContext, los cambios pendientes y la transacción.
        services.AddScoped<IUnidadDeTrabajo>(sp => sp.GetRequiredService<IUnitOfWork>());
        foreach (var repositorio in typeof(IUnitOfWork).GetProperties())
        {
            services.AddScoped(repositorio.PropertyType, sp => repositorio.GetValue(sp.GetRequiredService<IUnitOfWork>())!);
        }
        // Migraciones: con "ConnectionStrings:Migraciones" usan su propio login (F013); si no, el de la API
        services.AddScoped<IMigradorBaseDatos>(sp => new MigradorBaseDatos(sp.GetRequiredService<AppDbContext>(), connectionStringMigraciones));
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddSingleton<IEsperaReintentos, EsperaReintentosExponencial>();

        // Seguridad
        jwtSettings.Validar();
        services.AddSingleton(jwtSettings);
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();

        // Sesiones largas con refresh tokens (rotación + revocación) y limpieza periódica de las viejas
        sesionesSettings.Validar();
        services.AddSingleton(sesionesSettings);
        services.AddHostedService<LimpiezaSesionesWorker>();

        // H-02: el refresh vigente se guarda cifrado para repetir una renovación cuya respuesta se perdió
        var dataProtection = services.AddDataProtection().SetApplicationName("APIGasoline");
        if (!string.IsNullOrWhiteSpace(sesionesSettings.DirectorioLlaves))
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(sesionesSettings.DirectorioLlaves));
        services.AddSingleton<ICifradoTokens, CifradoTokensDataProtection>();

        // Autorización basada en permisos: privilegios efectivos del usuario (BD + caché corta)
        services.AddMemoryCache();
        services.AddScoped<IConsultaPrivilegios, ConsultaPrivilegios>();

        // H-15: pausa progresiva por cuenta tras contraseñas incorrectas
        services.AddSingleton<IIntentosLogin, IntentosLoginEnMemoria>();

        // Almacenamiento de archivos (MinIO). En BD solo se guarda la llave del archivo.
        minioSettings.Validar();
        services.AddSingleton(minioSettings);
        services.AddSingleton<MinioFileStorageService>();
        services.AddSingleton<IFileStorageService>(sp => sp.GetRequiredService<MinioFileStorageService>());
        services.AddHostedService<MinioBucketInitializer>();

        // H-30a: qué archivos siguen en uso (borrado diferido) y conciliación periódica bucket contra BD
        services.AddScoped<IReferenciasArchivo, ReferenciasArchivo>();
        services.AddHostedService<ConciliacionArchivosWorker>();

        // H-32: purga por lotes del outbox procesado y de las notificaciones leídas viejas
        services.TryAddSingleton(new RetencionSettings());
        services.AddHostedService<RetencionDatosWorker>();

        // Notificaciones push con patrón Outbox. El proveedor se elige en Push:Proveedor:
        // "NoOp" (simulado, para desarrollo y pruebas) o "Firebase" (envío real con FCM).
        outboxSettings.Validar();
        services.AddSingleton(outboxSettings);

        pushSettings.Validar();
        services.AddSingleton(pushSettings);

        if (pushSettings.UsaFirebase)
            services.AddSingleton<IPushNotificationService, FirebasePushService>();
        else
            services.AddSingleton<IPushNotificationService, NoOpPushService>();
        services.AddHostedService<OutboxWorker>();

        // Reportes de la flota (PDF y Excel). Sin estado: una instancia para toda la app
        services.AddSingleton<IReportePdfGenerator, ReportePdfGenerator>();
        services.AddSingleton<IReporteExcelGenerator, ReporteExcelGenerator>();

        return services;
    }
}
