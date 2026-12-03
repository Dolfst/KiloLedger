using KiloLedger.Localization;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace CarExpenses
{
    public partial class Form1
    {
        private delegate void CategoryStringAction(string value);
        private delegate void CategoryRenameAction(string oldName, string newName);
        private delegate void RecordSaveAction(string[] values);

        private void ShowRecords(string section)
        {
            screenType = "records";
            homeCarLabel = null;
            homeLogoPanel = null;
            homeButtonsPanel = null;
            screenHeading = null;
            summaryBox = null;
            homeButtons = null;
            currentSection = section;
            Controls.Clear();
            string displaySection = SectionDisplayName(section);
            Text = displaySection;

            screenHeading = new Label();
            string heading = section == UtilitiesSection ? displaySection : displaySection + ": " + currentCar;
            if (HasActiveFilter(section))
                heading += (" " + L10n.Get("label.filter_bracket"));
            screenHeading.Text = heading;
            StyleHeading(screenHeading);
            Controls.Add(screenHeading);

            recordList = new ListBox();
            recordList.BackColor = Color.White;
            recordList.ForeColor = Color.FromArgb(35, 51, 70);
            Controls.Add(recordList);

            displayedRecords = new List<string[]>();
            displayedRecordIndexes = new List<int>();
            List<string[]> records;
            try
            {
                if (section == FuelSection)
                    records = DataStore.LoadFuel();
                else if (section == RepairSection)
                    records = DataStore.LoadRepairs();
                else if (section == ExpensesSection)
                    records = DataStore.LoadExpenses();
                else
                    records = DataStore.LoadUtilities();
            }
            catch (Exception ex)
            {
                MessageBox.Show((L10n.Get("error.read_records_failed") + " ") + ex.Message, L10n.Get("title.error"));
                ShowHome();
                return;
            }

            for (int i = records.Count - 1; i >= 0; i--)
            {
                string[] row = records[i];
                if (section != UtilitiesSection && row[1] != currentCar)
                    continue;
                if (section == RepairSection && !MatchesRepairFilter(row))
                    continue;
                if (section == FuelSection && !MatchesFuelFilter(row))
                    continue;
                if (section == ExpensesSection && !MatchesExpenseFilter(row))
                    continue;

                displayedRecords.Add(row);
                displayedRecordIndexes.Add(i);
                if (section == FuelSection)
                    recordList.Items.Add(FormatFuel(row, records));
                else if (section == RepairSection)
                    recordList.Items.Add(row[0] + " " + row[3] + ": " +
                        ShortText(row[4], 18) + " " + row[7] + " " + Cur());
                else if (section == ExpensesSection)
                    recordList.Items.Add(row[0] + " " + row[2] + ": " +
                        ShortText(row[3], 18) + " " + row[4] + " " + Cur());
                else
                    recordList.Items.Add(row[0] + "  " + Money(UtilityTotal(row)) + " " + Cur());
            }
            if (recordList.Items.Count == 0)
            {
                recordList.Items.Add(HasActiveFilter(section)
                    ? L10n.Get("msg.no_records_for_filter")
                    : L10n.Get("msg.no_records_actions_add"));
            }

            MainMenu menu = new MainMenu();
            MenuItem actions = CreateMenuItem(L10n.Get("menu.actions"));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.add"), new EventHandler(AddCurrentRecord)));
            if (section == FuelSection)
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.quick_fuel"), new EventHandler(QuickFuelFromMenu)));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("label.templates"), new EventHandler(ManageTemplatesFromMenu)));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.details"), new EventHandler(ShowRecordDetails)));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.edit"), new EventHandler(EditCurrentRecord)));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.delete"), new EventHandler(DeleteCurrentRecord)));
            if (section == FuelSection || section == RepairSection || section == ExpensesSection)
            {
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.attach_receipt"), new EventHandler(OpenReceiptPhoto)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.delete_receipt"), new EventHandler(DeleteReceiptPhoto)));
            }
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("title.search"), new EventHandler(ShowGlobalSearch)));
            if (section == FuelSection)
            {
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("label.filter"), new EventHandler(EditFuelFilter)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.reset_filter"), new EventHandler(ResetFuelFilter)));
            }
            else if (section == RepairSection)
            {
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("label.filter"), new EventHandler(EditRepairFilter)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.reset_filter"), new EventHandler(ResetRepairFilter)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("tab.categories"), new EventHandler(ManageRepairCategoriesFromMenu)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("title.add_category"), new EventHandler(AddRepairCategory)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("title.rename_category"), new EventHandler(RenameRepairCategory)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("title.delete_category"), new EventHandler(DeleteRepairCategory)));
            }
            else if (section == ExpensesSection)
            {
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("label.filter"), new EventHandler(EditExpenseFilter)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.reset_filter"), new EventHandler(ResetExpenseFilter)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("tab.categories"), new EventHandler(ManageExpenseCategoriesFromMenu)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("title.add_category"), new EventHandler(AddExpenseCategory)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("title.rename_category"), new EventHandler(RenameExpenseCategory)));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("title.delete_category"), new EventHandler(DeleteExpenseCategory)));
            }
            menu.MenuItems.Add(actions);
            menu.MenuItems.Add(CreateMenuItem(L10n.Get("button.back"), new EventHandler(ShowHomeFromMenu)));
            Menu = menu;
            LayoutScreen();
        }

        private bool HasActiveFilter(string section)
        {
            if (section == FuelSection)
                return fuelFilterDateFrom != "" || fuelFilterDateTo != "" || fuelFilterText != "";
            if (section == RepairSection)
                return filterCategory != AllCategoriesToken || filterDateFrom != "" ||
                    filterDateTo != "" || filterText != "";
            if (section == ExpensesSection)
                return expenseFilterCategory != AllCategoriesToken || expenseFilterDateFrom != "" ||
                    expenseFilterDateTo != "" || expenseFilterText != "";
            return false;
        }

        private static bool MatchesDateAndTextFilter(string date, string dateFrom, string dateTo,
            string filterTextValue, string searchableText)
        {
            if (dateFrom != "" && String.CompareOrdinal(date, dateFrom) < 0)
                return false;
            if (dateTo != "" && String.CompareOrdinal(date, dateTo) > 0)
                return false;
            if (filterTextValue != "")
            {
                string hay = (searchableText ?? "").ToLower(CultureInfo.CurrentCulture);
                if (hay.IndexOf(filterTextValue.ToLower(CultureInfo.CurrentCulture)) < 0)
                    return false;
            }
            return true;
        }

        private bool MatchesRepairFilter(string[] row)
        {
            if (filterCategory != AllCategoriesToken &&
                !String.Equals(row[3], filterCategory, StringComparison.OrdinalIgnoreCase))
                return false;
            return MatchesDateAndTextFilter(row[0], filterDateFrom, filterDateTo, filterText,
                row[4] + " " + row[5]);
        }

        private bool MatchesExpenseFilter(string[] row)
        {
            if (expenseFilterCategory != AllCategoriesToken &&
                !String.Equals(FieldAt(row, 2), expenseFilterCategory, StringComparison.OrdinalIgnoreCase))
                return false;
            return MatchesDateAndTextFilter(row[0], expenseFilterDateFrom, expenseFilterDateTo,
                expenseFilterText,
                FieldAt(row, 2) + " " + FieldAt(row, 3) + " " + FieldAt(row, 4) + " " + FieldAt(row, 5));
        }

        private bool MatchesFuelFilter(string[] row)
        {
            return MatchesDateAndTextFilter(row[0], fuelFilterDateFrom, fuelFilterDateTo, fuelFilterText,
                row[2] + " " + row[3] + " " + row[4] + " " + FieldAt(row, 5) + " " + FieldAt(row, 6));
        }

        private bool EditSectionFilter(string title, string[] categorySource, string textPrompt,
            ref string category, ref string dateFrom, ref string dateTo, ref string text, bool withCategory)
        {
            EntryField[] fields;
            if (withCategory)
            {
                string allLabel = L10n.Get("filter.all_categories");
                List<string> categories = new List<string>();
                categories.Add(allLabel);
                categories.AddRange(categorySource);
                string currentCategory = category == AllCategoriesToken ? allLabel : category;
                fields = new EntryField[]
                {
                    new EntryField(L10n.Get("label.category"), currentCategory, categories.ToArray(), true),
                    new EntryField(L10n.Get("label.date_from_fmt"), dateFrom, "date", false),
                    new EntryField(L10n.Get("label.date_to_fmt"), dateTo, "date", false),
                    new EntryField(textPrompt, text, "text", false)
                };
            }
            else
            {
                fields = new EntryField[]
                {
                    new EntryField(L10n.Get("label.date_from_fmt"), dateFrom, "date", false),
                    new EntryField(L10n.Get("label.date_to_fmt"), dateTo, "date", false),
                    new EntryField(textPrompt, text, "text", false)
                };
            }

            using (EntryEditorForm editor = new EntryEditorForm(title, fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return false;
                string[] values = editor.Values;
                int offset = withCategory ? 1 : 0;
                if (values[offset] != "" && values[offset + 1] != "" &&
                    String.CompareOrdinal(values[offset], values[offset + 1]) > 0)
                {
                    MessageBox.Show(L10n.Get("error.period_start_after_end"), L10n.Get("label.filter"));
                    return false;
                }
                if (withCategory)
                {
                    string allLabel = L10n.Get("filter.all_categories");
                    category = (values[0] == allLabel || values[0] == AllCategoriesToken)
                        ? AllCategoriesToken : values[0];
                }
                dateFrom = values[offset];
                dateTo = values[offset + 1];
                text = values[offset + 2];
                return true;
            }
        }

        private void EditFuelFilter(object sender, EventArgs e)
        {
            string unused = "";
            if (EditSectionFilter(L10n.Get("title.fuel_filter"), null, L10n.Get("error.odometer_liters_cost"),
                ref unused, ref fuelFilterDateFrom, ref fuelFilterDateTo, ref fuelFilterText, false))
                ShowRecords(FuelSection);
        }

        private void ResetFuelFilter(object sender, EventArgs e)
        {
            fuelFilterDateFrom = "";
            fuelFilterDateTo = "";
            fuelFilterText = "";
            ShowRecords(FuelSection);
        }

        private void EditRepairFilter(object sender, EventArgs e)
        {
            if (EditSectionFilter(L10n.Get("title.repair_filter"), DataStore.LoadRepairCategories(),
                L10n.Get("label.name_or_item"),
                ref filterCategory, ref filterDateFrom, ref filterDateTo, ref filterText, true))
                ShowRecords(RepairSection);
        }

        private void ResetRepairFilter(object sender, EventArgs e)
        {
            filterCategory = AllCategoriesToken;
            filterDateFrom = "";
            filterDateTo = "";
            filterText = "";
            ShowRecords(RepairSection);
        }

        private void EditExpenseFilter(object sender, EventArgs e)
        {
            if (EditSectionFilter(L10n.Get("title.expense_categories"), DataStore.LoadExpenseCategories(),
                L10n.Get("label.name_or_item"),
                ref expenseFilterCategory, ref expenseFilterDateFrom, ref expenseFilterDateTo,
                ref expenseFilterText, true))
                ShowRecords(ExpensesSection);
        }

        private void ResetExpenseFilter(object sender, EventArgs e)
        {
            expenseFilterCategory = AllCategoriesToken;
            expenseFilterDateFrom = "";
            expenseFilterDateTo = "";
            expenseFilterText = "";
            ShowRecords(ExpensesSection);
        }

        private void ManageCategoriesMenu(string title, EventHandler addHandler,
            EventHandler renameHandler, EventHandler deleteHandler, object sender, EventArgs e)
        {
            string[] actions = new string[] { L10n.Get("button.add"), L10n.Get("button.rename"), L10n.Get("button.delete") };
            using (EntryEditorForm pick = new EntryEditorForm(title,
                new EntryField[] {
                    new EntryField(L10n.Get("label.action"), actions[0], actions, true)
                }))
            {
                if (pick.ShowDialog() != DialogResult.OK)
                    return;
                string chosen = pick.Values[0];
                if (chosen == actions[0])
                    addHandler(sender, e);
                else if (chosen == actions[1])
                    renameHandler(sender, e);
                else if (chosen == actions[2])
                    deleteHandler(sender, e);
            }
        }

        private void ManageExpenseCategoriesFromMenu(object sender, EventArgs e)
        {
            ManageCategoriesMenu(L10n.Get("title.expense_categories"),
                new EventHandler(AddExpenseCategory),
                new EventHandler(RenameExpenseCategory),
                new EventHandler(DeleteExpenseCategory),
                sender, e);
        }

        private void ManageRepairCategoriesFromMenu(object sender, EventArgs e)
        {
            ManageCategoriesMenu(L10n.Get("title.repair_categories"),
                new EventHandler(AddRepairCategory),
                new EventHandler(RenameRepairCategory),
                new EventHandler(DeleteRepairCategory),
                sender, e);
        }

        private void PromptAddCategory(string title, string section, object sender, CategoryStringAction addAction)
        {
            EntryField[] fields = new EntryField[] { new EntryField(L10n.Get("label.name"), "", "text", true) };
            using (EntryEditorForm editor = new EntryEditorForm(title, fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string value = editor.Values[0];
                if (!TrySave(delegate { addAction(value); }))
                    return;
            }
            if (sender != null && screenType == "records" && currentSection == section)
                ShowRecords(section);
        }

        private void PromptRenameCategory(string title, string section, object sender,
            string[] categories, ref string activeFilter, CategoryRenameAction renameAction)
        {
            if (categories.Length == 0)
            {
                MessageBox.Show(L10n.Get("error.no_categories_to_rename"), L10n.Get("tab.categories"));
                return;
            }
            EntryField[] fields = new EntryField[]
            {
                new EntryField(L10n.Get("label.category"), categories[0], categories, true),
                new EntryField(L10n.Get("label.new_name"), "", "text", true)
            };
            using (EntryEditorForm editor = new EntryEditorForm(title, fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string[] values = editor.Values;
                if (!TrySave(delegate { renameAction(values[0], values[1]); }))
                    return;
                if (String.Equals(activeFilter, values[0], StringComparison.OrdinalIgnoreCase))
                    activeFilter = values[1].Trim();
            }
            if (sender != null && screenType == "records" && currentSection == section)
                ShowRecords(section);
        }

        private void PromptDeleteCategory(string title, string section, object sender,
            string[] categories, ref string activeFilter, CategoryStringAction deleteAction)
        {
            if (categories.Length == 0)
            {
                MessageBox.Show(L10n.Get("error.no_categories_to_delete"), L10n.Get("tab.categories"));
                return;
            }
            EntryField[] fields = new EntryField[]
            {
                new EntryField(L10n.Get("label.category"), categories[0], categories, true)
            };
            using (EntryEditorForm editor = new EntryEditorForm(title, fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string name = editor.Values[0];
                if (!ConfirmAction(L10n.Get("title.confirmation"),
                    L10n.Get("confirm.delete_category_detail"),
                    L10n.Get("button.delete")))
                    return;
                if (!TrySave(delegate { deleteAction(name); }))
                    return;
                if (String.Equals(activeFilter, name, StringComparison.OrdinalIgnoreCase))
                    activeFilter = AllCategoriesToken;
            }
            if (sender != null && screenType == "records" && currentSection == section)
                ShowRecords(section);
        }

        private void AddRepairCategory(object sender, EventArgs e)
        {
            PromptAddCategory(L10n.Get("title.new_category"), RepairSection, sender,
                delegate(string name) { DataStore.AddRepairCategory(name); });
        }

        private void RenameRepairCategory(object sender, EventArgs e)
        {
            PromptRenameCategory(L10n.Get("title.rename_category"), RepairSection, sender,
                DataStore.LoadRepairCategories(), ref filterCategory,
                delegate(string oldName, string newName) { DataStore.RenameRepairCategory(oldName, newName); });
        }

        private void DeleteRepairCategory(object sender, EventArgs e)
        {
            PromptDeleteCategory(L10n.Get("title.delete_category"), RepairSection, sender,
                DataStore.LoadRepairCategories(), ref filterCategory,
                delegate(string name) { DataStore.DeleteRepairCategory(name); });
        }

        private void AddExpenseCategory(object sender, EventArgs e)
        {
            PromptAddCategory(L10n.Get("title.new_expense_category"), ExpensesSection, sender,
                delegate(string name) { DataStore.AddExpenseCategory(name); });
        }

        private void RenameExpenseCategory(object sender, EventArgs e)
        {
            PromptRenameCategory(L10n.Get("title.rename_expense_category"), ExpensesSection, sender,
                DataStore.LoadExpenseCategories(), ref expenseFilterCategory,
                delegate(string oldName, string newName) { DataStore.RenameExpenseCategory(oldName, newName); });
        }

        private void DeleteExpenseCategory(object sender, EventArgs e)
        {
            PromptDeleteCategory(L10n.Get("title.delete_expense_category"), ExpensesSection, sender,
                DataStore.LoadExpenseCategories(), ref expenseFilterCategory,
                delegate(string name) { DataStore.DeleteExpenseCategory(name); });
        }

        private string FormatFuel(string[] row, List<string[]> allRows)
        {
            string result = row[0] + "  " + row[2] + (" " + L10n.Get("unit.km") + "  ") +
                row[3] + (" " + L10n.Get("unit.liters_short") + "  ") + row[4] + " " + Cur();
            string station = GetStation(row);
            if (station.Length > 0)
                result += "  " + station;
            string purpose = GetPurpose(row);
            if (purpose.Length > 0)
                result += "  " + purpose;
            decimal consumption = FuelConsumption(row, allRows);
            if (consumption > 0)
                result += "  " + consumption.ToString("0.0", CultureInfo.InvariantCulture) +
                    (" " + L10n.Get("unit.l_per_100_short"));
            return result;
        }

        private decimal FuelConsumption(string[] row, List<string[]> allRows)
        {
            // л/100км только между полными баками; частичная заправка не замыкает интервал.
            if (!IsFullTank(row))
                return 0;

            decimal mileage;
            if (!DataStore.TryNumber(row[2], out mileage))
                return 0;

            for (int i = allRows.IndexOf(row) - 1; i >= 0; i--)
            {
                if (allRows[i][1] != row[1])
                    continue;
                if (!IsFullTank(allRows[i]))
                    continue;

                decimal previousMileage;
                decimal liters;
                if (DataStore.TryNumber(allRows[i][2], out previousMileage) &&
                    DataStore.TryNumber(row[3], out liters) &&
                    mileage > previousMileage)
                    return liters * 100 / (mileage - previousMileage);
            }
            return 0;
        }

        private static decimal UtilityTotal(string[] row)
        {
            decimal total = 0;
            for (int i = 1; i < row.Length && i <= 7; i++)
            {
                decimal value;
                if (DataStore.TryNumber(row[i], out value))
                    total += value;
            }
            return total;
        }

        private bool HasSelectedRecord()
        {
            return recordList != null && displayedRecords != null &&
                recordList.SelectedIndex >= 0 &&
                recordList.SelectedIndex < displayedRecords.Count;
        }

        private bool TryGetSelectedReceiptId(out string recordId)
        {
            recordId = null;
            if (!HasSelectedRecord())
            {
                MessageBox.Show(L10n.Get("error.select_record_first"), L10n.Get("button.attach_receipt"));
                return false;
            }
            string[] row = displayedRecords[recordList.SelectedIndex];
            recordId = RecordIds.GetId(row);
            if (String.IsNullOrEmpty(recordId))
            {
                MessageBox.Show(L10n.Get("error.record_no_stable_id"), L10n.Get("button.attach_receipt"));
                return false;
            }
            if (!DataStore.ReceiptExists(recordId))
            {
                MessageBox.Show(L10n.Get("error.no_receipt_for_record"), L10n.Get("button.attach_receipt"));
                return false;
            }
            return true;
        }

        private void ShowRecordDetails(object sender, EventArgs e)
        {
            if (!HasSelectedRecord())
            {
                MessageBox.Show(L10n.Get("error.select_record_first"), L10n.Get("title.accounting"));
                return;
            }

            string[] row = displayedRecords[recordList.SelectedIndex];
            string details;
            if (currentSection == FuelSection)
            {
                details = (L10n.Get("label.car_colon") + " ") + row[1] + ("\r\n" + L10n.Get("label.date_colon") + " ") + row[0] +
                    ("\r\n" + L10n.Get("label.odometer_colon") + " ") + row[2] + (" " + L10n.Get("msg.km_newline_liters") + " ") + row[3] +
                    ("\r\n" + L10n.Get("label.cost_colon") + " ") + row[4] + " " + Cur();
                string storedPrice = FieldAt(row, 5).Trim();
                decimal liters;
                decimal cost;
                if (storedPrice.Length > 0)
                    details += ("\r\n" + L10n.Get("label.price_per_liter_colon") + " ") + storedPrice + " " + Cur();
                else if (DataStore.TryNumber(row[3], out liters) && liters > 0 &&
                    DataStore.TryNumber(row[4], out cost))
                    details += ("\r\n" + L10n.Get("label.price_per_liter_colon") + " ") +
                        (cost / liters).ToString("0.00", CultureInfo.InvariantCulture) + " " + Cur();
                string station = GetStation(row);
                if (station.Length > 0)
                    details += ("\r\n" + L10n.Get("label.station_colon") + " ") + station;
                string comment = FieldAt(row, 6).Trim();
                if (comment.Length > 0)
                    details += ("\r\n" + L10n.Get("label.comment_colon") + " ") + comment;
                details += ("\r\n" + L10n.Get("label.full_tank_colon") + " ") +
                    (IsFullTank(row) ? L10n.Get("common.yes_lower") : L10n.Get("common.no_lower"));
                string purpose = GetPurpose(row);
                if (purpose.Length > 0)
                    details += ("\r\n" + L10n.Get("label.purpose_colon") + " ") + purpose;
                decimal consumption = FuelConsumption(row, DataStore.LoadFuel());
                if (consumption > 0)
                    details += ("\r\n" + L10n.Get("report.consumption_colon") + " ") +
                        consumption.ToString("0.0", CultureInfo.InvariantCulture) + (" " + L10n.Get("unit.l_per_100km"));
            }
            else if (currentSection == RepairSection)
            {
                details = (L10n.Get("label.car_colon") + " ") + row[1] + ("\r\n" + L10n.Get("label.date_colon") + " ") + row[0] +
                    ("\r\n" + L10n.Get("label.odometer_colon") + " ") + row[2] + (" " + L10n.Get("msg.km_newline_category") + " ") + row[3] +
                    ("\r\n" + L10n.Get("label.product_colon") + " ") + row[4] + ("\r\n" + L10n.Get("label.item_name_colon") + " ") + row[5] +
                    ("\r\n" + L10n.Get("label.quantity_colon") + " ") + row[6] + ("\r\n" + L10n.Get("label.amount_colon") + " ") + row[7] +
                    " " + Cur() + ("\r\n" + L10n.Get("label.comment_colon") + " ") + row[8];
            }
            else if (currentSection == ExpensesSection)
            {
                details = (L10n.Get("label.car_colon") + " ") + FieldAt(row, 1) +
                    ("\r\n" + L10n.Get("label.date_colon") + " ") + FieldAt(row, 0) +
                    ("\r\n" + L10n.Get("label.category") + ": ") + FieldAt(row, 2) +
                    ("\r\n" + L10n.Get("label.name") + ": ") + FieldAt(row, 3) +
                    ("\r\n" + L10n.Get("label.amount_colon") + " ") + FieldAt(row, 4) + " " + Cur();
                string comment = FieldAt(row, 5).Trim();
                if (comment.Length > 0)
                    details += ("\r\n" + L10n.Get("label.comment_colon") + " ") + comment;
            }
            else
            {
                int labelCount = DataStore.UtilityLabels.Length;
                details = FieldAt(row, 0) + "\r\n";
                for (int i = 0; i < labelCount; i++)
                    details += DataStore.GetUtilityLabel(i) + ": " + FieldAt(row, i + 1) + " " + Cur() + "\r\n";
                details += (L10n.Get("report.subtotal_colon") + " ") + Money(UtilityTotal(row)) + " " + Cur();
            }
            MessageBox.Show(details, L10n.Get("label.record"));
        }

        private EntryField[] BuildFuelFields(string date, string car, string[] cars, string kmLabel,
            string km, string liters, string cost, string price, string comment,
            string fullTank, string purpose, string station, bool requireValues, bool allowPurposeList)
        {
            return new EntryField[]
            {
                new EntryField(L10n.Get("label.date_fmt_lower"), date, "date", true),
                new EntryField(L10n.Get("label.vehicle"), car, cars, true),
                new EntryField(kmLabel, km, "number", requireValues),
                new EntryField(L10n.Get("label.liters"), liters, "number", requireValues),
                new EntryField((L10n.Get("label.cost_comma") + " ") + Cur(), cost, "number", requireValues),
                new EntryField((L10n.Get("label.price_per_liter_comma") + " ") + Cur(), price, "number", false),
                new EntryField(L10n.Get("label.comment"), comment, "text", false),
                new EntryField(L10n.Get("label.full_tank"), fullTank, "check", false),
                allowPurposeList
                    ? new EntryField(L10n.Get("label.purpose_hint"), purpose, PurposeOptions(purpose), false)
                    : new EntryField(L10n.Get("label.purpose"), purpose, "text", false),
                EntryField.Suggest(L10n.Get("label.station_brand"), station, StationOptions(station), false)
            };
        }

        private EntryField[] BuildRepairFields(string date, string car, string[] cars, string kmLabel,
            string km, string category, string[] categories, string part, string itemName,
            string qty, string amount, string comment, bool kmRequired, bool requirePartAndAmount)
        {
            return new EntryField[]
            {
                new EntryField(L10n.Get("label.date_fmt_lower"), date, "date", true),
                new EntryField(L10n.Get("label.vehicle"), car, cars, true),
                new EntryField(kmLabel, km, "number", kmRequired),
                new EntryField(L10n.Get("label.category"), category, categories, true),
                new EntryField(L10n.Get("label.product_part"), part, "text", requirePartAndAmount),
                new EntryField(L10n.Get("label.item_name"), itemName, "text", false),
                new EntryField(L10n.Get("label.quantity"), qty, "number", requirePartAndAmount),
                new EntryField((L10n.Get("label.amount_comma") + " ") + Cur(), amount, "number", requirePartAndAmount),
                new EntryField(L10n.Get("label.comment"), comment, "text", false)
            };
        }

        private EntryField[] BuildExpenseFields(string date, string car, string[] cars,
            string category, string[] categories, string name, string amount, string comment)
        {
            return new EntryField[]
            {
                new EntryField(L10n.Get("label.date_fmt_lower"), date, "date", true),
                new EntryField(L10n.Get("label.vehicle"), car, cars, true),
                new EntryField(L10n.Get("label.category"), category, categories, true),
                new EntryField(L10n.Get("label.name"), name, "text", true),
                new EntryField((L10n.Get("label.amount_comma") + " ") + Cur(), amount, "number", true),
                new EntryField(L10n.Get("label.comment"), comment, "text", false)
            };
        }

        private void EditCurrentRecord(object sender, EventArgs e)
        {
            if (!HasSelectedRecord())
            {
                MessageBox.Show(L10n.Get("error.select_record_first"), L10n.Get("title.accounting"));
                return;
            }

            int selectedIndex = recordList.SelectedIndex;
            int sourceIndex = displayedRecordIndexes[selectedIndex];
            string[] row = displayedRecords[selectedIndex];

            if (currentSection == FuelSection)
            {
                EntryField[] fields = BuildFuelFields(
                    row[0], row[1], DataStore.LoadCarNames().ToArray(),
                    L10n.Get("label.odometer_km"), row[2], row[3], row[4],
                    FieldAt(row, 5), FieldAt(row, 6),
                    FieldAt(row, 7).Length == 0 || FieldAt(row, 7) != "0" ? "1" : "0",
                    GetPurpose(row), GetStation(row), true, true);
                using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.edit_fuel"), fields))
                {
                    if (editor.ShowDialog() != DialogResult.OK)
                        return;
                    string[] values = NormalizeFuelValues(editor.Values);
                    if (!ConfirmMileageIfNeeded(values, "fuel.dat", sourceIndex))
                        return;
                    if (!TrySave(delegate { DataStore.UpdateFuelAt(sourceIndex, values); }))
                        return;
                    currentCar = values[1];
                    string tankHint = CarsMeta.TankNearHint(values[1], values[3]);
                    if (tankHint != null)
                        MessageBox.Show(tankHint, "KiloLedger");
                }
            }
            else if (currentSection == RepairSection)
            {
                EntryField[] fields = BuildRepairFields(
                    row[0], row[1], DataStore.LoadCarNames().ToArray(),
                    L10n.Get("label.odometer_km"), row[2],
                    row[3], DataStore.LoadRepairCategories(),
                    row[4], row[5], row[6], row[7], row[8], false, true);
                using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.edit_repair"), fields))
                {
                    if (editor.ShowDialog() != DialogResult.OK)
                        return;
                    string[] values = editor.Values;
                    if (!ConfirmMileageIfNeeded(values, "repairs.dat", sourceIndex))
                        return;
                    if (!TrySave(delegate { DataStore.UpdateRepairAt(sourceIndex, values); }))
                        return;
                    currentCar = values[1];
                }
            }
            else if (currentSection == ExpensesSection)
            {
                EntryField[] fields = BuildExpenseFields(
                    row[0], row[1], DataStore.LoadCarNames().ToArray(),
                    row[2], DataStore.LoadExpenseCategories(),
                    row[3], row[4], FieldAt(row, 5));
                using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.edit_expense"), fields))
                {
                    if (editor.ShowDialog() != DialogResult.OK)
                        return;
                    string[] values = editor.Values;
                    if (!TrySave(delegate { DataStore.UpdateExpenseAt(sourceIndex, values); }))
                        return;
                    currentCar = values[1];
                }
            }
            else
            {
                EntryField[] fields = CreateUtilityFields(row);
                using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.edit_utilities"), fields))
                {
                    if (editor.ShowDialog() != DialogResult.OK)
                        return;
                    string[] values = editor.Values;
                    if (!TrySave(delegate { DataStore.UpdateUtilityAt(sourceIndex, values); }))
                        return;
                }
            }

            ShowRecords(currentSection);
        }

        private EntryField[] CreateUtilityFields(string[] row)
        {
            EntryField[] fields = new EntryField[8];
            fields[0] = new EntryField(L10n.Get("label.month_fmt"), row[0], "month", true);
            for (int i = 0; i < DataStore.UtilityLabels.Length; i++)
                fields[i + 1] = new EntryField(DataStore.GetUtilityLabel(i) + ", " + Cur(),
                    row[i + 1], "number", false);
            return fields;
        }

        private void DeleteCurrentRecord(object sender, EventArgs e)
        {
            if (!HasSelectedRecord())
            {
                MessageBox.Show(L10n.Get("error.select_record_first"), L10n.Get("title.accounting"));
                return;
            }

            int selectedIndex = recordList.SelectedIndex;
            string[] row = displayedRecords[selectedIndex];
            string description;
            if (currentSection == FuelSection)
                description = row[0] + ", " + row[2] + (" " + L10n.Get("unit.km_comma") + " ") + row[4] + " " + Cur();
            else if (currentSection == RepairSection)
                description = row[0] + ", " + row[3] + ": " + ShortText(row[4], 24);
            else if (currentSection == ExpensesSection)
                description = row[0] + ", " + row[2] + ": " + ShortText(row[3], 24);
            else
                description = (L10n.Get("confirm.utility_month_delete_prefix") + " ") + row[0];

            if (!ConfirmDelete(description))
                return;

            int sourceIndex = displayedRecordIndexes[selectedIndex];
            bool saved;
            if (currentSection == FuelSection)
                saved = TrySave(delegate { DataStore.DeleteFuelAt(sourceIndex); });
            else if (currentSection == RepairSection)
                saved = TrySave(delegate { DataStore.DeleteRepairAt(sourceIndex); });
            else if (currentSection == ExpensesSection)
                saved = TrySave(delegate { DataStore.DeleteExpenseAt(sourceIndex); });
            else
                saved = TrySave(delegate { DataStore.DeleteUtilityAt(sourceIndex); });

            if (saved)
                ShowRecords(currentSection);
        }

        private void AddCurrentRecord(object sender, EventArgs e)
        {
            if (currentSection == FuelSection)
                AddFuel();
            else if (currentSection == RepairSection)
                AddRepair();
            else if (currentSection == ExpensesSection)
                AddExpense();
            else
                AddUtility();
        }

        private void AddFuel()
        {
            string[] cars = DataStore.LoadCarNames().ToArray();
            string lastMileage = LastCarMileage(currentCar);
            EntryField[] fields = BuildFuelFields(
                DateTime.Now.ToString("yyyy-MM-dd"),
                currentCar, cars,
                lastMileage.Length > 0 ? L10n.Get("label.odometer_last_record") : L10n.Get("label.odometer_km"),
                lastMileage, "", "", LastFuelPricePerLiter(currentCar), "",
                "1", "", "", true, true);
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.new_fuel"), fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string[] values = NormalizeFuelValues(editor.Values);
                if (!ConfirmMileageIfNeeded(values, "fuel.dat", -1))
                    return;
                if (!TrySave(delegate { DataStore.AddFuel(values); }))
                    return;
                currentCar = values[1];
                string tankHint = CarsMeta.TankNearHint(values[1], values[3]);
                if (tankHint != null)
                    MessageBox.Show(tankHint, "KiloLedger");
            }
            ShowRecords(FuelSection);
        }

        private void AddRepair()
        {
            string[] cars = DataStore.LoadCarNames().ToArray();
            string[] categories = DataStore.LoadRepairCategories();
            if (categories.Length == 0)
            {
                AddRepairCategory(null, null);
                categories = DataStore.LoadRepairCategories();
                if (categories.Length == 0)
                    return;
            }
            string lastMileage = LastCarMileage(currentCar);
            EntryField[] fields = BuildRepairFields(
                DateTime.Now.ToString("yyyy-MM-dd"),
                currentCar, cars,
                lastMileage.Length > 0 ? L10n.Get("label.odometer_last_record") : L10n.Get("label.odometer_km"),
                lastMileage, categories[0], categories, "", "", "1", "", "", false, true);
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.new_repair"), fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string[] values = editor.Values;
                if (!ConfirmMileageIfNeeded(values, "repairs.dat", -1))
                    return;
                if (!TrySave(delegate { DataStore.AddRepair(values); }))
                    return;
                currentCar = values[1];
            }
            ShowRecords(RepairSection);
        }

        private void AddExpense()
        {
            string[] cars = DataStore.LoadCarNames().ToArray();
            string[] categories = DataStore.LoadExpenseCategories();
            if (categories.Length == 0)
            {
                AddExpenseCategory(null, null);
                categories = DataStore.LoadExpenseCategories();
                if (categories.Length == 0)
                    return;
            }
            EntryField[] fields = BuildExpenseFields(
                DateTime.Now.ToString("yyyy-MM-dd"),
                currentCar, cars, categories[0], categories, "", "", "");
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("label.expense_entry"), fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string[] values = editor.Values;
                if (!TrySave(delegate { DataStore.AddExpense(values); }))
                    return;
                currentCar = values[1];
            }
            ShowRecords(ExpensesSection);
        }

        private void AddUtility()
        {
            EntryField[] fields = new EntryField[8];
            fields[0] = new EntryField(L10n.Get("label.month_fmt"), DateTime.Now.ToString("yyyy-MM"), "month", true);
            for (int i = 0; i < DataStore.UtilityLabels.Length; i++)
                fields[i + 1] = new EntryField(DataStore.GetUtilityLabel(i) + ", " + Cur(), "", "number", false);

            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("label.utilities_full"), fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string[] values = editor.Values;
                if (DataStore.ContainsUtilityMonth(values[0]))
                {
                    MessageBox.Show(L10n.Get("error.this_month_exists"), L10n.Get("label.utilities_full"));
                    return;
                }
                bool hasAmount = false;
                for (int i = 1; i < values.Length; i++)
                    if (values[i] != "")
                        hasAmount = true;
                if (!hasAmount)
                {
                    MessageBox.Show(L10n.Get("error.enter_at_least_one_amount"), L10n.Get("title.accounting"));
                    return;
                }
                if (!TrySave(delegate { DataStore.AddUtility(values); }))
                    return;
            }
            ShowRecords(UtilitiesSection);
        }

        private static string LastCarMileage(string car)
        {
            decimal best = LatestKnownMileage(car);
            return best < 0 ? "" : best.ToString(CultureInfo.InvariantCulture);
        }

        private static string LastFuelPricePerLiter(string car)
        {
            List<string[]> fuels = DataStore.LoadFuel();
            string bestDate = "";
            string bestPrice = "";
            int bestIndex = -1;
            for (int i = 0; i < fuels.Count; i++)
            {
                if (fuels[i].Length < 6 || (fuels[i][1] ?? "") != (car ?? ""))
                    continue;
                string price = fuels[i][5] == null ? "" : fuels[i][5].Trim();
                if (price.Length == 0)
                    continue;
                string date = fuels[i][0] == null ? "" : fuels[i][0];
                if (bestIndex < 0 ||
                    String.Compare(date, bestDate, false, CultureInfo.InvariantCulture) > 0 ||
                    (date == bestDate && i > bestIndex))
                {
                    bestDate = date;
                    bestPrice = price;
                    bestIndex = i;
                }
            }
            return bestPrice;
        }

        private bool ConfirmMileageIfNeeded(string[] values, string fileName, int excludeIndex)
        {
            if (values == null || values.Length < 3)
                return true;
            if (fileName == "repairs.dat" && (values[2] ?? "").Trim().Length == 0)
                return true;
            decimal newKm;
            if (!DataStore.TryNumber(values[2], out newKm) || newKm < 0)
                return true;
            DateTime targetDate;
            if (!DateReminders.TryParseDate(values[0], out targetDate))
                return true;
            decimal prevKm;
            decimal nextKm;
            FindMileageNeighbors(values[1] ?? "", targetDate, fileName, excludeIndex, excludeIndex < 0,
                out prevKm, out nextKm);
            string warning = FormatMileageWarning(newKm, prevKm, nextKm);
            if (warning == null)
                return true;
            return MessageBox.Show(warning, L10n.Get("label.odometer"), MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private static decimal LatestKnownMileage(string car)
        {
            DateTime bestDate = DateTime.MinValue;
            decimal bestKm = -1;
            ScanLatestMileage(DataStore.LoadFuel(), car, ref bestDate, ref bestKm);
            ScanLatestMileage(DataStore.LoadRepairs(), car, ref bestDate, ref bestKm);
            return bestKm;
        }

        private static void ScanLatestMileage(List<string[]> rows, string car,
            ref DateTime bestDate, ref decimal bestKm)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Length < 3 || rows[i][1] != car)
                    continue;
                decimal mileage;
                if (!DataStore.TryNumber(rows[i][2], out mileage) || mileage < 0)
                    continue;
                DateTime date;
                if (!DateReminders.TryParseDate(rows[i][0], out date))
                    date = DateTime.MinValue;
                if (bestKm < 0 || date > bestDate || (date == bestDate && mileage > bestKm))
                {
                    bestDate = date;
                    bestKm = mileage;
                }
            }
        }

        private static void FindMileageNeighbors(string car, DateTime targetDate, string excludeFile,
            int excludeIndex, bool includeSameDateAsPrev, out decimal prevKm, out decimal nextKm)
        {
            DateTime bestPrevDate = DateTime.MinValue;
            DateTime bestNextDate = DateTime.MaxValue;
            prevKm = -1;
            nextKm = -1;
            ScanMileageNeighbors(DataStore.LoadFuel(), car, targetDate,
                excludeFile == "fuel.dat" ? excludeIndex : -1, includeSameDateAsPrev,
                ref bestPrevDate, ref prevKm, ref bestNextDate, ref nextKm);
            ScanMileageNeighbors(DataStore.LoadRepairs(), car, targetDate,
                excludeFile == "repairs.dat" ? excludeIndex : -1, includeSameDateAsPrev,
                ref bestPrevDate, ref prevKm, ref bestNextDate, ref nextKm);
        }

        private static void ScanMileageNeighbors(List<string[]> rows, string car,
            DateTime targetDate, int excludeIndex, bool includeSameDateAsPrev,
            ref DateTime bestPrevDate, ref decimal prevKm, ref DateTime bestNextDate, ref decimal nextKm)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (i == excludeIndex || rows[i].Length < 3 || rows[i][1] != car)
                    continue;
                DateTime otherDate;
                if (!DateReminders.TryParseDate(rows[i][0], out otherDate))
                    continue;
                decimal mileage;
                if (!DataStore.TryNumber(rows[i][2], out mileage) || mileage < 0)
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

        private static bool IsFullTank(string[] row)
        {
            return DataStore.IsFullTankRow(row);
        }

        private static string NormalizeFullTankFlag(string value)
        {
            string flag = value == null ? "" : value.Trim();
            if (flag == "0" || String.Equals(flag, "false", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(flag, "нет", StringComparison.OrdinalIgnoreCase))
                return "0";
            return "1";
        }

        private static string[] NormalizeFuelValues(string[] values)
        {
            if (values == null || values.Length < 5)
                return values;
            // date|car|km|liters|cost|price|comment|fullTank|purpose|station  (id added separately)
            string[] row = values;
            if (row.Length > 10)
            {
                row = new string[10];
                for (int i = 0; i < 10; i++)
                    row[i] = i < values.Length ? values[i] : "";
            }
            if (row.Length > 5)
            {
                string price = FieldAt(row, 5).Trim();
                if (price.Length == 0)
                {
                    decimal liters;
                    decimal cost;
                    if (DataStore.TryNumber(row[3], out liters) && liters > 0 &&
                        DataStore.TryNumber(row[4], out cost) && cost > 0)
                        row[5] = (cost / liters).ToString("0.##", CultureInfo.InvariantCulture);
                }
            }
            if (row.Length > 7)
                row[7] = NormalizeFullTankFlag(row[7]);
            if (row.Length > 8)
                row[8] = NormalizePurpose(row[8]);
            if (row.Length > 9)
                row[9] = NormalizeStation(row[9]);
            int length = row.Length;
            while (length > 5)
            {
                if (FieldAt(row, length - 1).Trim().Length > 0)
                    break;
                length--;
            }
            if (length == row.Length)
                return row;
            string[] trimmed = new string[length];
            for (int i = 0; i < length; i++)
                trimmed[i] = row[i];
            return trimmed;
        }

        private static string GetPurpose(string[] row)
        {
            string[] content = RecordIds.StripId(row);
            if (content == null || content.Length <= 8)
                return "";
            return NormalizePurpose(content[8]);
        }

        private static string NormalizePurpose(string value)
        {
            string text = value == null ? "" : value.Trim().Replace("\r", " ").Replace("\n", " ");
            if (text.Length > 32)
                text = text.Substring(0, 32).Trim();
            return text;
        }

        private static string GetStation(string[] row)
        {
            string[] content = RecordIds.StripId(row);
            if (content == null || content.Length <= 9)
                return "";
            return NormalizeStation(content[9]);
        }

        private static string NormalizeStation(string value)
        {
            string text = value == null ? "" : value.Trim().Replace("\r", " ").Replace("\n", " ");
            if (text.Length > 48)
                text = text.Substring(0, 48).Trim();
            return text;
        }

        private static string[] PurposeOptions(string current)
        {
            ArrayList list = new ArrayList();
            list.Add("");
            list.Add("Личный");
            list.Add("Работа");
            string value = NormalizePurpose(current);
            if (value.Length > 0 && list.IndexOf(value) < 0)
                list.Add(value);
            string[] result = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
                result[i] = (string)list[i];
            return result;
        }

        private static string[] StationOptions(string current)
        {
            ArrayList list = new ArrayList();
            List<string[]> fuels = DataStore.LoadFuel();
            for (int i = 0; i < fuels.Count; i++)
            {
                string station = GetStation(fuels[i]);
                if (station.Length == 0)
                    station = NormalizeStation(FieldAt(fuels[i], 6));
                if (station.Length > 0)
                    AddUniqueIgnoreCase(list, station);
            }
            list.Sort(new CaseInsensitiveComparer());
            string value = NormalizeStation(current);
            if (value.Length > 0 && !ContainsIgnoreCase(list, value))
                list.Insert(0, value);
            string[] result = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
                result[i] = (string)list[i];
            return result;
        }

        private static bool ContainsIgnoreCase(ArrayList list, string value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (String.Compare((string)list[i], value, StringComparison.OrdinalIgnoreCase) == 0)
                    return true;
            }
            return false;
        }

        private static void AddUniqueIgnoreCase(ArrayList list, string value)
        {
            if (!ContainsIgnoreCase(list, value))
                list.Add(value);
        }
    }
}
