using System;
using System.Globalization;

namespace KiloLedger.Android;

internal static class NumberFormat
{
    internal static bool TryNumber(string value, out decimal number)
    {
        return Decimal.TryParse((value ?? "").Trim().Replace(',', '.'),
            NumberStyles.Number, CultureInfo.InvariantCulture, out number);
    }

    internal static decimal NumberOrZero(string value)
    {
        decimal number;
        return TryNumber(value, out number) ? number : 0;
    }

    internal static string Money(decimal value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    internal static string ShortText(string value, int maxLength)
    {
        string text = (value ?? "").Replace("\r", " ").Replace("\n", " ");
        if (maxLength <= 3)
            return text.Length <= maxLength ? text : text.Substring(0, Math.Max(0, maxLength));
        return text.Length <= maxLength ? text : text.Substring(0, maxLength - 3) + "...";
    }
}
