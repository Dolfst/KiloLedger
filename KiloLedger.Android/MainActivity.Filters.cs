using System;
using System.Collections.Generic;
using KiloLedger.Localization;

namespace KiloLedger.Android;

public sealed partial class MainActivity
{
    private void EditRepairFilter()
    {
        List<string> categories = new List<string> { AllCategories };
        categories.AddRange(ExpenseDataStore.LoadRepairCategories(DataDirectory));
        List<EditorField> fields = new List<EditorField>
        {
            EditorField.Option(L10n.Get("label.category"), filterCategory, categories.ToArray(), true),
            EditorField.Date(L10n.Get("label.date_from"), filterDateFrom, false),
            EditorField.Date(L10n.Get("label.date_to"), filterDateTo, false),
            EditorField.Text(L10n.Get("label.name_or_item"), filterText, false)
        };
        RenderEditor(L10n.Get("title.repair_filter"), fields,
            delegate(string[] values)
            {
                if (values[1].Length > 0 && values[2].Length > 0 &&
                    String.CompareOrdinal(values[1], values[2]) > 0)
                    throw new InvalidOperationException(L10n.Get("error.period_start_after_end"));
                filterCategory = values[0];
                filterDateFrom = values[1];
                filterDateTo = values[2];
                filterText = values[3];
                RefreshRecords();
            });
    }

    private void EditFuelFilter()
    {
        List<string> stationFilterOptions = new List<string> { "" };
        string[] knownStations = StationFieldOptions(fuelFilterStation);
        for (int i = 0; i < knownStations.Length; i++)
        {
            if (knownStations[i].Length > 0)
                stationFilterOptions.Add(knownStations[i]);
        }
        List<EditorField> fields = new List<EditorField>
        {
            EditorField.Date(L10n.Get("label.date_from"), fuelFilterDateFrom, false),
            EditorField.Date(L10n.Get("label.date_to"), fuelFilterDateTo, false),
            EditorField.Text(L10n.Get("error.odometer_liters_cost"), fuelFilterText, false),
            EditorField.Option(L10n.Get("label.purpose"), fuelFilterPurpose,
                PurposeFieldOptions(fuelFilterPurpose), false),
            EditorField.Option(L10n.Get("label.station_brand"), fuelFilterStation,
                stationFilterOptions.ToArray(), false)
        };
        RenderEditor(L10n.Get("title.fuel_filter"), fields,
            delegate(string[] values)
            {
                if (values[0].Length > 0 && values[1].Length > 0 &&
                    String.CompareOrdinal(values[0], values[1]) > 0)
                    throw new InvalidOperationException(L10n.Get("error.period_start_after_end"));
                fuelFilterDateFrom = values[0];
                fuelFilterDateTo = values[1];
                fuelFilterText = values[2];
                fuelFilterPurpose = values[3];
                fuelFilterStation = values.Length > 4 ? values[4] : "";
                RefreshRecords();
            });
    }

    private void EditSectionFilter()
    {
        if (selectedSection == Fuel)
            EditFuelFilter();
        else if (selectedSection == Repairs)
            EditRepairFilter();
    }

    private void ResetSectionFilter()
    {
        if (selectedSection == Fuel)
        {
            fuelFilterDateFrom = "";
            fuelFilterDateTo = "";
            fuelFilterText = "";
            fuelFilterPurpose = "";
            fuelFilterStation = "";
        }
        else if (selectedSection == Repairs)
        {
            filterCategory = AllCategories;
            filterDateFrom = "";
            filterDateTo = "";
            filterText = "";
        }
        RefreshRecords();
    }

    private bool HasCurrentFilter()
    {
        return selectedSection == Fuel ? HasFuelFilter() :
            selectedSection == Repairs && HasRepairFilter();
    }

    private bool HasFuelFilter()
    {
        return fuelFilterDateFrom.Length > 0 || fuelFilterDateTo.Length > 0 ||
            fuelFilterText.Length > 0 || fuelFilterPurpose.Length > 0 ||
            fuelFilterStation.Length > 0;
    }

    private bool HasRepairFilter()
    {
        return filterCategory != AllCategories || filterDateFrom.Length > 0 ||
            filterDateTo.Length > 0 || filterText.Length > 0;
    }

    private bool MatchesRepairFilter(string[] row)
    {
        if (filterCategory != AllCategories &&
            !String.Equals(row[3], filterCategory, StringComparison.OrdinalIgnoreCase))
            return false;
        if (filterDateFrom.Length > 0 && String.CompareOrdinal(row[0], filterDateFrom) < 0)
            return false;
        if (filterDateTo.Length > 0 && String.CompareOrdinal(row[0], filterDateTo) > 0)
            return false;
        if (filterText.Length > 0)
        {
            string text = (row[4] + " " + row[5]).ToLowerInvariant();
            if (text.IndexOf(filterText.Trim().ToLowerInvariant(), StringComparison.Ordinal) < 0)
                return false;
        }
        return true;
    }

    private bool MatchesFuelFilter(string[] row)
    {
        if (fuelFilterDateFrom.Length > 0 &&
            String.CompareOrdinal(row[0], fuelFilterDateFrom) < 0)
            return false;
        if (fuelFilterDateTo.Length > 0 &&
            String.CompareOrdinal(row[0], fuelFilterDateTo) > 0)
            return false;
        if (fuelFilterPurpose.Length > 0 &&
            !String.Equals(ExpenseDataCodec.GetPurpose(row), fuelFilterPurpose,
                StringComparison.OrdinalIgnoreCase))
            return false;
        if (fuelFilterStation.Length > 0 &&
            !String.Equals(ExpenseDataCodec.GetStation(row), fuelFilterStation,
                StringComparison.OrdinalIgnoreCase))
            return false;
        if (fuelFilterText.Length > 0)
        {
            string text = (row[2] + " " + row[3] + " " + row[4] + " " +
                FieldAt(row, 5) + " " + FieldAt(row, 6) + " " +
                ExpenseDataCodec.GetPurpose(row) + " " +
                ExpenseDataCodec.GetStation(row)).ToLowerInvariant();
            if (text.IndexOf(fuelFilterText.Trim().ToLowerInvariant(),
                StringComparison.Ordinal) < 0)
                return false;
        }
        return true;
    }
}
