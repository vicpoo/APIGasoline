using System.Reflection;
using Microsoft.AspNetCore.Mvc;

namespace APIGasoline.Architecture.Tests;

/// <summary>
/// H-21: los requests, los DTO y los parámetros de los controladores exponen enums del Domain, y los enums
/// viajan como texto ("enMantenimiento"). Renombrar un miembro en el dominio cambia el contrato y rompe la
/// app sin que nada lo avise. Esta prueba guarda la lista de valores que ven los clientes: si cambia, hay
/// que actualizarla aquí a propósito y avisar al equipo de la app (y anotarlo en el CHANGELOG).
/// </summary>
public sealed class ContratoEnumsTests
{
    [Fact]
    public void Los_valores_de_los_enums_del_contrato_no_cambian_sin_avisar()
    {
        var actuales = EnumsDelContrato()
            .SelectMany(e => Enum.GetNames(e).Select(n => $"{e.Name}.{n}"))
            .Order(StringComparer.Ordinal)
            .ToList();

        var agregados = actuales.Except(Esperados).ToList();
        var quitados = Esperados.Except(actuales).ToList();

        Assert.True(agregados.Count == 0 && quitados.Count == 0,
            "Cambió un enum que ven los clientes. Si es intencional, actualiza ContratoEnumsTests.Esperados, " +
            $"avisa al equipo de la app y anótalo en el CHANGELOG.\nNuevos: {string.Join(", ", agregados)}\nQuitados o renombrados: {string.Join(", ", quitados)}");
    }

    /// <summary>Enums del Domain usados en Contracts, DTOs de Application y parámetros de las acciones.</summary>
    internal static IReadOnlyList<Type> EnumsDelContrato()
    {
        var contratos = Ensamblados.Api.GetTypes().Where(t => t.Namespace?.StartsWith("APIGasoline.Contracts") == true);
        var dtos = Ensamblados.Application.GetTypes().Where(t => t.Namespace?.EndsWith(".DTOs") == true);

        var deTipos = contratos.Concat(dtos)
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Select(p => p.PropertyType);

        var deAcciones = Ensamblados.Api.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .SelectMany(m => m.GetParameters())
            .Select(p => p.ParameterType);

        return deTipos.Concat(deAcciones)
            .Select(Desenvolver)
            .Where(t => t.IsEnum && t.Assembly == Ensamblados.Domain)
            .Distinct()
            .ToList();
    }

    private static Type Desenvolver(Type tipo)
    {
        if (Nullable.GetUnderlyingType(tipo) is { } anulable)
            return anulable;

        if (tipo.IsArray)
            return Desenvolver(tipo.GetElementType()!);

        return tipo.IsGenericType && tipo.GetGenericArguments() is [var unico] ? Desenvolver(unico) : tipo;
    }

    private static readonly string[] Esperados =
    [
        "AccionAuditoria.Actualizar",
        "AccionAuditoria.Aprobar",
        "AccionAuditoria.CambiarEstado",
        "AccionAuditoria.Cancelar",
        "AccionAuditoria.Corregir",
        "AccionAuditoria.Crear",
        "AccionAuditoria.Eliminar",
        "AccionAuditoria.Rechazar",

        "AmbitoPrivilegio.Empresa",
        "AmbitoPrivilegio.Plataforma",

        "EstadoCarro.Disponible",
        "EstadoCarro.EnMantenimiento",
        "EstadoCarro.Ocupado",

        "EstadoOutbox.Enviado",
        "EstadoOutbox.Fallido",
        "EstadoOutbox.Pendiente",
        "EstadoOutbox.Procesando",

        "EstadoRevision.ConObservaciones",
        "EstadoRevision.PendienteInformacion",
        "EstadoRevision.Revisado",

        "EstadoSolicitudReserva.Aprobada",
        "EstadoSolicitudReserva.Cancelada",
        "EstadoSolicitudReserva.Finalizada",
        "EstadoSolicitudReserva.Pendiente",
        "EstadoSolicitudReserva.Rechazada",

        "EstadoUsuario.Activo",
        "EstadoUsuario.Inactivo",

        "EstadoViaje.EnCurso",
        "EstadoViaje.Finalizado",
        "EstadoViaje.Interrumpido",

        "OrigenAuditoria.Movil",
        "OrigenAuditoria.Sistema",
        "OrigenAuditoria.Web",

        "PlataformaDispositivo.Android",
        "PlataformaDispositivo.Ios",
        "PlataformaDispositivo.Web",

        "TipoMotivoCambio.ChoqueOGolpe",
        "TipoMotivoCambio.Emergencia",
        "TipoMotivoCambio.FallaMecanica",
        "TipoMotivoCambio.Liberacion",
        "TipoMotivoCambio.Otro",
        "TipoMotivoCambio.Servicio",

        "TipoNotificacion.CambioEstatusForzado",
        "TipoNotificacion.NuevaSolicitud",
        "TipoNotificacion.ReporteMantenimiento",
        "TipoNotificacion.ResultadoSolicitud",

        "TipoVehiculo.Camion",
        "TipoVehiculo.Camioneta",
        "TipoVehiculo.Carro",
        "TipoVehiculo.Moto",
    ];
}
