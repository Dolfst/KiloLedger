using System;
using System.Collections.Generic;
using System.Globalization;
using KiloLedger.Localization;

namespace KiloLedger.Android;

internal static class TripGpsRecordingHelper
{
    /// <summary>Ends active session, writes trips.dat row and GPX. Returns driven km or null if too few points.</summary>
    internal static decimal? CompleteRecording()
    {
        string directory;
        string[] tripContent;
        List<GpxPoint> track;
        string tripId;
        if (!TripGpsSession.TryFinish(out directory, out tripContent, out track, out tripId))
            return null;
        string[] tripWithId = RecordIds.WithId(tripContent, tripId);
        ExpenseDataStore.AddRecord(directory, ExpenseDataCodec.TripsFile, tripWithId);
        TripGpsTrackStore.Save(directory, tripId, track, L10n.Get("app.title"));
        decimal startKm;
        decimal endKm;
        Decimal.TryParse(tripContent[2], NumberStyles.Number, CultureInfo.InvariantCulture, out startKm);
        Decimal.TryParse(tripContent[3], NumberStyles.Number, CultureInfo.InvariantCulture, out endKm);
        return endKm - startKm;
    }
}