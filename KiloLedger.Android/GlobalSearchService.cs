using System;
using System.Collections.Generic;
using System.Text;
using KiloLedger.Localization;

namespace KiloLedger.Android;

internal sealed class SearchHit
{
    public string Section;
    public string Label;
    public int SourceIndex;
    public string Car;
    public string[] Row;
}

internal static class GlobalSearchService
{
    internal static List<SearchHit> FindHits(string dataDirectory, string query)
    {
        string q = (query ?? "").ToLowerInvariant();
        List<SearchHit> hits = new List<SearchHit>();
        Collect(dataDirectory, hits, RecordPresenter.Fuel, "fuel.dat", L10n.Get("label.fuel_entry"), q,
            delegate(string[] row)
            {
                return RecordPresenter.FieldAt(row, 6) + " " + ExpenseDataCodec.GetPurpose(row) + " " +
                    ExpenseDataCodec.GetStation(row) + " " + RecordPresenter.FieldAt(row, 1);
            });
        Collect(dataDirectory, hits, RecordPresenter.Repairs, "repairs.dat", L10n.Get("tab.repairs"), q,
            delegate(string[] row)
            {
                return RecordPresenter.FieldAt(row, 3) + " " + RecordPresenter.FieldAt(row, 4) + " " +
                    RecordPresenter.FieldAt(row, 5) + " " + RecordPresenter.FieldAt(row, 8) + " " +
                    RecordPresenter.FieldAt(row, 1);
            });
        Collect(dataDirectory, hits, RecordPresenter.Expenses, ExpenseDataCodec.ExpensesFile, L10n.Get("tab.expenses"), q,
            delegate(string[] row)
            {
                return RecordPresenter.FieldAt(row, 2) + " " + RecordPresenter.FieldAt(row, 3) + " " +
                    RecordPresenter.FieldAt(row, 5) + " " + RecordPresenter.FieldAt(row, 1);
            });
        Collect(dataDirectory, hits, RecordPresenter.Utilities, "utilities.dat", L10n.Get("tab.utilities"), q,
            delegate(string[] row)
            {
                StringBuilder sb = new StringBuilder(RecordPresenter.FieldAt(row, 0));
                for (int i = 0; i < ExpenseDataStore.UtilityLabels.Length && i + 1 < row.Length; i++)
                    sb.Append(' ').Append(ExpenseDataStore.GetUtilityLabel(i)).Append(' ').Append(row[i + 1]);
                return sb.ToString();
            });
        return hits;
    }

    private static void Collect(
        string dataDirectory,
        List<SearchHit> hits,
        string section,
        string fileName,
        string sectionLabel,
        string queryLower,
        Func<string[], string> haystack)
    {
        List<string[]> rows = ExpenseDataStore.LoadOptional(dataDirectory, fileName);
        for (int i = 0; i < rows.Count; i++)
        {
            string[] row = rows[i];
            string text = haystack(row) ?? "";
            if (text.ToLowerInvariant().IndexOf(queryLower, StringComparison.Ordinal) < 0)
                continue;
            string date = RecordPresenter.FieldAt(row, 0);
            string detail = NumberFormat.ShortText(text.Trim(), 40);
            SearchHit hit = new SearchHit();
            hit.Section = section;
            hit.SourceIndex = i;
            hit.Car = section == RecordPresenter.Utilities ? "" : RecordPresenter.FieldAt(row, 1);
            hit.Row = row;
            hit.Label = sectionLabel + " · " + date +
                (hit.Car.Length > 0 ? " · " + hit.Car : "") + " — " + detail;
            hits.Add(hit);
        }
    }
}
