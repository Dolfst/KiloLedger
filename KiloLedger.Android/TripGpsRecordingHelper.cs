using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using KiloLedger.Localization;

namespace KiloLedger.Android;

internal static class TripGpsRecordingHelper
{
    internal const string PendingUiFileName = ".gps_trip_saved";

    /// <summary>Ends active session, writes trips.dat row and GPX. Returns driven km or null if too few points.</summary>
    internal static decimal? CompleteRecording(bool markPendingUiRefresh = true)
    {
        string directory;
        string[] tripContent;
        List<GpxPoint> track;
        string tripId;
        if (!TripGpsSession.TryFinish(out directory, out tripContent, out track, out tripId))
            return null;
        ExpenseDataStore.EnsureCompanionFiles(directory);
        string[] tripWithId = RecordIds.WithId(tripContent, tripId);
        ExpenseDataStore.AddRecord(directory, ExpenseDataCodec.TripsFile, tripWithId);
        TripGpsTrackStore.Save(directory, tripId, track, L10n.Get("app.title"));
        if (markPendingUiRefresh)
            MarkPendingUiRefresh(directory, tripContent[1]);
        decimal startKm;
        decimal endKm;
        Decimal.TryParse(tripContent[2], NumberStyles.Number, CultureInfo.InvariantCulture, out startKm);
        Decimal.TryParse(tripContent[3], NumberStyles.Number, CultureInfo.InvariantCulture, out endKm);
        return endKm - startKm;
    }

    internal static void MarkPendingUiRefresh(string directory, string car)
    {
        if (String.IsNullOrEmpty(directory))
            return;
        try
        {
            File.WriteAllText(Path.Combine(directory, PendingUiFileName), car ?? "");
        }
        catch
        {
            // UI refresh marker is best-effort
        }
    }

    internal static bool TryConsumePendingUiRefresh(string directory, out string car)
    {
        car = "";
        if (String.IsNullOrEmpty(directory))
            return false;
        string path = Path.Combine(directory, PendingUiFileName);
        if (!File.Exists(path))
            return false;
        try
        {
            car = (File.ReadAllText(path) ?? "").Trim();
            File.Delete(path);
            return car.Length > 0;
        }
        catch
        {
            return false;
        }
    }
}