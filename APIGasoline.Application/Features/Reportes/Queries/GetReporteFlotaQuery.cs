using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Common.Fechas;
using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Features.Auditoria.Common;
using APIGasoline.Application.Features.Reportes.Common;
using APIGasoline.Application.Features.Reportes.DTOs;
using APIGasoline.Domain.Interfaces;
using APIGasoline.Application.Common.Messaging;
using MediatR;

namespace APIGasoline.Application.Features.Reportes.Queries;

/// <summary>
/// Reporte de la flota (o de un carro): km, cargas, litros y dinero por carro en el periodo.
/// Es parte del módulo de auditoría: usa el privilegio auditoria.ver y las mismas reglas de empresa
/// (solo la del token, salvo plataforma.multiempresa).
/// El periodo lo acota <see cref="PeriodoReporte"/>: sin fechas es el último mes y el máximo es de 366 días (F012).
/// </summary>
/// <param name="Formato">
/// H-33: para qué es el reporte. Decide el tope de cargas del detalle (PDF 5,000; Excel y vista previa 50,000),
/// que se aplica en la consulta: con más cargas se responde 400 sin cargarlas todas.
/// </param>
public sealed record GetReporteFlotaQuery(Guid? EmpresaId, Guid? CarroId, DateTime? Desde, DateTime? Hasta, FormatoReporte? Formato = null) : IQuery<ReporteFlotaDto>;

internal sealed class GetReporteFlotaQueryHandler : IQueryHandler<GetReporteFlotaQuery, ReporteFlotaDto>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IDateTimeProvider _reloj;

    public GetReporteFlotaQueryHandler(IUnitOfWork unitOfWork, IUsuarioActual usuarioActual, IDateTimeProvider reloj)
    {
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _reloj = reloj;
    }

    public async Task<ReporteFlotaDto> Handle(GetReporteFlotaQuery request, CancellationToken cancellationToken)
    {
        var empresaId = await PermisosAuditoria.ResolverEmpresaAsync(_usuarioActual, request.EmpresaId, cancellationToken);

        var (desde, hasta) = PeriodoReporte.Resolver(request.Desde, request.Hasta, _reloj.UtcNow);

        var repositorio = _unitOfWork.ReportesFlota;

        var carros = await repositorio.GetCarrosAsync(empresaId, request.CarroId, cancellationToken);
        if (request.CarroId is not null && carros.Count == 0)
            throw new NotFoundException("No se encontró el vehículo en tu empresa.");

        var viajes = await repositorio.GetViajesPorCarroAsync(empresaId, request.CarroId, desde, hasta, cancellationToken);
        var cargas = await repositorio.GetCargasPorCarroAsync(empresaId, request.CarroId, desde, hasta, cancellationToken);
        var kmGps = await repositorio.GetKmGpsPorCarroAsync(empresaId, request.CarroId, desde, hasta, cancellationToken);
        var (maxFilas, nombreFormato) = request.Formato == FormatoReporte.Pdf
            ? (PeriodoReporte.MaxFilasPdf, "PDF")
            : (PeriodoReporte.MaxFilasExcel, request.Formato == FormatoReporte.Excel ? "Excel" : "reporte");

        var detalleCargas = await repositorio.GetDetalleCargasAsync(empresaId, request.CarroId, desde, hasta, maxFilas, cancellationToken);
        PeriodoReporte.ValidarFilas(detalleCargas.Count, maxFilas, nombreFormato);

        var empresa = empresaId is null
            ? "Todas las empresas"
            : await repositorio.GetNombreEmpresaAsync(empresaId.Value, cancellationToken) ?? "Empresa";

        return ReporteFlotaCalculo.Armar(
            empresaId,
            empresa,
            request.CarroId,
            desde,
            hasta,
            _reloj.UtcNow,
            carros,
            viajes,
            cargas,
            kmGps,
            detalleCargas) with { PeriodoPorDefecto = PeriodoReporte.UsaPeriodoPorDefecto(request.Desde) };
    }
}

/// <summary>El mismo reporte, como archivo PDF o Excel listo para descargar.</summary>
public sealed record GetReporteFlotaArchivoQuery(Guid? EmpresaId, Guid? CarroId, DateTime? Desde, DateTime? Hasta, FormatoReporte Formato)
    : IQuery<ArchivoReporte>;

internal sealed class GetReporteFlotaArchivoQueryHandler : IQueryHandler<GetReporteFlotaArchivoQuery, ArchivoReporte>
{
    private readonly ISender _sender;
    private readonly IReportePdfGenerator _pdf;
    private readonly IReporteExcelGenerator _excel;

    public GetReporteFlotaArchivoQueryHandler(ISender sender, IReportePdfGenerator pdf, IReporteExcelGenerator excel)
    {
        _sender = sender;
        _pdf = pdf;
        _excel = excel;
    }

    public async Task<ArchivoReporte> Handle(GetReporteFlotaArchivoQuery request, CancellationToken cancellationToken)
    {
        var reporte = await _sender.Send(
            new GetReporteFlotaQuery(request.EmpresaId, request.CarroId, request.Desde, request.Hasta, request.Formato),
            cancellationToken);

        var nombre = NombreArchivo(reporte);
        return request.Formato switch
        {
            FormatoReporte.Excel => new ArchivoReporte(
                _excel.Generar(reporte),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                nombre + ".xlsx"),
            _ => new ArchivoReporte(_pdf.Generar(reporte), "application/pdf", nombre + ".pdf"),
        };
    }

    /// <summary>"reporte-flota_2026-10-01_2026-10-31" o "reporte-ABC-123-A_2026-10-01_2026-10-31".</summary>
    private static string NombreArchivo(ReporteFlotaDto reporte)
    {
        var alcance = reporte.CarroId is not null && reporte.Carros.Count == 1
            ? $"reporte-{reporte.Carros[0].Placas}"
            : "reporte-flota";
        // H-09: el nombre del archivo con los días de México, no los de UTC
        var periodo = $"{ZonaNegocio.DeUtcALocal(reporte.Desde):yyyy-MM-dd}_{ZonaNegocio.DeUtcALocal(reporte.Hasta):yyyy-MM-dd}";

        var nombre = $"{alcance}_{periodo}";
        return new string(nombre.Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' ? ch : '-').ToArray());
    }
}
