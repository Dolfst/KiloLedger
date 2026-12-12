using System;
using KiloLedger.Localization;

namespace KiloLedger.Android;

internal static class TripPurpose
{
    internal static bool IsWork(string purpose)
    {
        string p = (purpose ?? "").Trim();
        return String.Equals(p, L10n.Get("purpose.work"), StringComparison.OrdinalIgnoreCase);
    }
}