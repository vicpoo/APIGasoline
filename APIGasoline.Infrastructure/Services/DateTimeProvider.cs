using APIGasoline.Application.Common.Interfaces;

namespace APIGasoline.Infrastructure.Services;

internal sealed class DateTimeProvider : IDateTimeProvider
{
    // H-09: UTC, igual que SYSUTCDATETIME() de SQL Server (los defaults de fecha de la BD). No depende de la
    // zona horaria del contenedor.
    public DateTime UtcNow => DateTime.UtcNow;
}
