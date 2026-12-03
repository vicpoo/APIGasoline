using System.Globalization;
using System.Text;
using System.Xml;
using APIGasoline.Application.Common.Fechas;
using APIGasoline.Application.Features.PuntosRuta.DTOs;

namespace APIGasoline.Application.Features.PuntosRuta.Common;

/// <summary>
/// Convierte la ruta cruda de un viaje a GPX 1.1, para compararla con otra app (Strava, GPX Studio,
/// Google Earth) y ver tramo por tramo dónde se pierde o se gana distancia.
/// Es pura. GPX pide la hora en UTC, que es como la guarda la BD (H-09).
/// </summary>
public static class ExportadorGpx
{
    private const string Namespace = "http://www.topografix.com/GPX/1/1";

    public static byte[] Generar(Guid viajeId, IEnumerable<PuntoRutaDto> puntos)
    {
        ArgumentNullException.ThrowIfNull(puntos);

        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true
        };

        using var stream = new MemoryStream();
        using (var xml = XmlWriter.Create(stream, settings))
        {
            xml.WriteStartDocument();
            xml.WriteStartElement("gpx", Namespace);
            xml.WriteAttributeString("version", "1.1");
            xml.WriteAttributeString("creator", "APIGasoline");

            xml.WriteStartElement("trk", Namespace);
            xml.WriteElementString("name", Namespace, $"Viaje {viajeId}");
            xml.WriteStartElement("trkseg", Namespace);

            foreach (var punto in puntos.OrderBy(p => p.TimestampCaptura))
            {
                xml.WriteStartElement("trkpt", Namespace);
                xml.WriteAttributeString("lat", punto.Latitud.ToString(CultureInfo.InvariantCulture));
                xml.WriteAttributeString("lon", punto.Longitud.ToString(CultureInfo.InvariantCulture));

                if (punto.Altitud is { } altitud)
                    xml.WriteElementString("ele", Namespace, altitud.ToString(CultureInfo.InvariantCulture));

                xml.WriteElementString("time", Namespace, ZonaNegocio.ComoUtc(punto.TimestampCaptura).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));

                if (punto.PrecisionMetros is { } precision)
                    xml.WriteElementString("hdop", Namespace, (precision / 5m).ToString("0.##", CultureInfo.InvariantCulture));

                xml.WriteEndElement();
            }

            xml.WriteEndElement(); // trkseg
            xml.WriteEndElement(); // trk
            xml.WriteEndElement(); // gpx
            xml.WriteEndDocument();
        }

        return stream.ToArray();
    }
}
