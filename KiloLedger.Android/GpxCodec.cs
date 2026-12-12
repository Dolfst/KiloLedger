using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using KiloLedger.Localization;

namespace KiloLedger.Android;

internal readonly struct GpxPoint
{
    internal GpxPoint(double latitude, double longitude, DateTime? timeUtc)
    {
        Latitude = latitude;
        Longitude = longitude;
        TimeUtc = timeUtc;
    }

    internal double Latitude { get; }
    internal double Longitude { get; }
    internal DateTime? TimeUtc { get; }
}

/// <summary>Minimal GPX 1.1 read/write and track distance (Haversine).</summary>
internal static class GpxCodec
{
    private const double EarthRadiusMeters = 6371000.0;

    internal static List<GpxPoint> Parse(Stream input)
    {
        if (input == null)
            throw new ArgumentNullException("input");
        List<GpxPoint> points = new List<GpxPoint>();
        using (XmlReader reader = XmlReader.Create(input, new XmlReaderSettings
        {
            IgnoreComments = true,
            IgnoreWhitespace = true,
            DtdProcessing = DtdProcessing.Prohibit
        }))
        {
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element)
                    continue;
                if (!String.Equals(reader.LocalName, "trkpt", StringComparison.OrdinalIgnoreCase))
                    continue;
                string latText = reader.GetAttribute("lat");
                string lonText = reader.GetAttribute("lon");
                if (latText == null || lonText == null)
                    continue;
                double lat;
                double lon;
                if (!Double.TryParse(latText, NumberStyles.Float, CultureInfo.InvariantCulture, out lat) ||
                    !Double.TryParse(lonText, NumberStyles.Float, CultureInfo.InvariantCulture, out lon))
                    continue;
                DateTime? timeUtc = null;
                if (reader.IsEmptyElement)
                {
                    points.Add(new GpxPoint(lat, lon, timeUtc));
                    continue;
                }
                int depth = reader.Depth;
                while (reader.Read() && reader.Depth > depth)
                {
                    if (reader.NodeType == XmlNodeType.Element &&
                        String.Equals(reader.LocalName, "time", StringComparison.OrdinalIgnoreCase) &&
                        !reader.IsEmptyElement &&
                        reader.Read() && reader.NodeType == XmlNodeType.Text)
                    {
                        DateTime parsed;
                        if (DateTime.TryParse(reader.Value, CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out parsed))
                            timeUtc = parsed.ToUniversalTime();
                    }
                }
                points.Add(new GpxPoint(lat, lon, timeUtc));
            }
        }
        if (points.Count < 2)
            throw new InvalidDataException(L10n.Get("error.gpx_too_few_points"));
        return points;
    }

    internal static void Write(Stream output, IReadOnlyList<GpxPoint> points, string trackName)
    {
        if (output == null)
            throw new ArgumentNullException("output");
        if (points == null || points.Count == 0)
            throw new ArgumentException(L10n.Get("error.gpx_too_few_points"), "points");
        string safeName = String.IsNullOrEmpty(trackName) ? "KiloLedger" : trackName;
        using (XmlWriter writer = XmlWriter.Create(output, new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false),
            Indent = true,
            OmitXmlDeclaration = false
        }))
        {
            writer.WriteStartDocument();
            writer.WriteStartElement("gpx", "http://www.topografix.com/XML/gpx/1/1");
            writer.WriteAttributeString("version", "1.1");
            writer.WriteAttributeString("creator", "KiloLedger");
            writer.WriteStartElement("trk");
            writer.WriteElementString("name", safeName);
            writer.WriteStartElement("trkseg");
            for (int i = 0; i < points.Count; i++)
            {
                GpxPoint p = points[i];
                writer.WriteStartElement("trkpt");
                writer.WriteAttributeString("lat", p.Latitude.ToString("G17", CultureInfo.InvariantCulture));
                writer.WriteAttributeString("lon", p.Longitude.ToString("G17", CultureInfo.InvariantCulture));
                if (p.TimeUtc.HasValue)
                    writer.WriteElementString("time",
                        p.TimeUtc.Value.ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture));
                writer.WriteEndElement();
            }
            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndDocument();
        }
    }

    internal static decimal DistanceKm(IReadOnlyList<GpxPoint> points)
    {
        if (points == null || points.Count < 2)
            return 0;
        double meters = 0;
        for (int i = 1; i < points.Count; i++)
        {
            GpxPoint a = points[i - 1];
            GpxPoint b = points[i];
            meters += HaversineMeters(a.Latitude, a.Longitude, b.Latitude, b.Longitude);
        }
        decimal km = (decimal)(meters / 1000.0);
        return Decimal.Round(km, 1, MidpointRounding.AwayFromZero);
    }

    internal static DateTime? FirstPointDateUtc(IReadOnlyList<GpxPoint> points)
    {
        if (points == null)
            return null;
        for (int i = 0; i < points.Count; i++)
        {
            if (points[i].TimeUtc.HasValue)
                return points[i].TimeUtc.Value;
        }
        return null;
    }

    internal static double HaversineMeters(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = ToRadians(lat2 - lat1);
        double dLon = ToRadians(lon2 - lon1);
        double rLat1 = ToRadians(lat1);
        double rLat2 = ToRadians(lat2);
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
            Math.Cos(rLat1) * Math.Cos(rLat2) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusMeters * c;
    }

    private static double ToRadians(double degrees)
    {
        return degrees * (Math.PI / 180.0);
    }
}