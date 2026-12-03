using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using KiloLedger.Localization;

namespace KiloLedger.Android;

internal static class RecordPresenter
{
    internal const string Fuel = "fuel";
    internal const string Repairs = "repairs";
    internal const string Expenses = "expenses";
    internal const string Utilities = "utilities";
    internal const string AllCategories = "Все категории";

    internal static string GetSelectedFile(string selectedSection)
    {
        if (selectedSection == Fuel)
            return "fuel.dat";
        if (selectedSection == Repairs)
            return "repairs.dat";
        if (selectedSection == Expenses)
            return ExpenseDataCodec.ExpensesFile;
        return "utilities.dat";
    }

    internal static string FieldAt(string[] row, int index)
    {
        string[] content = RecordIds.StripId(row);
        return content != null && index >= 0 && index < content.Length ? (content[index] ?? "") : "";
    }

    internal static bool HasUtilityAmount(string[] values)
    {
        for (int i = 1; i < values.Length; i++)
            if (values[i].Length > 0)
                return true;
        return false;
    }

    internal static string[] NormalizeFuelValues(string[] values)
    {
        if (values == null || values.Length < 5)
            return values;
        // date|car|km|liters|cost|price|comment|fullTank|purpose|station  (id added separately)
        string[] row = values;
        if (row.Length > 10)
        {
            row = new string[10];
            Array.Copy(values, row, 10);
        }
        if (row.Length > 5)
        {
            string price = (row[5] ?? "").Trim();
            if (price.Length == 0)
            {
                decimal liters;
                decimal cost;
                if (NumberFormat.TryNumber(row[3], out liters) && liters > 0 &&
                    NumberFormat.TryNumber(row[4], out cost) && cost > 0)
                    row[5] = (cost / liters).ToString("0.##", CultureInfo.InvariantCulture);
            }
        }
        if (row.Length > 7)
            row[7] = ExpenseDataCodec.NormalizeFullTankFlag(row[7]);
        if (row.Length > 8)
            row[8] = ExpenseDataCodec.NormalizePurpose(row[8]);
        if (row.Length > 9)
            row[9] = ExpenseDataCodec.NormalizeStation(row[9]);
        int length = row.Length;
        while (length > 5)
        {
            if ((row[length - 1] ?? "").Trim().Length > 0)
                break;
            length--;
        }
        if (length == row.Length)
            return row;
        string[] trimmed = new string[length];
        Array.Copy(row, trimmed, length);
        return trimmed;
    }

    internal static string[] PurposeFieldOptions(string current)
    {
        List<string> options = new List<string> { "", "Личный", "Работа" };
        string value = ExpenseDataCodec.NormalizePurpose(current);
        if (value.Length > 0 && options.IndexOf(value) < 0)
            options.Add(value);
        return options.ToArray();
    }

    internal static string[] StationFieldOptions(string dataDirectory, string current)
    {
        List<string> options = new List<string>();
        string[] known = ExpenseDataCodec.CollectStationSuggestions(
            ExpenseDataStore.Load(dataDirectory, "fuel.dat"));
        for (int i = 0; i < known.Length; i++)
            options.Add(known[i]);
        string value = ExpenseDataCodec.NormalizeStation(current);
        if (value.Length > 0)
        {
            bool found = false;
            for (int i = 0; i < options.Count; i++)
            {
                if (String.Equals(options[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }
            if (!found)
                options.Insert(0, value);
        }
        return options.ToArray();
    }

    internal static string LastFuelPricePerLiter(string dataDirectory, string car)
    {
        List<string[]> fuels = ExpenseDataStore.Load(dataDirectory, "fuel.dat");
        string bestDate = "";
        string bestPrice = "";
        int bestIndex = -1;
        for (int i = 0; i < fuels.Count; i++)
        {
            if (fuels[i].Length < 6 || fuels[i][1] != car)
                continue;
            string price = (fuels[i][5] ?? "").Trim();
            if (price.Length == 0)
                continue;
            string date = fuels[i][0] ?? "";
            if (bestIndex < 0 ||
                String.Compare(date, bestDate, StringComparison.Ordinal) > 0 ||
                (date == bestDate && i > bestIndex))
            {
                bestDate = date;
                bestPrice = price;
                bestIndex = i;
            }
        }
        return bestPrice;
    }

    internal static bool LastFuelFullTank(string dataDirectory, string car)
    {
        List<string[]> fuels = ExpenseDataStore.Load(dataDirectory, "fuel.dat");
        string bestDate = "";
        int bestIndex = -1;
        bool full = true;
        for (int i = 0; i < fuels.Count; i++)
        {
            if (fuels[i].Length < 2 || fuels[i][1] != car)
                continue;
            string date = fuels[i][0] ?? "";
            if (bestIndex < 0 ||
                String.Compare(date, bestDate, StringComparison.Ordinal) > 0 ||
                (date == bestDate && i > bestIndex))
            {
                bestDate = date;
                bestIndex = i;
                full = ExpenseDataCodec.IsFullTank(fuels[i]);
            }
        }
        return full;
    }

    internal static string[] BuildQuickFuelRow(string[] values)
    {
        string date = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string fullTank = values != null && values.Length > 5
            ? ExpenseDataCodec.NormalizeFullTankFlag(values[5])
            : "1";
        return new string[]
        {
            date,
            values != null && values.Length > 0 ? (values[0] ?? "") : "",
            values != null && values.Length > 1 ? (values[1] ?? "") : "",
            values != null && values.Length > 2 ? (values[2] ?? "") : "",
            values != null && values.Length > 3 ? (values[3] ?? "") : "",
            values != null && values.Length > 4 ? (values[4] ?? "") : "",
            "",
            fullTank,
            ""
        };
    }

    internal static decimal FuelConsumption(List<string[]> allRows, string[] row)
    {
        // л/100км только между полными баками; частичная заправка не замыкает интервал.
        if (!ExpenseDataCodec.IsFullTank(row))
            return 0;
        decimal mileage;
        if (!NumberFormat.TryNumber(row[2], out mileage))
            return 0;
        int index = allRows.IndexOf(row);
        for (int i = index - 1; i >= 0; i--)
        {
            if (allRows[i][1] != row[1])
                continue;
            if (!ExpenseDataCodec.IsFullTank(allRows[i]))
                continue;
            decimal previousMileage;
            decimal liters;
            if (NumberFormat.TryNumber(allRows[i][2], out previousMileage) &&
                NumberFormat.TryNumber(row[3], out liters) && mileage > previousMileage)
                return liters * 100 / (mileage - previousMileage);
        }
        return 0;
    }

    internal static string FormatRow(string selectedSection, string[] row, List<string[]> allRows, string currency)
    {
        if (selectedSection == Fuel && row.Length >= 5)
        {
            string formatted = row[0] + " · " + row[2] + (" " + L10n.Get("unit.km_dot") + " ") + row[3] +
                (" " + L10n.Get("unit.liters_dot") + " ") + row[4] + " " + currency;
            string station = ExpenseDataCodec.GetStation(row);
            if (station.Length > 0)
                formatted += " · " + station;
            string purpose = ExpenseDataCodec.GetPurpose(row);
            if (purpose.Length > 0)
                formatted += " · " + purpose;
            decimal consumption = FuelConsumption(allRows, row);
            if (consumption > 0)
                formatted += " · " + consumption.ToString("0.0", CultureInfo.InvariantCulture) + (" " + L10n.Get("unit.l_per_100_short"));
            return formatted;
        }
        if (selectedSection == Repairs && row.Length >= 9)
        {
            string mileage = row[2].Length > 0 ? " · " + row[2] + (" " + L10n.Get("unit.km")) : "";
            return row[0] + mileage + " · " + row[3] + ": " + NumberFormat.ShortText(row[4], 22) +
                " · " + row[7] + " " + currency;
        }
        if (selectedSection == Expenses)
        {
            string[] content = RecordIds.StripId(row);
            if (content.Length >= 5)
                return content[0] + " · " + content[2] + ": " + NumberFormat.ShortText(content[3], 22) +
                    " · " + content[4] + " " + currency;
        }
        if (selectedSection == Utilities && row.Length >= 8)
            return row[0] + (" " + L10n.Get("status.total") + " ") + ExpenseDataCodec.Sum(row, 1)
                .ToString("0.##", CultureInfo.InvariantCulture) + " " + currency;
        return String.Join(" | ", row);
    }

    internal static string FormatDetails(string selectedSection, string[] row, List<string[]> allRows, string currency)
    {
        if (selectedSection == Fuel && row.Length >= 5)
        {
            StringBuilder details = new StringBuilder();
            details.Append((L10n.Get("label.car_colon") + " ")).Append(row[1])
                .Append(("\n" + L10n.Get("label.date_colon") + " ")).Append(row[0])
                .Append(("\n" + L10n.Get("label.odometer_colon") + " ")).Append(row[2]).Append((" " + L10n.Get("unit.km")))
                .Append(("\n" + L10n.Get("label.liters_colon") + " ")).Append(row[3])
                .Append(("\n" + L10n.Get("label.cost_colon") + " ")).Append(row[4]).Append(" " + currency);
            string storedPrice = FieldAt(row, 5).Trim();
            decimal liters;
            decimal cost;
            if (storedPrice.Length > 0)
                details.Append(("\n" + L10n.Get("label.price_per_liter_colon") + " ")).Append(storedPrice).Append(" " + currency);
            else if (NumberFormat.TryNumber(row[3], out liters) && liters > 0 && NumberFormat.TryNumber(row[4], out cost))
                details.Append(("\n" + L10n.Get("label.price_per_liter_colon") + " "))
                    .Append((cost / liters).ToString("0.00", CultureInfo.InvariantCulture))
                    .Append(" " + currency);
            string station = ExpenseDataCodec.GetStation(row);
            if (station.Length > 0)
                details.Append(("\n" + L10n.Get("label.station_colon") + " ")).Append(station);
            string comment = FieldAt(row, 6).Trim();
            if (comment.Length > 0)
                details.Append(("\n" + L10n.Get("label.comment_colon") + " ")).Append(comment);
            details.Append(("\n" + L10n.Get("label.full_tank_colon") + " ")).Append(ExpenseDataCodec.IsFullTank(row) ? L10n.Get("common.yes_lower") : L10n.Get("common.no_lower"));
            string purpose = ExpenseDataCodec.GetPurpose(row);
            if (purpose.Length > 0)
                details.Append(("\n" + L10n.Get("label.purpose_colon") + " ")).Append(purpose);
            decimal consumption = FuelConsumption(allRows, row);
            if (consumption > 0)
                details.Append(("\n" + L10n.Get("report.consumption_colon") + " "))
                    .Append(consumption.ToString("0.0", CultureInfo.InvariantCulture))
                    .Append((" " + L10n.Get("unit.l_per_100km")));
            return details.ToString();
        }
        if (selectedSection == Repairs && row.Length >= 9)
        {
            StringBuilder details = new StringBuilder();
            details.Append((L10n.Get("label.car_colon") + " ")).Append(row[1])
                .Append(("\n" + L10n.Get("label.date_colon") + " ")).Append(row[0])
                .Append(("\n" + L10n.Get("label.odometer_colon") + " ")).Append(row[2].Length > 0 ? row[2] + (" " + L10n.Get("unit.km")) : "—")
                .Append(("\n" + L10n.Get("label.category_colon") + " ")).Append(row[3])
                .Append(("\n" + L10n.Get("label.product_colon") + " ")).Append(row[4])
                .Append(("\n" + L10n.Get("label.item_name_colon") + " ")).Append(row[5].Length > 0 ? row[5] : "—")
                .Append(("\n" + L10n.Get("label.quantity_colon") + " ")).Append(row[6])
                .Append(("\n" + L10n.Get("label.amount_colon") + " ")).Append(row[7]).Append(" " + currency)
                .Append(("\n" + L10n.Get("label.comment_colon") + " ")).Append(row[8].Length > 0 ? row[8] : "—");
            return details.ToString();
        }
        if (selectedSection == Expenses)
        {
            string[] content = RecordIds.StripId(row);
            if (content.Length >= 5)
            {
                StringBuilder details = new StringBuilder();
                details.Append((L10n.Get("label.car_colon") + " ")).Append(FieldAt(content, 1))
                    .Append(("\n" + L10n.Get("label.date_colon") + " ")).Append(FieldAt(content, 0))
                    .Append(("\n" + L10n.Get("label.category_colon") + " ")).Append(FieldAt(content, 2))
                    .Append("\n").Append(L10n.Get("label.name")).Append(": ").Append(FieldAt(content, 3))
                    .Append(("\n" + L10n.Get("label.amount_colon") + " ")).Append(FieldAt(content, 4)).Append(" " + currency);
                string comment = FieldAt(content, 5).Trim();
                if (comment.Length > 0)
                    details.Append(("\n" + L10n.Get("label.comment_colon") + " ")).Append(comment);
                return details.ToString();
            }
        }
        if (selectedSection == Utilities && row.Length >= 8)
        {
            StringBuilder details = new StringBuilder((L10n.Get("label.month_colon") + " "));
            details.Append(row[0]);
            for (int i = 0; i < ExpenseDataStore.UtilityLabels.Length; i++)
            {
                string amount = row[i + 1];
                if (amount == null || amount.Trim().Length == 0 || amount == "0")
                    continue;
                details.Append("\n").Append(ExpenseDataStore.GetUtilityLabel(i))
                    .Append(": ").Append(amount).Append(" " + currency);
            }
            details.Append(("\n" + L10n.Get("report.subtotal_colon") + " "))
                .Append(ExpenseDataCodec.Sum(row, 1).ToString("0.##", CultureInfo.InvariantCulture))
                .Append(" " + currency);
            return details.ToString();
        }
        return String.Join(" | ", row);
    }

    internal static string ConfirmDeleteDescription(string selectedSection, string[] row, string currency)
    {
        if (selectedSection == Fuel)
            return row[0] + ", " + row[2] + (" " + L10n.Get("unit.km_comma") + " ") + row[4] + " " + currency;
        if (selectedSection == Repairs)
            return row[0] + ", " + row[3] + ": " + NumberFormat.ShortText(row[4], 30);
        if (selectedSection == Expenses)
            return row[0] + ", " + FieldAt(row, 2) + ": " + NumberFormat.ShortText(FieldAt(row, 3), 30);
        return (L10n.Get("confirm.utility_month_delete_prefix") + " ") + row[0];
    }
}
