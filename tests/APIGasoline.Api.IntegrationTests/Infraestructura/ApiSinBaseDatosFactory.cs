using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace APIGasoline.Api.IntegrationTests.Infraestructura;

/// <summary>
/// La API completa en memoria SIN base de datos ni Docker: no migra, no siembra y no corre los workers.
/// Sirve para probar lo que responde la API antes de llegar a un handler (validación automática,
/// autenticación, formato de los errores). Una petición que llegue a la BD fallará.
/// </summary>
public sealed class ApiSinBaseDatosFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Pruebas");

        builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=127.0.0.1,1;Database=sin_bd;User Id=nadie;Password=nada;TrustServerCertificate=True;Connect Timeout=1");
        builder.UseSetting("Jwt:Key", "llave-solo-para-pruebas-sin-base-de-datos-0123456789-abcdef");
        builder.UseSetting("BaseDatos:MigrarAlIniciar", "false");
        builder.UseSetting("Seguridad:SembrarAlIniciar", "false");
        builder.UseSetting("LimiteAuth:Habilitado", "false");
        builder.UseSetting("Push:Proveedor", "NoOp");
        builder.UseSetting("Minio:Endpoint", "almacenamiento.falso:9000");
        builder.UseSetting("Minio:PublicEndpoint", "almacenamiento.falso:9000");
        builder.UseSetting("Minio:AccessKey", "falso");
        builder.UseSetting("Minio:SecretKey", "falso-falso");
        builder.UseSetting("Minio:Bucket", "pruebas");

        builder.ConfigureTestServices(servicios =>
        {
            // Sin BD ni MinIO: ningún trabajo en segundo plano (limpieza de sesiones, outbox, bucket)
            servicios.QuitarTodos<IHostedService>();
        });
    }
}
