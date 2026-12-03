using System;
using System.Collections.Generic;
using System.Globalization;
using KiloLedger.Localization;

namespace KiloLedger.Android;

internal static class MileageAdvisor
{
    internal static string LastCarMileage(string dataDirectory, string car)
    {
        decimal best = LatestKnownMileage(dataDirectory, car);
        return best < 0 ? "" : best.ToString(CultureInfo.InvariantCulture);
    }

    internal static decimal LatestKnownMileage(string dataDirectory, string car)
    {
        DateTime bestDate = DateTime.MinValue;
        decimal bestKm = -1;
        ScanLatestMileage(ExpenseDataStore.Load(dataDirectory, "fuel.dat"), car, 2, ref bestDate, ref bestKm);
        ScanLatestMileage(ExpenseDataStore.Load(dataDirectory, "repairs.dat"), car, 2, ref bestDate, ref bestKm);
        return bestKm;
    }

    internal static string MileageWarningForSave(string dataDirectory, string[] values, string fileName, int excludeIndex)
    {
        if (values == null || values.Length < 3)
            return null;
        string car = values[1] ?? "";
        decimal newKm;
        if (!NumberFormat.TryNumber(values[2], out newKm) || newKm < 0)
            return null;
        if (fileName == "repairs.dat" && (values[2] ?? "").Trim().Length == 0)
            return null;
        DateTime targetDate;
        if (!TryParseMileageDate(values[0], out targetDate))
            return null;
        decimal prevKm;
        decimal nextKm;
        FindMileageNeighbors(dataDirectory, car, targetDate, fileName, excludeIndex, excludeIndex < 0,
            out prevKm, out nextKm);
        return FormatMileageWarning(newKm, prevKm, nextKm);
    }

    internal static void ComputeServiceMileage(
        string car,
        List<string[]> fuels,
        List<string[]> repairs,
        out decimal currentMileage,
        out decimal lastOilMileage,
        out decimal lastTimingMileage,
        out string lastOilDate,
        out string lastTimingDate)
    {
        currentMileage = 0;
        lastOilMileage = 0;
        lastTimingMileage = 0;
        lastOilDate = "";
        lastTimingDate = "";
        decimal minimumMileage = Decimal.MaxValue;
        decimal maximumMileage = 0;
        for (int i = 0; i < fuels.Count; i++)
        {
            if (fuels[i].Length > 2 && fuels[i][1] == car)
                AddMileageReading(fuels[i][2], ref currentMileage, ref minimumMileage, ref maximumMileage);
        }
        for (int i = 0; i < repairs.Count; i++)
        {
            string[] row = repairs[i];
            if (row.Length < 4 || row[1] != car)
                continue;
            decimal mileage;
            if (!NumberFormat.TryNumber(row[2], out mileage) || mileage < 0)
                continue;
            AddMileageReading(row[2], ref currentMileage, ref minimumMileage, ref maximumMileage);
            if (row[3] == "ТО Масло" &&
                (mileage > lastOilMileage ||
                (mileage == lastOilMileage && String.CompareOrdinal(row[0], lastOilDate) > 0)))
            {
                lastOilMileage = mileage;
                lastOilDate = row[0];
            }
            if (row[3] == "ТО ГРМ" &&
                (mileage > lastTimingMileage ||
                (mileage == lastTimingMileage && String.CompareOrdinal(row[0], lastTimingDate) > 0)))
            {
                lastTimingMileage = mileage;
                lastTimingDate = row[0];
            }
        }
    }

    internal static string ServiceStatus(
        string name,
        decimal currentMileage,
        decimal lastMileage,
        string lastDate,
        decimal interval,
        decimal warningDistance)
    {
        if (lastMileage == 0)
            return name + L10n.Get("forecast.no_replacement");
        string lastService = (L10n.Get("summary.last_record") + " ") + lastDate + ", " +
            NumberFormat.Money(lastMileage) + (" " + L10n.Get("unit.km_semi") + " ");
        decimal since = currentMileage - lastMileage;
        if (since >= interval)
            return name + ": " + lastService + L10n.Get("forecast.replacement_needed");
        if (since >= interval - warningDistance)
            return name + ": " + lastService + L10n.Get("forecast.due_soon_open") +
                NumberFormat.Money(interval - since) + (" " + L10n.Get("unit.km_close"));
        return name + ": " + lastService + L10n.Get("forecast.ok_open") +
            NumberFormat.Money(interval - since) + (" " + L10n.Get("unit.km_close"));
    }

    internal static void AddMileageReading(
        string value,
        ref decimal currentMileage,
        ref decimal minimumMileage,
        ref decimal maximumMileage)
    {
        decimal mileage;
        if (!NumberFormat.TryNumber(value, out mileage) || mileage < 0)
            return;
        currentMileage = Math.Max(currentMileage, mileage);
        minimumMileage = Math.Min(minimumMileage, mileage);
        maximumMileage = Math.Max(maximumMileage, mileage);
    }

    private static void ScanLatestMileage(
        List<string[]> rows,
        string car,
        int mileageIndex,
        ref DateTime bestDate,
        ref decimal bestKm)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Length <= mileageIndex || rows[i][1] != car)
                continue;
            decimal mileage;
            if (!NumberFormat.TryNumber(rows[i][mileageIndex], out mileage) || mileage < 0)
                continue;
            DateTime date;
            if (!TryParseMileageDate(rows[i][0], out date))
                date = DateTime.MinValue;
            if (bestKm < 0 || date > bestDate || (date == bestDate && mileage > bestKm))
            {
                bestDate = date;
                bestKm = mileage;
            }
        }
    }

    private static void FindMileageNeighbors(
        string dataDirectory,
        string car,
        DateTime targetDate,
        string excludeFile,
        int excludeIndex,
        bool includeSameDateAsPrev,
        out decimal prevKm,
        out decimal nextKm)
    {
        DateTime bestPrevDate = DateTime.MinValue;
        DateTime bestNextDate = DateTime.MaxValue;
        prevKm = -1;
        nextKm = -1;
        ScanMileageNeighbors(ExpenseDataStore.Load(dataDirectory, "fuel.dat"), car, 2, targetDate,
            excludeFile == "fuel.dat" ? excludeIndex : -1, includeSameDateAsPrev,
            ref bestPrevDate, ref prevKm, ref bestNextDate, ref nextKm);
        ScanMileageNeighbors(ExpenseDataStore.Load(dataDirectory, "repairs.dat"), car, 2, targetDate,
            excludeFile == "repairs.dat" ? excludeIndex : -1, includeSameDateAsPrev,
            ref bestPrevDate, ref prevKm, ref bestNextDate, ref nextKm);
    }

    private static void ScanMileageNeighbors(
        List<string[]> rows,
        string car,
        int mileageIndex,
        DateTime targetDate,
        int excludeIndex,
        bool includeSameDateAsPrev,
        ref DateTime bestPrevDate,
        ref decimal prevKm,
        ref DateTime bestNextDate,
        ref decimal nextKm)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            if (i == excludeIndex)
                continue;
            if (rows[i].Length <= mileageIndex || rows[i][1] != car)
                continue;
            DateTime otherDate;
            if (!TryParseMileageDate(rows[i][0], out otherDate))
                continue;
            decimal mileage;
            if (!NumberFormat.TryNumber(rows[i][mileageIndex], out mileage) || mileage < 0)
                continue;
            if (otherDate < targetDate || (includeSameDateAsPrev && otherDate == targetDate))
            {
                if (prevKm < 0 || otherDate > bestPrevDate || (otherDate == bestPrevDate && mileage > prevKm))
                {
                    bestPrevDate = otherDate;
                    prevKm = mileage;
                }
            }
            else if (otherDate > targetDate)
            {
                if (nextKm < 0 || otherDate < bestNextDate || (otherDate == bestNextDate && mileage < nextKm))
                {
                    bestNextDate = otherDate;
                    nextKm = mileage;
                }
            }
        }
    }

    private static bool TryParseMileageDate(string text, out DateTime date)
    {
        date = DateTime.MinValue;
        if (String.IsNullOrEmpty(text))
            return false;
        return DateTime.TryParseExact(text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out date);
    }

    private static string FormatMileageWarning(decimal newKm, decimal prevKm, decimal nextKm)
    {
        if (prevKm >= 0 && newKm < prevKm)
            return L10n.Get("warn.odometer_lower_open") +
                prevKm.ToString("0.##", CultureInfo.InvariantCulture) +
                L10n.Get("confirm.save_anyway_suffix");
        if (nextKm >= 0 && newKm > nextKm)
            return L10n.Get("warn.odometer_higher_than_next_open") +
                nextKm.ToString("0.##", CultureInfo.InvariantCulture) +
                L10n.Get("confirm.save_anyway_suffix");
        if (prevKm >= 0 && newKm - prevKm > 5000m)
            return L10n.Get("warn.odometer_jump_open") +
                prevKm.ToString("0.##", CultureInfo.InvariantCulture) +
                L10n.Get("confirm.save_anyway_suffix");
        return null;
    }
}
