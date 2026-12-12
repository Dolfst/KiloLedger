using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using KiloLedger.Localization;

namespace KiloLedger.Android;

/// <summary>In-memory GPS recording state; optional crash-safe JSON beside data directory.</summary>
internal static class TripGpsSession
{
    private const string ActiveFileName = "gps-active.json";
    private static readonly object Gate = new object();
    private static bool active;
    private static string dataDirectory;
    private static string car;
    private static decimal startKm;
    private static string purpose;
    private static string driver;
    private static DateTime startedUtc;
    private static readonly List<GpxPoint> Points = new List<GpxPoint>();

    internal static bool IsActive
    {
        get { lock (Gate) { return active; } }
    }

    internal static void ReloadFromDisk(string directory)
    {
        if (String.IsNullOrEmpty(directory))
            return;
        lock (Gate)
        {
            ResetCore();
            string path = Path.Combine(directory, ActiveFileName);
            if (!File.Exists(path))
                return;
            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                if (lines.Length < 6)
                    return;
                dataDirectory = directory;
                car = Unescape(lines[0]);
                if (!Decimal.TryParse(lines[1], NumberStyles.Number, CultureInfo.InvariantCulture, out startKm))
                    startKm = 0;
                purpose = Unescape(lines[2]);
                driver = Unescape(lines[3]);
                if (!DateTime.TryParse(lines[4], CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out startedUtc))
                    startedUtc = DateTime.UtcNow;
                for (int i = 5; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (String.IsNullOrEmpty(line))
                        continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 2)
                        continue;
                    double lat;
                    double lon;
                    if (!Double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out lat) ||
                        !Double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out lon))
                        continue;
                    DateTime? time = null;
                    if (parts.Length >= 3 && parts[2].Length > 0)
                    {
                        DateTime parsed;
                        if (DateTime.TryParse(parts[2], CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out parsed))
                            time = parsed.ToUniversalTime();
                    }
                    Points.Add(new GpxPoint(lat, lon, time));
                }
                active = Points.Count > 0 || !String.IsNullOrEmpty(car);
            }
            catch
            {
                ResetCore();
            }
        }
    }

    internal static void Start(string directory, string carName, decimal odometerStartKm, string tripPurpose, string tripDriver)
    {
        lock (Gate)
        {
            ResetCore();
            active = true;
            dataDirectory = directory;
            car = carName ?? "";
            startKm = odometerStartKm;
            purpose = tripPurpose ?? "";
            driver = tripDriver ?? "";
            startedUtc = DateTime.UtcNow;
            PersistLocked();
        }
    }

    internal static void AddPoint(double latitude, double longitude, DateTime? timeUtc, float? accuracyMeters)
    {
        lock (Gate)
        {
            if (!active)
                return;
            if (accuracyMeters.HasValue && accuracyMeters.Value > 100f)
                return;
            if (Points.Count > 0)
            {
                GpxPoint last = Points[Points.Count - 1];
                double d = GpxCodec.HaversineMeters(last.Latitude, last.Longitude, latitude, longitude);
                if (d < 3.0)
                    return;
            }
            Points.Add(new GpxPoint(latitude, longitude, timeUtc));
            PersistLocked();
        }
    }

    /// <summary>Returns trip row content (7 fields) and track points; clears session.</summary>
    internal static bool TryFinish(out string directory, out string[] tripContent, out List<GpxPoint> track, out string tripId)
    {
        lock (Gate)
        {
            directory = dataDirectory;
            track = new List<GpxPoint>(Points);
            tripId = RecordIds.NewId("g_");
            tripContent = null;
            if (!active || track.Count < 2)
            {
                ResetCore();
                DeleteActiveFile(directory);
                return false;
            }
            decimal distanceKm = GpxCodec.DistanceKm(track);
            decimal endKm = startKm + distanceKm;
            string date = startedUtc.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string comment = L10n.Get("trips.gps_comment");
            tripContent = new string[]
            {
                date, car, startKm.ToString(CultureInfo.InvariantCulture),
                endKm.ToString(CultureInfo.InvariantCulture), purpose, driver, comment
            };
            ResetCore();
            DeleteActiveFile(directory);
            return true;
        }
    }

    internal static void Cancel()
    {
        lock (Gate)
        {
            string dir = dataDirectory;
            ResetCore();
            DeleteActiveFile(dir);
        }
    }

    internal static string StatusText()
    {
        lock (Gate)
        {
            if (!active)
                return "";
            decimal km = GpxCodec.DistanceKm(Points);
            return (L10n.Get("trips.gps_recording_status") + " ") + car + " · " +
                km.ToString(CultureInfo.InvariantCulture) + " " + L10n.Get("unit.km");
        }
    }

    private static void ResetCore()
    {
        active = false;
        dataDirectory = null;
        car = "";
        startKm = 0;
        purpose = "";
        driver = "";
        startedUtc = DateTime.UtcNow;
        Points.Clear();
    }

    private static void PersistLocked()
    {
        if (String.IsNullOrEmpty(dataDirectory))
            return;
        try
        {
            Directory.CreateDirectory(dataDirectory);
            string path = Path.Combine(dataDirectory, ActiveFileName);
            StringBuilder sb = new StringBuilder();
            sb.Append(Escape(car)).Append('\n');
            sb.Append(startKm.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append(Escape(purpose)).Append('\n');
            sb.Append(Escape(driver)).Append('\n');
            sb.Append(startedUtc.ToString("o", CultureInfo.InvariantCulture)).Append('\n');
            for (int i = 0; i < Points.Count; i++)
            {
                GpxPoint p = Points[i];
                sb.Append(p.Latitude.ToString("G17", CultureInfo.InvariantCulture)).Append('\t');
                sb.Append(p.Longitude.ToString("G17", CultureInfo.InvariantCulture)).Append('\t');
                if (p.TimeUtc.HasValue)
                    sb.Append(p.TimeUtc.Value.ToString("o", CultureInfo.InvariantCulture));
                sb.Append('\n');
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
        catch
        {
            // persistence must not break recording
        }
    }

    private static void DeleteActiveFile(string directory)
    {
        if (String.IsNullOrEmpty(directory))
            return;
        try
        {
            string path = Path.Combine(directory, ActiveFileName);
            if (File.Exists(path))
                File.Delete(path);
        }
        catch { }
    }

    private static string Escape(string value)
    {
        return (value ?? "").Replace("\\", "\\\\").Replace("\n", "\\n");
    }

    private static string Unescape(string value)
    {
        if (value == null)
            return "";
        return value.Replace("\\n", "\n").Replace("\\\\", "\\");
    }
}