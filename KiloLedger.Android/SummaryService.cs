using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using KiloLedger.Localization;

namespace KiloLedger.Android;

internal static class SummaryService
{
    internal static void BuildMonthlyChartData(
        string dataDirectory,
        out List<string> months,
        out List<decimal[]> totals)
    {
        Dictionary<string, decimal[]> monthlyTotals = new Dictionary<string, decimal[]>();
        List<string[]> fuels = ExpenseDataStore.Load(dataDirectory, "fuel.dat");
        List<string[]> repairs = ExpenseDataStore.Load(dataDirectory, "repairs.dat");
        List<string[]> expenses = ExpenseDataStore.LoadOptional(dataDirectory, ExpenseDataCodec.ExpensesFile);
        List<string[]> utilities = ExpenseDataStore.Load(dataDirectory, "utilities.dat");
        for (int i = 0; i < fuels.Count; i++)
            AddMonthlyAmount(monthlyTotals, fuels[i][0], 0, NumberFormat.NumberOrZero(fuels[i][4]));
        for (int i = 0; i < repairs.Count; i++)
            AddMonthlyAmount(monthlyTotals, repairs[i][0], 1, NumberFormat.NumberOrZero(repairs[i][7]));
        for (int i = 0; i < expenses.Count; i++)
        {
            if (expenses[i].Length < 5)
                continue;
            AddMonthlyAmount(monthlyTotals, expenses[i][0], 3, NumberFormat.NumberOrZero(expenses[i][4]));
        }
        for (int i = 0; i < utilities.Count; i++)
            AddMonthlyAmount(monthlyTotals, utilities[i][0], 2,
                ExpenseDataCodec.Sum(utilities[i], 1));

        months = new List<string>();
        totals = new List<decimal[]>();
        DateTime cursor = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        for (int i = 11; i >= 0; i--)
        {
            DateTime month = cursor.AddMonths(-i);
            string key = month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            months.Add(key);
            decimal[] values;
            if (!monthlyTotals.TryGetValue(key, out values))
                values = new decimal[4];
            totals.Add(values);
        }
    }

    internal static void ComputeMonthSpend(
        string dataDirectory,
        out decimal spent,
        out decimal utilitiesMonth)
    {
        spent = 0;
        utilitiesMonth = 0;
        string monthKey = DateTime.Now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        List<string[]> fuels = ExpenseDataStore.Load(dataDirectory, "fuel.dat");
        List<string[]> repairs = ExpenseDataStore.Load(dataDirectory, "repairs.dat");
        List<string[]> expenses = ExpenseDataStore.LoadOptional(dataDirectory, ExpenseDataCodec.ExpensesFile);
        List<string[]> utilities = ExpenseDataStore.Load(dataDirectory, "utilities.dat");
        for (int i = 0; i < fuels.Count; i++)
        {
            if (fuels[i].Length > 4 && fuels[i][0] != null &&
                fuels[i][0].StartsWith(monthKey, StringComparison.Ordinal))
                spent += NumberFormat.NumberOrZero(fuels[i][4]);
        }
        for (int i = 0; i < repairs.Count; i++)
        {
            if (repairs[i].Length > 7 && repairs[i][0] != null &&
                repairs[i][0].StartsWith(monthKey, StringComparison.Ordinal))
                spent += NumberFormat.NumberOrZero(repairs[i][7]);
        }
        for (int i = 0; i < expenses.Count; i++)
        {
            if (expenses[i].Length > 4 && expenses[i][0] != null &&
                expenses[i][0].StartsWith(monthKey, StringComparison.Ordinal))
                spent += NumberFormat.NumberOrZero(expenses[i][4]);
        }
        for (int i = 0; i < utilities.Count; i++)
        {
            if (utilities[i][0] != null &&
                utilities[i][0].StartsWith(monthKey, StringComparison.Ordinal))
                utilitiesMonth += ExpenseDataCodec.Sum(utilities[i], 1);
        }
    }

    internal static void AppendBudgetBlock(
        StringBuilder result,
        string dataDirectory,
        string currency,
        string nl,
        string monthKey,
        decimal spent,
        decimal utilitiesMonth)
    {
        decimal budget = ToSettings.GetBudgetMonth(dataDirectory);
        if (budget <= 0)
            return;
        decimal warnPct = ToSettings.GetBudgetWarnPct(dataDirectory);
        decimal pct = budget > 0 ? (spent * 100m) / budget : 0;
        result.Append(nl).Append(nl).Append((L10n.Get("label.monthly_budget") + " ")).Append(monthKey).Append(":")
            .Append(nl).Append((L10n.Get("summary.spent_total_colon") + " "))
            .Append(NumberFormat.Money(spent)).Append(" / ").Append(NumberFormat.Money(budget)).Append(" ").Append(currency)
            .Append(" (").Append(NumberFormat.Money(pct)).Append("%)")
            .Append(nl).Append((L10n.Get("summary.utilities_this_month") + " "))
            .Append(NumberFormat.Money(utilitiesMonth)).Append(" ").Append(currency);
        if (spent >= budget)
            result.Append(nl).Append(L10n.Get("summary.budget_exceeded_warn"));
        else if (pct >= warnPct)
            result.Append(nl).Append(L10n.Get("summary.budget_warn_symbol"))
                .Append(NumberFormat.Money(warnPct)).Append(L10n.Get("summary.pct_of_budget"));
    }

    internal static void AppendOverviewBeforeBudget(
        StringBuilder result,
        string dataDirectory,
        string currentCar,
        string currency,
        List<string[]> fuels,
        List<string[]> repairs,
        List<string[]> expenses,
        List<string[]> utilities,
        out Dictionary<string, decimal[]> monthlyTotals,
        out decimal yearFuel,
        out decimal yearRepair,
        out decimal yearExpense,
        out decimal yearUtility,
        out decimal currentMileage,
        out decimal lastOilMileage,
        out decimal lastTimingMileage,
        out string lastOilDate,
        out string lastTimingDate,
        out string monthKey,
        out decimal monthCarSpend,
        out decimal monthUtilitySpend)
    {
        decimal fuelTotal = 0;
        decimal repairTotal = 0;
        decimal expenseTotal = 0;
        decimal utilityTotal = 0;
        yearFuel = 0;
        yearRepair = 0;
        yearExpense = 0;
        yearUtility = 0;
        decimal purposePersonal = 0;
        decimal purposeWork = 0;
        decimal purposeOther = 0;
        bool anyPurpose = false;
        Dictionary<string, decimal[]> stationStats = new Dictionary<string, decimal[]>(
            StringComparer.OrdinalIgnoreCase);
        string yearPrefix = DateTime.Now.ToString("yyyy", CultureInfo.InvariantCulture);
        currentMileage = 0;
        decimal minimumMileage = Decimal.MaxValue;
        decimal maximumMileage = 0;
        lastOilMileage = 0;
        lastTimingMileage = 0;
        lastOilDate = "";
        lastTimingDate = "";
        Dictionary<string, decimal> byCategory = new Dictionary<string, decimal>();
        monthlyTotals = new Dictionary<string, decimal[]>();

        for (int i = 0; i < fuels.Count; i++)
        {
            string[] row = fuels[i];
            decimal amount = NumberFormat.NumberOrZero(row[4]);
            AddMonthlyAmount(monthlyTotals, row[0], 0, amount);
            if (row[1] != currentCar)
                continue;
            fuelTotal += amount;
            if (row[0] != null && row[0].StartsWith(yearPrefix, StringComparison.Ordinal))
                yearFuel += amount;
            string purpose = ExpenseDataCodec.GetPurpose(row);
            if (purpose.Length > 0)
            {
                anyPurpose = true;
                if (String.Equals(purpose, "Личный", StringComparison.OrdinalIgnoreCase))
                    purposePersonal += amount;
                else if (String.Equals(purpose, "Работа", StringComparison.OrdinalIgnoreCase))
                    purposeWork += amount;
                else
                    purposeOther += amount;
            }
            string station = ExpenseDataCodec.GetStation(row);
            if (station.Length > 0)
            {
                decimal price = NumberFormat.NumberOrZero(RecordPresenter.FieldAt(row, 5));
                if (price <= 0)
                {
                    decimal liters = NumberFormat.NumberOrZero(row[3]);
                    if (liters > 0)
                        price = amount / liters;
                }
                decimal[] bucket;
                if (!stationStats.TryGetValue(station, out bucket))
                {
                    bucket = new decimal[2];
                    stationStats[station] = bucket;
                }
                bucket[0] += 1;
                bucket[1] += price;
            }
            MileageAdvisor.AddMileageReading(row[2], ref currentMileage, ref minimumMileage, ref maximumMileage);
        }

        for (int i = 0; i < repairs.Count; i++)
        {
            string[] row = repairs[i];
            decimal amount = NumberFormat.NumberOrZero(row[7]);
            AddMonthlyAmount(monthlyTotals, row[0], 1, amount);
            if (row[1] != currentCar)
                continue;
            repairTotal += amount;
            if (row[0] != null && row[0].StartsWith(yearPrefix, StringComparison.Ordinal))
                yearRepair += amount;
            decimal mileage;
            if (!NumberFormat.TryNumber(row[2], out mileage) || mileage < 0)
                mileage = -1;
            if (mileage >= 0)
                MileageAdvisor.AddMileageReading(row[2], ref currentMileage, ref minimumMileage, ref maximumMileage);
            if (!byCategory.ContainsKey(row[3]))
                byCategory.Add(row[3], 0);
            byCategory[row[3]] += amount;
            if (mileage < 0)
                continue;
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

        for (int i = 0; i < expenses.Count; i++)
        {
            string[] row = expenses[i];
            if (row.Length < 5)
                continue;
            decimal amount = NumberFormat.NumberOrZero(row[4]);
            AddMonthlyAmount(monthlyTotals, row[0], 3, amount);
            if (row[1] == currentCar)
            {
                expenseTotal += amount;
                if (row[0] != null && row[0].StartsWith(yearPrefix, StringComparison.Ordinal))
                    yearExpense += amount;
            }
        }

        for (int i = 0; i < utilities.Count; i++)
        {
            decimal amount = ExpenseDataCodec.Sum(utilities[i], 1);
            utilityTotal += amount;
            AddMonthlyAmount(monthlyTotals, utilities[i][0], 2, amount);
            if (utilities[i][0] != null && utilities[i][0].StartsWith(yearPrefix, StringComparison.Ordinal))
                yearUtility += amount;
        }

        result.Append(currentCar).Append(CarsMeta.HeaderSuffix(dataDirectory, currentCar));
        CarPassport passport = CarsMeta.Get(dataDirectory, currentCar);
        if (passport.Vin.Length > 0 || passport.TankLiters.Length > 0 || passport.Note.Length > 0)
        {
            result.Append("\n");
            if (passport.Vin.Length > 0)
                result.Append("VIN: ").Append(passport.Vin);
            if (passport.TankLiters.Length > 0)
            {
                if (passport.Vin.Length > 0)
                    result.Append(" · ");
                result.Append((L10n.Get("label.tank_short") + " ")).Append(passport.TankLiters).Append((" " + L10n.Get("unit.liters_short")));
            }
            if (passport.Note.Length > 0)
                result.Append("\n").Append(passport.Note);
        }
        result.Append(("\n\n" + L10n.Get("summary.fuel_section_colon") + " ")).Append(NumberFormat.Money(fuelTotal)).Append(" " + currency)
            .Append(("\n" + L10n.Get("summary.repairs_section_colon") + " ")).Append(NumberFormat.Money(repairTotal)).Append(" " + currency)
            .Append(("\n" + L10n.Get("summary.expenses_section_colon") + " ")).Append(NumberFormat.Money(expenseTotal)).Append(" " + currency);

        if (anyPurpose)
        {
            result.Append(("\n\n" + L10n.Get("report.fuel_by_purpose_colon")))
                .Append(("\n" + L10n.Get("purpose.personal_colon") + " ")).Append(NumberFormat.Money(purposePersonal)).Append(" " + currency)
                .Append(("\n" + L10n.Get("purpose.work_colon") + " ")).Append(NumberFormat.Money(purposeWork)).Append(" " + currency);
            if (purposeOther > 0)
                result.Append(("\n" + L10n.Get("report.other_colon") + " ")).Append(NumberFormat.Money(purposeOther)).Append(" " + currency);
        }

        if (stationStats.Count > 0)
        {
            result.Append(("\n\n" + L10n.Get("label.station_colon")));
            List<string> stationNames = new List<string>(stationStats.Keys);
            stationNames.Sort(StringComparer.OrdinalIgnoreCase);
            for (int s = 0; s < stationNames.Count; s++)
            {
                decimal[] bucket = stationStats[stationNames[s]];
                int count = (int)bucket[0];
                decimal avg = count > 0 ? bucket[1] / count : 0;
                result.Append("\n").Append(stationNames[s])
                    .Append(": ").Append(count.ToString(CultureInfo.InvariantCulture))
                    .Append((" " + L10n.Get("summary.dot_avg") + " ")).Append(NumberFormat.Money(avg)).Append(" " + currency).Append(L10n.Get("unit.per_liter"));
            }
        }

        result.Append(("\n" + L10n.Get("summary.counted_cost_per_km") + " "))
            .Append(minimumMileage != Decimal.MaxValue && maximumMileage > minimumMileage
                ? NumberFormat.Money((fuelTotal + repairTotal + expenseTotal) / (maximumMileage - minimumMileage)) + " " + currency + L10n.Get("unit.per_km")
                : L10n.Get("forecast.insufficient_mileage"))
            .Append(("\n\n" + L10n.Get("report.repairs_by_cat_colon")));
        foreach (KeyValuePair<string, decimal> pair in byCategory)
            result.Append("\n").Append(pair.Key).Append(": ").Append(NumberFormat.Money(pair.Value)).Append(" " + currency);
        result.Append(("\n\n" + L10n.Get("summary.utilities_all_time") + " ")).Append(NumberFormat.Money(utilityTotal)).Append(" " + currency);

        monthKey = DateTime.Now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        decimal monthFuel = 0, monthRepair = 0, monthExpense = 0, monthUtility = 0;
        decimal[] monthBucket;
        if (monthlyTotals.TryGetValue(monthKey, out monthBucket))
        {
            monthFuel = monthBucket[0];
            monthRepair = monthBucket[1];
            monthUtility = monthBucket[2];
            monthExpense = monthBucket.Length > 3 ? monthBucket[3] : 0;
        }
        monthCarSpend = monthFuel + monthRepair + monthExpense;
        monthUtilitySpend = monthUtility;
    }

    internal static void AppendYearAndMonthlyBreakdown(
        StringBuilder result,
        string currency,
        string yearPrefix,
        decimal yearFuel,
        decimal yearRepair,
        decimal yearExpense,
        decimal yearUtility,
        Dictionary<string, decimal[]> monthlyTotals)
    {
        result.Append(("\n\n" + L10n.Get("summary.year_totals") + " ")).Append(yearPrefix).Append(":")
            .Append(("\n" + L10n.Get("label.fuel_colon") + " ")).Append(NumberFormat.Money(yearFuel)).Append(" " + currency)
            .Append(("\n" + L10n.Get("label.repairs_colon") + " ")).Append(NumberFormat.Money(yearRepair)).Append(" " + currency)
            .Append(("\n" + L10n.Get("label.expenses_colon") + " ")).Append(NumberFormat.Money(yearExpense)).Append(" " + currency)
            .Append(("\n" + L10n.Get("label.utilities_colon") + " ")).Append(NumberFormat.Money(yearUtility)).Append(" " + currency)
            .Append(("\n" + L10n.Get("report.total_colon") + " ")).Append(NumberFormat.Money(yearFuel + yearRepair + yearExpense + yearUtility))
            .Append(" " + currency)
            .Append(("\n\n" + L10n.Get("summary.monthly_expenses_12")));

        List<string> months = new List<string>(monthlyTotals.Keys);
        months.Sort(StringComparer.Ordinal);
        int firstMonth = Math.Max(0, months.Count - 12);
        for (int i = firstMonth; i < months.Count; i++)
        {
            decimal[] totals = monthlyTotals[months[i]];
            result.Append("\n").Append(months[i])
                .Append((L10n.Get("summary.colon_fuel") + " ")).Append(NumberFormat.Money(totals[0]))
                .Append((L10n.Get("summary.comma_repairs") + " ")).Append(NumberFormat.Money(totals[1]))
                .Append((L10n.Get("summary.comma_utilities") + " ")).Append(NumberFormat.Money(totals[2]))
                .Append((L10n.Get("summary.comma_expenses") + " ")).Append(NumberFormat.Money(totals.Length > 3 ? totals[3] : 0)).Append(" " + currency);
        }
    }

    private static void AddMonthlyAmount(Dictionary<string, decimal[]> totals,
        string date, int category, decimal amount)
    {
        DateTime month;
        if (date == null || date.Length < 7 ||
            !DateTime.TryParseExact(date.Substring(0, 7), "yyyy-MM",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out month))
            return;

        string key = month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        decimal[] monthly;
        if (!totals.TryGetValue(key, out monthly))
        {
            monthly = new decimal[4];
            totals.Add(key, monthly);
        }
        monthly[category] += amount;
    }
}
