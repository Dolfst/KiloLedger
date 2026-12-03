using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using KiloLedger.Desktop.Data;
using KiloLedger.Localization;

namespace KiloLedger.Desktop
{
    internal sealed partial class MainForm
    {
        private void SetupCarsGrid()
        {
            carsGrid.Columns.Clear();
            carsGrid.Columns.Add("name", L10n.Get("label.vehicle"));
            carsGrid.Columns.Add("year", L10n.Get("label.year"));
            carsGrid.Columns.Add("plate", L10n.Get("label.plate"));
            carsGrid.Columns.Add("vin", "VIN");
            carsGrid.Columns.Add("tank", L10n.Get("label.tank_l"));
            carsGrid.Columns.Add("note", L10n.Get("label.note"));
        }

        private void SetupFuelGrid()
        {
            fuelGrid.Columns.Clear();
            fuelGrid.Columns.Add("date", L10n.Get("label.date"));
            fuelGrid.Columns.Add("car", L10n.Get("label.vehicle"));
            fuelGrid.Columns.Add("km", L10n.Get("label.odometer_km"));
            fuelGrid.Columns.Add("liters", L10n.Get("label.liters"));
            fuelGrid.Columns.Add("sum", (L10n.Get("label.amount_comma") + " ") + Cur());
            fuelGrid.Columns.Add("price", L10n.Get("label.price_per_l"));
            fuelGrid.Columns.Add("comment", L10n.Get("label.comment"));
            DataGridViewCheckBoxColumn fullTank = new DataGridViewCheckBoxColumn
            {
                Name = "fullTank",
                HeaderText = L10n.Get("label.full_tank"),
                TrueValue = true,
                FalseValue = false,
                ThreeState = false,
                Width = 70,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells
            };
            fuelGrid.Columns.Add(fullTank);
            DataGridViewComboBoxColumn purpose = new DataGridViewComboBoxColumn
            {
                Name = "purpose",
                HeaderText = L10n.Get("label.purpose"),
                FlatStyle = FlatStyle.Flat,
                Width = 90,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells
            };
            purpose.Items.Add("");
            purpose.Items.Add("Личный");
            purpose.Items.Add("Работа");
            fuelGrid.Columns.Add(purpose);
            fuelGrid.Columns.Add("station", L10n.Get("label.station_brand"));
            fuelGrid.EditingControlShowing -= FuelGridEditingControlShowing;
            fuelGrid.EditingControlShowing += FuelGridEditingControlShowing;
        }

        private void FuelGridEditingControlShowing(object sender, DataGridViewEditingControlShowingEventArgs e)
        {
            if (fuelGrid.CurrentCell == null || fuelGrid.CurrentCell.ColumnIndex != 9)
                return;
            TextBox box = e.Control as TextBox;
            if (box == null)
                return;
            AutoCompleteStringCollection source = new AutoCompleteStringCollection();
            string[] known = KiloLedgerCodec.CollectStationSuggestions(repository.Fuel);
            for (int i = 0; i < known.Length; i++)
                source.Add(known[i]);
            for (int r = 0; r < fuelGrid.Rows.Count; r++)
            {
                if (fuelGrid.Rows[r].IsNewRow)
                    continue;
                string value = CellText(fuelGrid.Rows[r], 9);
                if (value.Length > 0 && !source.Contains(value))
                    source.Add(value);
            }
            box.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            box.AutoCompleteSource = AutoCompleteSource.CustomSource;
            box.AutoCompleteCustomSource = source;
        }

        private void SetupRepairsGrid()
        {
            repairsGrid.Columns.Clear();
            repairsGrid.Columns.Add("date", L10n.Get("label.date"));
            repairsGrid.Columns.Add("car", L10n.Get("label.vehicle"));
            repairsGrid.Columns.Add("km", L10n.Get("label.odometer_km"));
            repairsGrid.Columns.Add("cat", L10n.Get("label.category"));
            repairsGrid.Columns.Add("product", L10n.Get("label.product"));
            repairsGrid.Columns.Add("desc", L10n.Get("label.description"));
            repairsGrid.Columns.Add("qty", L10n.Get("label.qty_short"));
            repairsGrid.Columns.Add("sum", (L10n.Get("label.amount_comma") + " ") + Cur());
            repairsGrid.Columns.Add("comment", L10n.Get("label.comment"));
        }

        private void SetupUtilitiesGrid()
        {
            utilitiesGrid.Columns.Clear();
            utilitiesGrid.Columns.Add("month", L10n.Get("label.month"));
            for (int i = 0; i < KiloLedgerCodec.UtilityLabels.Length; i++)
                utilitiesGrid.Columns.Add("u" + i, KiloLedgerCodec.GetUtilityLabel(i));
        }

        private void SetupCategoriesGrid()
        {
            categoriesGrid.Columns.Clear();
            categoriesGrid.Columns.Add("name", L10n.Get("label.category"));
        }

        private void SetupExpensesGrid()
        {
            expensesGrid.Columns.Clear();
            expensesGrid.Columns.Add("date", L10n.Get("label.date"));
            expensesGrid.Columns.Add("car", L10n.Get("label.vehicle"));
            expensesGrid.Columns.Add("cat", L10n.Get("label.category"));
            expensesGrid.Columns.Add("name", L10n.Get("label.name"));
            expensesGrid.Columns.Add("sum", (L10n.Get("label.amount_comma") + " ") + Cur());
            expensesGrid.Columns.Add("comment", L10n.Get("label.comment"));
        }

        private void SetupExpenseCategoriesGrid()
        {
            expenseCategoriesGrid.Columns.Clear();
            expenseCategoriesGrid.Columns.Add("name", L10n.Get("label.category"));
        }

        private void EntityGridDefaultCarNeeded(object sender, DataGridViewRowEventArgs e)
        {
            if (e.Row.Cells.Count > 1)
            {
                string preferred = ToSettings.ResolvePreferredCar(repository.Cars, repository.Settings);
                if (!String.IsNullOrEmpty(preferred) &&
                    (e.Row.Cells[1].Value == null ||
                     String.IsNullOrEmpty(Convert.ToString(e.Row.Cells[1].Value))))
                    e.Row.Cells[1].Value = preferred;
            }
        }

        private void FuelGridDefaultValuesNeeded(object sender, DataGridViewRowEventArgs e)
        {
            EntityGridDefaultCarNeeded(sender, e);
            if (e.Row.Cells.Count > 7)
                e.Row.Cells[7].Value = true;
            if (e.Row.Cells.Count > 8)
                e.Row.Cells[8].Value = "";
            if (e.Row.Cells.Count > 5)
            {
                string lastPrice = LastFuelPricePerLiterFromGrid();
                if (!String.IsNullOrEmpty(lastPrice) &&
                    (e.Row.Cells[5].Value == null ||
                     String.IsNullOrEmpty(Convert.ToString(e.Row.Cells[5].Value))))
                    e.Row.Cells[5].Value = lastPrice;
            }
        }

        private void WireDirty(DataGridView grid)
        {
            grid.CellValueChanged += delegate { MarkDirty(); };
            grid.UserAddedRow += delegate { MarkDirty(); };
            grid.UserDeletingRow += GridUserDeletingRow;
            grid.UserDeletedRow += delegate { MarkDirty(); };
        }

        private void GridUserDeletingRow(object sender, DataGridViewRowCancelEventArgs e)
        {
            DataGridView grid = sender as DataGridView;
            if (grid == null || e.Row == null || e.Row.IsNewRow)
                return;
            string id = e.Row.Tag as string;
            if (String.IsNullOrEmpty(id) || !RecordIds.LooksLikeId(id))
                return;
            string fileName = "fuel.dat";
            if (Object.ReferenceEquals(grid, carsGrid))
                fileName = "cars.dat";
            else if (Object.ReferenceEquals(grid, repairsGrid))
                fileName = "repairs.dat";
            else if (Object.ReferenceEquals(grid, utilitiesGrid))
                fileName = "utilities.dat";
            else if (Object.ReferenceEquals(grid, categoriesGrid))
                fileName = KiloLedgerCodec.RepairCategoriesFile;
            else if (Object.ReferenceEquals(grid, expensesGrid))
                fileName = KiloLedgerCodec.ExpensesFile;
            else if (Object.ReferenceEquals(grid, expenseCategoriesGrid))
                fileName = KiloLedgerCodec.ExpenseCategoriesFile;
            repository.NoteDeleted(fileName, id);
        }

        private void MarkDirty()
        {
            if (suppressDirty)
                return;
            dirty = true;
            UpdateSaveDirtyVisual();
            SetStatus(L10n.Get("confirm.unsaved_changes"));
        }

        private void BindAll()
        {
            suppressDirty = true;
            try
            {
                ToIntervals intervals = ToSettings.FromRows(repository.Settings);
                oilIntervalBox.Text = intervals.OilInterval.ToString(CultureInfo.InvariantCulture);
                oilWarnBox.Text = intervals.OilWarn.ToString(CultureInfo.InvariantCulture);
                beltIntervalBox.Text = intervals.BeltInterval.ToString(CultureInfo.InvariantCulture);
                beltWarnBox.Text = intervals.BeltWarn.ToString(CultureInfo.InvariantCulture);
                currencyBox.Text = ToSettings.GetCurrency(repository.Settings);
                string storedLanguage = ToSettings.GetLanguage(repository.Settings);
                languageBox.Text = storedLanguage;
                LocalizationManager.Instance.CurrentLanguage = storedLanguage;
                budgetBox.Text = ToSettings.GetBudgetMonth(repository.Settings)
                    .ToString(CultureInfo.InvariantCulture);
                budgetWarnBox.Text = ToSettings.GetBudgetWarnPct(repository.Settings)
                    .ToString(CultureInfo.InvariantCulture);
                backupRemindBox.Text = ToSettings.GetBackupRemindDays(repository.Settings)
                    .ToString(CultureInfo.InvariantCulture);
                reminderWarnBox.Text = ToSettings.GetReminderWarnDays(repository.Settings)
                    .ToString(CultureInfo.InvariantCulture);
                RefreshDefaultCarBox();
                // Заголовки таблиц содержат валюту — пересоздаём до заполнения.
                SetupFuelGrid();
                SetupRepairsGrid();
                SetupExpensesGrid();
                BindCarsGrid();
                BindFuelGrid(repository.Fuel);
                BindGrid(repairsGrid, repository.Repairs, 9);
                BindGrid(expensesGrid, repository.Expenses, 6);
                BindGrid(expenseCategoriesGrid, repository.ExpenseCategories, 1);
                BindGrid(utilitiesGrid, repository.Utilities, 8);
                BindGrid(categoriesGrid, repository.Categories, 1);
                RefreshCategoryFilterLists();
                ApplyAllFilterVisibility();
                RefreshSummaryText();
            }
            finally
            {
                suppressDirty = false;
            }
        }

        private static void BindGrid(DataGridView grid, List<string[]> rows, int columns)
        {
            grid.Rows.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                string[] content = RecordIds.StripId(rows[i]);
                object[] values = new object[columns];
                for (int c = 0; c < columns; c++)
                    values[c] = c < content.Length ? content[c] : "";
                int index = grid.Rows.Add(values);
                grid.Rows[index].Tag = RecordIds.GetId(rows[i]);
            }
        }

        private void BindFuelGrid(List<string[]> rows)
        {
            fuelGrid.Rows.Clear();
            RefreshStationFilterItems(rows);
            for (int i = 0; i < rows.Count; i++)
            {
                string[] content = RecordIds.StripId(rows[i]);
                object[] values = new object[10];
                for (int c = 0; c < 7; c++)
                    values[c] = c < content.Length ? content[c] : "";
                values[7] = KiloLedgerCodec.IsFullTank(rows[i]);
                string purpose = KiloLedgerCodec.GetPurpose(rows[i]);
                EnsurePurposeComboItem(purpose);
                values[8] = purpose;
                values[9] = KiloLedgerCodec.GetStation(rows[i]);
                int index = fuelGrid.Rows.Add(values);
                fuelGrid.Rows[index].Tag = RecordIds.GetId(rows[i]);
            }
        }

        private void EnsurePurposeComboItem(string purpose)
        {
            if (String.IsNullOrEmpty(purpose) || fuelGrid.Columns.Count < 9)
                return;
            DataGridViewComboBoxColumn column = fuelGrid.Columns[8] as DataGridViewComboBoxColumn;
            if (column == null)
                return;
            for (int i = 0; i < column.Items.Count; i++)
                if (String.Equals(Convert.ToString(column.Items[i]), purpose, StringComparison.Ordinal))
                    return;
            column.Items.Add(purpose);
        }

        private void RefreshStationFilterItems(List<string[]> rows)
        {
            string previous = fuelFilterStation.SelectedItem == null
                ? "" : fuelFilterStation.SelectedItem.ToString();
            fuelFilterStation.Items.Clear();
            fuelFilterStation.Items.Add("Все АЗС");
            string[] known = KiloLedgerCodec.CollectStationSuggestions(rows);
            for (int i = 0; i < known.Length; i++)
                fuelFilterStation.Items.Add(known[i]);
            int selected = 0;
            if (!String.IsNullOrEmpty(previous))
            {
                for (int i = 0; i < fuelFilterStation.Items.Count; i++)
                {
                    if (String.Equals(Convert.ToString(fuelFilterStation.Items[i]), previous,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        selected = i;
                        break;
                    }
                }
            }
            if (fuelFilterStation.Items.Count > 0)
                fuelFilterStation.SelectedIndex = selected;
        }

        private void RefreshDefaultCarBox()
        {
            defaultCarBox.Items.Clear();
            defaultCarBox.Items.Add(L10n.Get("common.not_set"));
            string preferred = ToSettings.GetDefaultCar(repository.Settings);
            int selected = 0;
            for (int i = 0; i < repository.Cars.Count; i++)
            {
                string[] content = RecordIds.StripId(repository.Cars[i]);
                string name = content.Length > 0 ? (content[0] ?? "").Trim() : "";
                if (name.Length == 0)
                    continue;
                int index = defaultCarBox.Items.Add(name);
                if (String.Equals(name, preferred, StringComparison.OrdinalIgnoreCase))
                    selected = index;
            }
            if (defaultCarBox.Items.Count > 0)
                defaultCarBox.SelectedIndex = selected;
        }

        private void PullAll()
        {
            ToIntervals intervals = ToSettings.FromRows(repository.Settings);
            decimal oilInterval, oilWarn, beltInterval, beltWarn;
            if (KiloLedgerCodec.TryNumber(oilIntervalBox.Text, out oilInterval) && oilInterval > 0)
                intervals.OilInterval = oilInterval;
            if (KiloLedgerCodec.TryNumber(oilWarnBox.Text, out oilWarn) && oilWarn > 0)
                intervals.OilWarn = oilWarn;
            if (KiloLedgerCodec.TryNumber(beltIntervalBox.Text, out beltInterval) && beltInterval > 0)
                intervals.BeltInterval = beltInterval;
            if (KiloLedgerCodec.TryNumber(beltWarnBox.Text, out beltWarn) && beltWarn > 0)
                intervals.BeltWarn = beltWarn;
            List<string[]> cars;
            List<string[]> carsMeta;
            ReadCarsGrid(out cars, out carsMeta);
            List<string[]> settings = ToSettings.ApplyIntervals(repository.Settings, intervals);
            string currencyCode = ToSettings.NormalizeCurrency(currencyBox.Text);
            if (currencyCode != null)
                settings = ToSettings.SetCurrency(settings, currencyCode);
            repository.ReplaceAll(
                cars,
                ReadFuelGrid(),
                ReadGrid(repairsGrid, 9),
                ReadGrid(utilitiesGrid, 8),
                ReadGrid(categoriesGrid, 1),
                ReadGrid(expensesGrid, 6),
                ReadGrid(expenseCategoriesGrid, 1),
                settings);
            repository.CarsMetaRows = carsMeta;
        }

        private void BindCarsGrid()
        {
            carsGrid.Rows.Clear();
            Dictionary<string, CarPassport> metaMap =
                new Dictionary<string, CarPassport>(StringComparer.OrdinalIgnoreCase);
            if (repository.CarsMetaRows != null)
            {
                for (int i = 0; i < repository.CarsMetaRows.Count; i++)
                {
                    CarPassport meta = CarsMeta.FromRow(repository.CarsMetaRows[i]);
                    if (meta.CarName.Length > 0 && !metaMap.ContainsKey(meta.CarName))
                        metaMap.Add(meta.CarName, meta);
                }
            }
            for (int i = 0; i < repository.Cars.Count; i++)
            {
                string[] content = RecordIds.StripId(repository.Cars[i]);
                string name = content.Length > 0 ? (content[0] ?? "") : "";
                CarPassport meta;
                if (!metaMap.TryGetValue(name, out meta))
                    meta = new CarPassport { CarName = name };
                int index = carsGrid.Rows.Add(name, meta.Year, meta.Plate, meta.Vin,
                    meta.TankLiters, meta.Note);
                carsGrid.Rows[index].Tag = RecordIds.GetId(repository.Cars[i]);
            }
        }

        private void ReadCarsGrid(out List<string[]> cars, out List<string[]> carsMeta)
        {
            cars = new List<string[]>();
            carsMeta = new List<string[]>();
            Dictionary<string, string> metaIds =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (repository.CarsMetaRows != null)
            {
                for (int i = 0; i < repository.CarsMetaRows.Count; i++)
                {
                    CarPassport existing = CarsMeta.FromRow(repository.CarsMetaRows[i]);
                    if (existing.CarName.Length > 0 && !String.IsNullOrEmpty(existing.Id) &&
                        !metaIds.ContainsKey(existing.CarName))
                        metaIds.Add(existing.CarName, existing.Id);
                }
            }
            for (int i = 0; i < carsGrid.Rows.Count; i++)
            {
                DataGridViewRow row = carsGrid.Rows[i];
                if (row.IsNewRow)
                    continue;
                string name = CellText(row, 0).Trim();
                if (name.Length == 0)
                    continue;
                string[] carRow = new string[] { name };
                string id = row.Tag as string;
                if (!String.IsNullOrEmpty(id) && RecordIds.LooksLikeId(id))
                    carRow = RecordIds.WithId(carRow, id);
                cars.Add(carRow);

                CarPassport meta = new CarPassport
                {
                    CarName = name,
                    Year = CellText(row, 1),
                    Plate = CellText(row, 2),
                    Vin = CellText(row, 3),
                    TankLiters = CellText(row, 4),
                    Note = CellText(row, 5)
                };
                string metaId;
                if (metaIds.TryGetValue(name, out metaId))
                    meta.Id = metaId;
                bool hasMeta = meta.Year.Length > 0 || meta.Plate.Length > 0 ||
                    meta.Vin.Length > 0 || meta.TankLiters.Length > 0 || meta.Note.Length > 0 ||
                    !String.IsNullOrEmpty(meta.Id);
                if (hasMeta)
                    carsMeta.Add(CarsMeta.ToRow(meta));
            }
        }

        private static string CellText(DataGridViewRow row, int column)
        {
            if (row == null || column < 0 || column >= row.Cells.Count || row.Cells[column].Value == null)
                return "";
            return (Convert.ToString(row.Cells[column].Value) ?? "").Trim();
        }

        private List<string[]> ReadFuelGrid()
        {
            List<string[]> rows = new List<string[]>();
            for (int i = 0; i < fuelGrid.Rows.Count; i++)
            {
                DataGridViewRow row = fuelGrid.Rows[i];
                if (row.IsNewRow)
                    continue;
                string[] values = new string[10];
                bool empty = true;
                for (int c = 0; c < 7; c++)
                {
                    object cell = row.Cells[c].Value;
                    values[c] = cell == null ? "" : Convert.ToString(cell);
                    if (!String.IsNullOrEmpty(values[c].Trim()))
                        empty = false;
                }
                if (empty)
                    continue;
                object fullCell = row.Cells[7].Value;
                bool full = true;
                if (fullCell is bool)
                    full = (bool)fullCell;
                else if (fullCell != null)
                {
                    string text = Convert.ToString(fullCell).Trim();
                    full = text.Length == 0 || text == "1" ||
                        String.Equals(text, "true", StringComparison.OrdinalIgnoreCase);
                }
                values[7] = full ? "1" : "0";
                values[8] = KiloLedgerCodec.NormalizePurpose(CellText(row, 8));
                values[9] = KiloLedgerCodec.NormalizeStation(CellText(row, 9));
                int length = 10;
                while (length > 5)
                {
                    if ((values[length - 1] ?? "").Trim().Length > 0)
                        break;
                    length--;
                }
                if (length < values.Length)
                {
                    string[] trimmed = new string[length];
                    Array.Copy(values, trimmed, length);
                    values = trimmed;
                }
                string id = row.Tag as string;
                if (!String.IsNullOrEmpty(id) && RecordIds.LooksLikeId(id))
                    values = RecordIds.WithId(values, id);
                rows.Add(values);
            }
            return rows;
        }

        private static List<string[]> ReadGrid(DataGridView grid, int columns)
        {
            List<string[]> rows = new List<string[]>();
            for (int i = 0; i < grid.Rows.Count; i++)
            {
                DataGridViewRow row = grid.Rows[i];
                if (row.IsNewRow)
                    continue;
                string[] values = new string[columns];
                bool empty = true;
                for (int c = 0; c < columns; c++)
                {
                    object cell = row.Cells[c].Value;
                    values[c] = cell == null ? "" : Convert.ToString(cell);
                    if (!String.IsNullOrEmpty(values[c].Trim()))
                        empty = false;
                }
                if (empty)
                    continue;
                string id = row.Tag as string;
                if (!String.IsNullOrEmpty(id) && RecordIds.LooksLikeId(id))
                    values = RecordIds.WithId(values, id);
                rows.Add(values);
            }
            return rows;
        }

        private FlowLayoutPanel BuildFuelFilterBar()
        {
            FlowLayoutPanel bar = BuildPeriodTextFilterBar(
                fuelFilterFrom, fuelFilterTo, fuelFilterText,
                delegate { ApplyFuelFilterFromUi(); },
                delegate { ResetFuelFilter(); });
            fuelFilterPurpose.DropDownStyle = ComboBoxStyle.DropDownList;
            fuelFilterPurpose.Width = 110;
            fuelFilterPurpose.Margin = new Padding(3, 5, 6, 3);
            fuelFilterPurpose.Items.Clear();
            fuelFilterPurpose.Items.Add("Все цели");
            fuelFilterPurpose.Items.Add("Личный");
            fuelFilterPurpose.Items.Add("Работа");
            fuelFilterPurpose.SelectedIndex = 0;
            bar.Controls.Add(DesktopTheme.FilterLabel("label.purpose"));
            bar.Controls.Add(fuelFilterPurpose);
            fuelFilterStation.DropDownStyle = ComboBoxStyle.DropDownList;
            fuelFilterStation.Width = 120;
            fuelFilterStation.Margin = new Padding(3, 5, 6, 3);
            fuelFilterStation.Items.Clear();
            fuelFilterStation.Items.Add("Все АЗС");
            fuelFilterStation.SelectedIndex = 0;
            bar.Controls.Add(DesktopTheme.FilterLabel("label.station"));
            bar.Controls.Add(fuelFilterStation);

            Control apply = null;
            Control reset = null;
            for (int i = bar.Controls.Count - 1; i >= 0; i--)
            {
                Button button = bar.Controls[i] as Button;
                if (button == null)
                    continue;
                if (reset == null)
                    reset = button;
                else if (apply == null)
                {
                    apply = button;
                    break;
                }
            }
            if (apply != null)
                bar.Controls.SetChildIndex(apply, bar.Controls.Count - 1);
            if (reset != null)
                bar.Controls.SetChildIndex(reset, bar.Controls.Count - 1);
            return bar;
        }

        private FlowLayoutPanel BuildRepairFilterBar()
        {
            return BuildCategoryPeriodTextFilterBar(
                repairFilterCategory, repairFilterFrom, repairFilterTo, repairFilterText,
                delegate { ApplyRepairFilterFromUi(); },
                delegate { ResetRepairFilter(); });
        }

        private FlowLayoutPanel BuildExpenseFilterBar()
        {
            return BuildCategoryPeriodTextFilterBar(
                expenseFilterCategory, expenseFilterFrom, expenseFilterTo, expenseFilterText,
                delegate { ApplyExpenseFilterFromUi(); },
                delegate { ResetExpenseFilter(); });
        }

        private FlowLayoutPanel BuildUtilityFilterBar()
        {
            return BuildPeriodTextFilterBar(
                utilityFilterFrom, utilityFilterTo, utilityFilterText,
                delegate { ApplyUtilityFilterFromUi(); },
                delegate { ResetUtilityFilter(); },
                "label.month_from", "label.month_to", "title.search");
        }

        private static FlowLayoutPanel BuildPeriodTextFilterBar(
            TextBox fromBox, TextBox toBox, TextBox textBox,
            EventHandler apply, EventHandler reset,
            string fromKey = "label.from", string toKey = "label.to", string textKey = "title.search")
        {
            FlowLayoutPanel bar = new FlowLayoutPanel
            {
                WrapContents = true,
                AutoSize = true,
                Margin = new Padding(0),
                Padding = new Padding(6, 5, 6, 5),
                BackColor = Color.White
            };
            bar.Controls.Add(DesktopTheme.FilterLabel(fromKey));
            fromBox.Width = 90;
            fromBox.Margin = new Padding(3, 5, 6, 3);
            bar.Controls.Add(fromBox);
            bar.Controls.Add(DesktopTheme.FilterLabel(toKey));
            toBox.Width = 90;
            toBox.Margin = new Padding(3, 5, 6, 3);
            bar.Controls.Add(toBox);
            bar.Controls.Add(DesktopTheme.FilterLabel(textKey));
            textBox.Width = 140;
            textBox.Margin = new Padding(3, 5, 6, 3);
            bar.Controls.Add(textBox);
            bar.Controls.Add(DesktopTheme.MakeButton("button.apply", apply));
            bar.Controls.Add(DesktopTheme.MakeButton("button.reset", reset));
            return bar;
        }

        private static FlowLayoutPanel BuildCategoryPeriodTextFilterBar(
            ComboBox categoryBox, TextBox fromBox, TextBox toBox, TextBox textBox,
            EventHandler apply, EventHandler reset)
        {
            FlowLayoutPanel bar = new FlowLayoutPanel
            {
                WrapContents = true,
                AutoSize = true,
                Margin = new Padding(0),
                Padding = new Padding(6, 5, 6, 5),
                BackColor = Color.White
            };
            categoryBox.DropDownStyle = ComboBoxStyle.DropDownList;
            categoryBox.Width = 140;
            categoryBox.Margin = new Padding(3, 5, 6, 3);
            bar.Controls.Add(DesktopTheme.FilterLabel("label.category"));
            bar.Controls.Add(categoryBox);
            bar.Controls.Add(DesktopTheme.FilterLabel("label.from"));
            fromBox.Width = 90;
            fromBox.Margin = new Padding(3, 5, 6, 3);
            bar.Controls.Add(fromBox);
            bar.Controls.Add(DesktopTheme.FilterLabel("label.to"));
            toBox.Width = 90;
            toBox.Margin = new Padding(3, 5, 6, 3);
            bar.Controls.Add(toBox);
            bar.Controls.Add(DesktopTheme.FilterLabel("title.search"));
            textBox.Width = 140;
            textBox.Margin = new Padding(3, 5, 6, 3);
            bar.Controls.Add(textBox);
            bar.Controls.Add(DesktopTheme.MakeButton("button.apply", apply));
            bar.Controls.Add(DesktopTheme.MakeButton("button.reset", reset));
            return bar;
        }

        private void RefreshCategoryFilterLists()
        {
            FillCategoryCombo(repairFilterCategory, repository.Categories, repairFilterCategoryValue);
            FillCategoryCombo(expenseFilterCategory, repository.ExpenseCategories, expenseFilterCategoryValue);
        }

        private static void FillCategoryCombo(ComboBox combo, List<string[]> categories, string selected)
        {
            string previous = selected;
            if (String.IsNullOrEmpty(previous) && combo.SelectedItem != null)
                previous = combo.SelectedItem.ToString();
            combo.Items.Clear();
            combo.Items.Add("Все категории");
            for (int i = 0; i < categories.Count; i++)
            {
                string[] content = RecordIds.StripId(categories[i]);
                if (content.Length == 0)
                    continue;
                string name = (content[0] ?? "").Trim();
                if (name.Length > 0)
                    combo.Items.Add(name);
            }
            int index = 0;
            if (!String.IsNullOrEmpty(previous))
            {
                for (int i = 0; i < combo.Items.Count; i++)
                {
                    if (String.Equals(combo.Items[i].ToString(), previous, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }
            }
            if (combo.Items.Count > 0)
                combo.SelectedIndex = index;
        }

        private void ApplyAllFilterVisibility()
        {
            ApplyFuelFilterVisibility();
            ApplyRepairFilterVisibility();
            ApplyExpenseFilterVisibility();
            ApplyUtilityFilterVisibility();
        }

        private static void ReadPeriodTextFilter(
            TextBox fromBox, TextBox toBox, TextBox textBox,
            out string fromVal, out string toVal, out string textVal)
        {
            fromVal = (fromBox.Text ?? "").Trim();
            toVal = (toBox.Text ?? "").Trim();
            textVal = (textBox.Text ?? "").Trim();
        }

        private static void ResetPeriodTextFilter(
            TextBox fromBox, TextBox toBox, TextBox textBox,
            ref string fromVal, ref string toVal, ref string textVal)
        {
            fromVal = toVal = textVal = "";
            fromBox.Text = toBox.Text = textBox.Text = "";
        }

        private static bool MatchesDateRangeAndText(
            DataGridViewRow row, string dateVal, string fromVal, string toVal,
            string textVal, int[] textColumns)
        {
            if (fromVal.Length > 0 && String.CompareOrdinal(dateVal, fromVal) < 0)
                return false;
            if (toVal.Length > 0 && String.CompareOrdinal(dateVal, toVal) > 0)
                return false;
            if (textVal.Length > 0)
            {
                string needle = textVal.ToLowerInvariant();
                StringBuilder hay = new StringBuilder();
                for (int i = 0; i < textColumns.Length; i++)
                {
                    int col = textColumns[i];
                    if (col >= 0 && col < row.Cells.Count)
                    {
                        if (hay.Length > 0)
                            hay.Append(' ');
                        hay.Append(CellText(row, col));
                    }
                }
                if (hay.ToString().ToLowerInvariant().IndexOf(needle, StringComparison.Ordinal) < 0)
                    return false;
            }
            return true;
        }

        private void ApplyFuelFilterFromUi()
        {
            ReadPeriodTextFilter(fuelFilterFrom, fuelFilterTo, fuelFilterText,
                out fuelFilterFromValue, out fuelFilterToValue, out fuelFilterTextValue);
            string purpose = fuelFilterPurpose.SelectedItem == null
                ? "" : fuelFilterPurpose.SelectedItem.ToString();
            fuelFilterPurposeValue = String.Equals(purpose, "Все цели", StringComparison.OrdinalIgnoreCase)
                ? "" : (purpose ?? "").Trim();
            string station = fuelFilterStation.SelectedItem == null
                ? "" : fuelFilterStation.SelectedItem.ToString();
            fuelFilterStationValue = String.Equals(station, "Все АЗС", StringComparison.OrdinalIgnoreCase)
                ? "" : (station ?? "").Trim();
            ApplyFuelFilterVisibility();
            SetStatus(L10n.Get("status.fuel_filter_applied"));
        }

        private void ResetFuelFilter()
        {
            ResetPeriodTextFilter(fuelFilterFrom, fuelFilterTo, fuelFilterText,
                ref fuelFilterFromValue, ref fuelFilterToValue, ref fuelFilterTextValue);
            fuelFilterPurposeValue = fuelFilterStationValue = "";
            if (fuelFilterPurpose.Items.Count > 0)
                fuelFilterPurpose.SelectedIndex = 0;
            if (fuelFilterStation.Items.Count > 0)
                fuelFilterStation.SelectedIndex = 0;
            ApplyFuelFilterVisibility();
            SetStatus(L10n.Get("status.fuel_filter_reset"));
        }

        private void ApplyRepairFilterFromUi()
        {
            ReadPeriodTextFilter(repairFilterFrom, repairFilterTo, repairFilterText,
                out repairFilterFromValue, out repairFilterToValue, out repairFilterTextValue);
            repairFilterCategoryValue = repairFilterCategory.SelectedItem == null
                ? "" : repairFilterCategory.SelectedItem.ToString();
            ApplyRepairFilterVisibility();
            SetStatus(L10n.Get("status.repairs_filter_applied"));
        }

        private void ResetRepairFilter()
        {
            ResetPeriodTextFilter(repairFilterFrom, repairFilterTo, repairFilterText,
                ref repairFilterFromValue, ref repairFilterToValue, ref repairFilterTextValue);
            repairFilterCategoryValue = "Все категории";
            if (repairFilterCategory.Items.Count > 0)
                repairFilterCategory.SelectedIndex = 0;
            ApplyRepairFilterVisibility();
            SetStatus(L10n.Get("status.repairs_filter_reset"));
        }

        private void ApplyExpenseFilterFromUi()
        {
            ReadPeriodTextFilter(expenseFilterFrom, expenseFilterTo, expenseFilterText,
                out expenseFilterFromValue, out expenseFilterToValue, out expenseFilterTextValue);
            expenseFilterCategoryValue = expenseFilterCategory.SelectedItem == null
                ? "" : expenseFilterCategory.SelectedItem.ToString();
            ApplyExpenseFilterVisibility();
            SetStatus(L10n.Get("status.expenses_filter_applied"));
        }

        private void ResetExpenseFilter()
        {
            ResetPeriodTextFilter(expenseFilterFrom, expenseFilterTo, expenseFilterText,
                ref expenseFilterFromValue, ref expenseFilterToValue, ref expenseFilterTextValue);
            expenseFilterCategoryValue = "Все категории";
            if (expenseFilterCategory.Items.Count > 0)
                expenseFilterCategory.SelectedIndex = 0;
            ApplyExpenseFilterVisibility();
            SetStatus(L10n.Get("status.expenses_filter_reset"));
        }

        private void ApplyUtilityFilterFromUi()
        {
            ReadPeriodTextFilter(utilityFilterFrom, utilityFilterTo, utilityFilterText,
                out utilityFilterFromValue, out utilityFilterToValue, out utilityFilterTextValue);
            ApplyUtilityFilterVisibility();
            SetStatus(L10n.Get("status.utilities_filter_applied"));
        }

        private void ResetUtilityFilter()
        {
            ResetPeriodTextFilter(utilityFilterFrom, utilityFilterTo, utilityFilterText,
                ref utilityFilterFromValue, ref utilityFilterToValue, ref utilityFilterTextValue);
            ApplyUtilityFilterVisibility();
            SetStatus(L10n.Get("status.utilities_filter_reset"));
        }

        private void ApplyFuelFilterVisibility()
        {
            int[] cols = new[] { 2, 3, 4, 5, 6, 8, 9 };
            ApplyRowVisibility(fuelGrid, delegate(DataGridViewRow row)
            {
                if (fuelFilterPurposeValue.Length > 0 &&
                    !String.Equals(CellText(row, 8), fuelFilterPurposeValue, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (fuelFilterStationValue.Length > 0 &&
                    !String.Equals(CellText(row, 9), fuelFilterStationValue, StringComparison.OrdinalIgnoreCase))
                    return false;
                return MatchesDateRangeAndText(row, CellText(row, 0),
                    fuelFilterFromValue, fuelFilterToValue, fuelFilterTextValue, cols);
            });
        }

        private void ApplyRepairFilterVisibility()
        {
            int[] cols = new[] { 4, 5, 8 };
            ApplyRowVisibility(repairsGrid, delegate(DataGridViewRow row)
            {
                if (repairFilterCategoryValue.Length > 0 &&
                    !String.Equals(repairFilterCategoryValue, "Все категории", StringComparison.OrdinalIgnoreCase) &&
                    !String.Equals(CellText(row, 3), repairFilterCategoryValue, StringComparison.OrdinalIgnoreCase))
                    return false;
                return MatchesDateRangeAndText(row, CellText(row, 0),
                    repairFilterFromValue, repairFilterToValue, repairFilterTextValue, cols);
            });
        }

        private void ApplyExpenseFilterVisibility()
        {
            int[] cols = new[] { 3, 5 };
            ApplyRowVisibility(expensesGrid, delegate(DataGridViewRow row)
            {
                if (expenseFilterCategoryValue.Length > 0 &&
                    !String.Equals(expenseFilterCategoryValue, "Все категории", StringComparison.OrdinalIgnoreCase) &&
                    !String.Equals(CellText(row, 2), expenseFilterCategoryValue, StringComparison.OrdinalIgnoreCase))
                    return false;
                return MatchesDateRangeAndText(row, CellText(row, 0),
                    expenseFilterFromValue, expenseFilterToValue, expenseFilterTextValue, cols);
            });
        }

        private void ApplyUtilityFilterVisibility()
        {
            int[] cols = new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
            ApplyRowVisibility(utilitiesGrid, delegate(DataGridViewRow row)
            {
                return MatchesDateRangeAndText(row, CellText(row, 0),
                    utilityFilterFromValue, utilityFilterToValue, utilityFilterTextValue, cols);
            });
        }

        private static void ApplyRowVisibility(DataGridView grid, Predicate<DataGridViewRow> matches)
        {
            // Сброс текущей ячейки: иначе Visible=false у активной строки кидает исключение.
            grid.CurrentCell = null;
            for (int i = 0; i < grid.Rows.Count; i++)
            {
                DataGridViewRow row = grid.Rows[i];
                if (row.IsNewRow)
                {
                    row.Visible = true;
                    continue;
                }
                bool visible = matches(row);
                if (row.Visible != visible)
                    row.Visible = visible;
            }
        }

        private void MileageCellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
        {
            if (suppressingMileagePrompt || e.RowIndex < 0 ||
                (e.ColumnIndex != 0 && e.ColumnIndex != 1 && e.ColumnIndex != 2))
                return;
            DataGridView grid = sender as DataGridView;
            if (grid == null || e.RowIndex >= grid.Rows.Count)
                return;
            mileageEditGrid = grid;
            mileageEditRow = e.RowIndex;
            mileageEditCol = e.ColumnIndex;
            mileageEditPrevValue = grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
        }

        private void MileageCellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (suppressingMileagePrompt || e.RowIndex < 0 ||
                (e.ColumnIndex != 0 && e.ColumnIndex != 1 && e.ColumnIndex != 2))
                return;
            DataGridView grid = sender as DataGridView;
            if (grid == null || e.RowIndex >= grid.Rows.Count)
                return;
            DataGridViewRow row = grid.Rows[e.RowIndex];
            if (row.IsNewRow)
                return;
            string car = CellText(row, 1);
            string kmText = CellText(row, 2);
            if (car.Length == 0 || kmText.Length == 0)
                return;
            DateTime rowDate;
            if (!TryParseGridDate(CellText(row, 0), out rowDate))
                return;
            decimal newKm;
            if (!KiloLedgerCodec.TryNumber(kmText, out newKm) || newKm < 0)
                return;
            decimal prevKm;
            decimal nextKm;
            FindMileageNeighborsFromGrids(car, rowDate, grid, e.RowIndex, false, out prevKm, out nextKm);
            string warning = FormatMileageWarning(newKm, prevKm, nextKm);
            if (warning == null)
            {
                mileageEditGrid = null;
                return;
            }
            if (MessageBox.Show(this, warning, L10n.Get("label.odometer"), MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            {
                mileageEditGrid = null;
                return;
            }
            suppressingMileagePrompt = true;
            try
            {
                bool hasRecordedPrev = Object.ReferenceEquals(mileageEditGrid, grid) &&
                    mileageEditRow == e.RowIndex && mileageEditCol == e.ColumnIndex;
                if (e.ColumnIndex == 2)
                {
                    if (hasRecordedPrev && mileageEditPrevValue != null &&
                        Convert.ToString(mileageEditPrevValue).Trim().Length > 0)
                        row.Cells[2].Value = mileageEditPrevValue;
                    else
                        row.Cells[2].Value = (prevKm >= 0 && (nextKm < 0 || prevKm <= nextKm))
                            ? prevKm.ToString("0.##", CultureInfo.InvariantCulture)
                            : "";
                }
                else if (hasRecordedPrev)
                {
                    row.Cells[e.ColumnIndex].Value = mileageEditPrevValue;
                }
            }
            finally
            {
                mileageEditGrid = null;
                suppressingMileagePrompt = false;
            }
        }

        private bool ConfirmAllMileageWarnings()
        {
            if (!ConfirmGridMileage(fuelGrid, "fuel.dat"))
                return false;
            if (!ConfirmGridMileage(repairsGrid, "repairs.dat"))
                return false;
            return true;
        }

        private bool ConfirmGridMileage(DataGridView grid, string fileName)
        {
            for (int i = 0; i < grid.Rows.Count; i++)
            {
                DataGridViewRow row = grid.Rows[i];
                if (row.IsNewRow)
                    continue;
                string car = CellText(row, 1);
                string kmText = CellText(row, 2);
                if (fileName == "repairs.dat" && kmText.Length == 0)
                    continue;
                DateTime rowDate;
                if (!TryParseGridDate(CellText(row, 0), out rowDate))
                    continue;
                decimal newKm;
                if (car.Length == 0 || !KiloLedgerCodec.TryNumber(kmText, out newKm) || newKm < 0)
                    continue;
                decimal prevKm;
                decimal nextKm;
                FindMileageNeighborsFromGrids(car, rowDate, grid, i, false, out prevKm, out nextKm);
                string warning = FormatMileageWarning(newKm, prevKm, -1);
                if (warning == null)
                    continue;
                string context = fileName == "fuel.dat" ? L10n.Get("label.fuel_entry") : L10n.Get("tab.repairs");
                string message = context + " " + CellText(row, 0) + " / " + car + ":\r\n" + warning;
                if (MessageBox.Show(this, message, L10n.Get("label.odometer"), MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return false;
            }
            return true;
        }

        private void FindMileageNeighborsFromGrids(
            string car,
            DateTime targetDate,
            DataGridView excludeGrid,
            int excludeRow,
            bool includeSameDateAsPrev,
            out decimal prevKm,
            out decimal nextKm)
        {
            DateTime bestPrevDate = DateTime.MinValue;
            DateTime bestNextDate = DateTime.MaxValue;
            prevKm = -1;
            nextKm = -1;
            ScanMileageNeighbors(fuelGrid, car, targetDate,
                Object.ReferenceEquals(excludeGrid, fuelGrid) ? excludeRow : -1,
                includeSameDateAsPrev, ref bestPrevDate, ref prevKm, ref bestNextDate, ref nextKm);
            ScanMileageNeighbors(repairsGrid, car, targetDate,
                Object.ReferenceEquals(excludeGrid, repairsGrid) ? excludeRow : -1,
                includeSameDateAsPrev, ref bestPrevDate, ref prevKm, ref bestNextDate, ref nextKm);
        }

        private static void ScanMileageNeighbors(
            DataGridView grid,
            string car,
            DateTime targetDate,
            int excludeRow,
            bool includeSameDateAsPrev,
            ref DateTime bestPrevDate,
            ref decimal prevKm,
            ref DateTime bestNextDate,
            ref decimal nextKm)
        {
            for (int i = 0; i < grid.Rows.Count; i++)
            {
                if (i == excludeRow)
                    continue;
                DataGridViewRow row = grid.Rows[i];
                if (row.IsNewRow)
                    continue;
                if (!String.Equals(CellText(row, 1), car, StringComparison.OrdinalIgnoreCase))
                    continue;
                DateTime otherDate;
                if (!TryParseGridDate(CellText(row, 0), out otherDate))
                    continue;
                decimal km;
                if (!KiloLedgerCodec.TryNumber(CellText(row, 2), out km) || km < 0)
                    continue;
                if (otherDate < targetDate || (includeSameDateAsPrev && otherDate == targetDate))
                {
                    if (prevKm < 0 || otherDate > bestPrevDate || (otherDate == bestPrevDate && km > prevKm))
                    {
                        bestPrevDate = otherDate;
                        prevKm = km;
                    }
                }
                else if (otherDate > targetDate)
                {
                    if (nextKm < 0 || otherDate < bestNextDate || (otherDate == bestNextDate && km < nextKm))
                    {
                        bestNextDate = otherDate;
                        nextKm = km;
                    }
                }
            }
        }

        private decimal LatestMileageFromGrids(string car)
        {
            DateTime bestDate = DateTime.MinValue;
            decimal bestKm = -1;
            ScanLatestMileage(fuelGrid, car, ref bestDate, ref bestKm);
            ScanLatestMileage(repairsGrid, car, ref bestDate, ref bestKm);
            return bestKm;
        }

        private static void ScanLatestMileage(DataGridView grid, string car,
            ref DateTime bestDate, ref decimal bestKm)
        {
            for (int i = 0; i < grid.Rows.Count; i++)
            {
                DataGridViewRow row = grid.Rows[i];
                if (row.IsNewRow)
                    continue;
                if (!String.Equals(CellText(row, 1), car, StringComparison.OrdinalIgnoreCase))
                    continue;
                decimal km;
                if (!KiloLedgerCodec.TryNumber(CellText(row, 2), out km) || km < 0)
                    continue;
                DateTime date;
                if (!TryParseGridDate(CellText(row, 0), out date))
                    date = DateTime.MinValue;
                if (bestKm < 0 || date > bestDate || (date == bestDate && km > bestKm))
                {
                    bestDate = date;
                    bestKm = km;
                }
            }
        }

        private static bool TryParseGridDate(string text, out DateTime date)
        {
            date = DateTime.MinValue;
            string normalized = KiloLedgerCodec.NormalizeDate(text);
            if (String.IsNullOrEmpty(normalized))
                return false;
            return DateTime.TryParseExact(normalized, "yyyy-MM-dd", CultureInfo.InvariantCulture,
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
}
