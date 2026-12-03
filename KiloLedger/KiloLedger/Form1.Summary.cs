using KiloLedger.Localization;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace CarExpenses
{
    public partial class Form1
    {
        private delegate string SearchHaystack(string[] row);

        private sealed class SummaryData
        {
            internal decimal FuelTotal;
            internal decimal RepairTotal;
            internal decimal ExpenseTotal;
            internal decimal UtilityTotal;
            internal decimal YearFuel;
            internal decimal YearRepair;
            internal decimal YearExpense;
            internal decimal YearUtility;
            internal decimal PurposePersonal;
            internal decimal PurposeWork;
            internal decimal PurposeOther;
            internal bool AnyPurpose;
            internal decimal MinimumMileage = Decimal.MaxValue;
            internal decimal MaximumMileage;
            internal decimal CurrentMileage;
            internal decimal LastOilMileage;
            internal decimal LastTimingMileage;
            internal string LastOilDate = "";
            internal string LastTimingDate = "";
            internal readonly Dictionary<string, decimal[]> StationStats = new Dictionary<string, decimal[]>();
            internal readonly Dictionary<string, decimal> ByCategory = new Dictionary<string, decimal>();
            internal readonly Dictionary<string, decimal[]> MonthlyTotals = new Dictionary<string, decimal[]>();
        }

        private void ShowSummary()
        {
            screenType = "summary";
            homeCarLabel = null;
            homeLogoPanel = null;
            homeButtonsPanel = null;
            screenHeading = null;
            recordList = null;
            homeButtons = null;
            Controls.Clear();
            Text = L10n.Get("tab.summary");
            screenHeading = new Label();
            screenHeading.Text = (L10n.Get("title.summary_dot") + " ") + currentCar + CarsMeta.HeaderSuffix(currentCar);
            StyleHeading(screenHeading);
            Controls.Add(screenHeading);

            summaryBox = new TextBox();
            summaryBox.Multiline = true;
            summaryBox.ReadOnly = true;
            summaryBox.ScrollBars = ScrollBars.Vertical;
            summaryBox.BackColor = Color.FromArgb(245, 248, 251);
            summaryBox.ForeColor = Color.FromArgb(35, 51, 70);
            try
            {
                summaryBox.Text = BuildSummary();
            }
            catch (Exception ex)
            {
                MessageBox.Show((L10n.Get("error.build_summary_failed") + " ") + ex.Message, L10n.Get("title.error"));
                ShowHome();
                return;
            }
            Controls.Add(summaryBox);

            MainMenu menu = new MainMenu();
            MenuItem actions = CreateMenuItem(L10n.Get("menu.actions"));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.compare_periods"), new EventHandler(ShowPeriodCompareFromMenu)));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("title.period_report"), new EventHandler(ExportPeriodReportFromMenu)));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.year_report"), new EventHandler(ExportYearReportFromMenu)));
            menu.MenuItems.Add(actions);
            menu.MenuItems.Add(CreateMenuItem(L10n.Get("button.back"), new EventHandler(ShowHomeFromMenu)));
            Menu = menu;
            LayoutScreen();
        }

        private void SavePeriodReport(string from, string to)
        {
            List<string[]> fuels = DataStore.LoadFuel();
            List<string[]> repairs = DataStore.LoadRepairs();
            List<string[]> expenses = DataStore.LoadExpenses();
            List<string[]> utilities = DataStore.LoadUtilities();
            PeriodCompare.Totals totals = PeriodCompare.Build(
                currentCar, fuels, repairs, expenses, utilities, from, to);
            PeriodCompare.AddTripKm(totals, currentCar, DataStore.LoadTrips(), from, to);
            PeriodCompare.ApplyBudget(totals, ToSettings.GetBudgetMonth(), from, to);
            string text = PeriodReport.FormatText(currentCar, from, to, totals, Cur());

            string fileName = "Report_" + from + "_" + to + ".txt";
            string folder = @"\My Documents\KiloLedger";
            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, fileName);
            using (StreamWriter writer = new StreamWriter(path, false))
                writer.Write(text);
            string htmlPath = Path.ChangeExtension(path, ".html");
            using (StreamWriter writer = new StreamWriter(htmlPath, false, Encoding.UTF8))
                writer.Write(PeriodReport.FormatHtml(currentCar, from, to, totals, Cur()));

            MessageBox.Show(text + ("\r\n\r\n" + L10n.Get("msg.saved_colon") + "\r\n") + path + "\r\n" + htmlPath,
                L10n.Get("title.period_report"));
        }

        private SummaryData CollectSummaryData(string yearPrefix, List<string[]> fuels,
            List<string[]> repairs, List<string[]> expenses, List<string[]> utilities)
        {
            SummaryData data = new SummaryData();
            for (int i = 0; i < fuels.Count; i++)
            {
                string[] row = fuels[i];
                decimal amount = DataStore.NumberOrZero(row[4]);
                AddMonthlyAmount(data.MonthlyTotals, row[0], 0, amount);
                if (row[1] != currentCar)
                    continue;
                data.FuelTotal += amount;
                if (row[0] != null && row[0].StartsWith(yearPrefix))
                    data.YearFuel += amount;
                AddMileageReading(row[2], ref data.CurrentMileage, ref data.MinimumMileage, ref data.MaximumMileage);
                string purpose = GetPurpose(row);
                if (purpose.Length > 0)
                {
                    data.AnyPurpose = true;
                    if (String.Compare(purpose, "Личный", StringComparison.OrdinalIgnoreCase) == 0)
                        data.PurposePersonal += amount;
                    else if (String.Compare(purpose, "Работа", StringComparison.OrdinalIgnoreCase) == 0)
                        data.PurposeWork += amount;
                    else
                        data.PurposeOther += amount;
                }
                RecordStationStat(data.StationStats, row, amount);
            }

            for (int i = 0; i < repairs.Count; i++)
            {
                string[] row = repairs[i];
                decimal amount = DataStore.NumberOrZero(row[7]);
                AddMonthlyAmount(data.MonthlyTotals, row[0], 1, amount);
                if (row[1] != currentCar)
                    continue;
                data.RepairTotal += amount;
                if (row[0] != null && row[0].StartsWith(yearPrefix))
                    data.YearRepair += amount;
                string category = row[3];
                if (!data.ByCategory.ContainsKey(category))
                    data.ByCategory.Add(category, 0);
                data.ByCategory[category] += amount;

                decimal mileage;
                if (!DataStore.TryNumber(row[2], out mileage) || mileage < 0)
                    continue;
                AddMileageReading(row[2], ref data.CurrentMileage, ref data.MinimumMileage, ref data.MaximumMileage);
                if (row[3] == "ТО Масло" &&
                    (mileage > data.LastOilMileage ||
                    (mileage == data.LastOilMileage && String.CompareOrdinal(row[0], data.LastOilDate) > 0)))
                {
                    data.LastOilMileage = mileage;
                    data.LastOilDate = row[0];
                }
                if (row[3] == "ТО ГРМ" &&
                    (mileage > data.LastTimingMileage ||
                    (mileage == data.LastTimingMileage && String.CompareOrdinal(row[0], data.LastTimingDate) > 0)))
                {
                    data.LastTimingMileage = mileage;
                    data.LastTimingDate = row[0];
                }
            }

            for (int i = 0; i < expenses.Count; i++)
            {
                string[] row = expenses[i];
                if (row.Length < 5)
                    continue;
                decimal amount = DataStore.NumberOrZero(row[4]);
                AddMonthlyAmount(data.MonthlyTotals, row[0], 3, amount);
                if (row[1] == currentCar)
                {
                    data.ExpenseTotal += amount;
                    if (row[0] != null && row[0].StartsWith(yearPrefix))
                        data.YearExpense += amount;
                }
            }

            for (int i = 0; i < utilities.Count; i++)
            {
                decimal amount = UtilityTotal(utilities[i]);
                data.UtilityTotal += amount;
                AddMonthlyAmount(data.MonthlyTotals, utilities[i][0], 2, amount);
                if (utilities[i][0] != null && utilities[i][0].StartsWith(yearPrefix))
                    data.YearUtility += amount;
            }
            return data;
        }

        private static void RecordStationStat(Dictionary<string, decimal[]> stationStats,
            string[] row, decimal amount)
        {
            string station = GetStation(row);
            if (station.Length == 0)
                return;
            decimal price = DataStore.NumberOrZero(FieldAt(row, 5));
            if (price <= 0)
            {
                decimal liters = DataStore.NumberOrZero(row[3]);
                if (liters > 0)
                    price = amount / liters;
            }
            string key = station;
            decimal[] bucket = null;
            if (stationStats.ContainsKey(key))
            {
                bucket = stationStats[key];
            }
            else
            {
                IDictionaryEnumerator en = stationStats.GetEnumerator();
                while (en.MoveNext())
                {
                    string existing = en.Key as string;
                    if (existing != null && String.Compare(existing, station, StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        key = existing;
                        bucket = en.Value as decimal[];
                        break;
                    }
                }
                if (bucket == null)
                {
                    bucket = new decimal[2];
                    stationStats[station] = bucket;
                    key = station;
                }
            }
            bucket[0] += 1;
            bucket[1] += price;
            stationStats[key] = bucket;
        }

        private string FormatSummaryHeaderAndTotals(SummaryData data)
        {
            CarPassport passport = CarsMeta.Get(currentCar);
            StringBuilder sb = new StringBuilder();
            sb.Append(currentCar).Append(CarsMeta.HeaderSuffix(currentCar));
            if (passport.Vin.Length > 0 || passport.TankLiters.Length > 0 || passport.Note.Length > 0)
            {
                sb.Append("\r\n");
                if (passport.Vin.Length > 0)
                    sb.Append("VIN: ").Append(passport.Vin);
                if (passport.TankLiters.Length > 0)
                {
                    if (passport.Vin.Length > 0)
                        sb.Append(" · ");
                    sb.Append(L10n.Get("label.tank_short")).Append(" ").Append(passport.TankLiters)
                      .Append(" ").Append(L10n.Get("unit.liters_short"));
                }
                if (passport.Note.Length > 0)
                    sb.Append("\r\n").Append(passport.Note);
            }
            sb.Append("\r\n\r\n").Append(L10n.Get("summary.fuel_section_colon")).Append(" ").Append(Money(data.FuelTotal)).Append(" ").Append(Cur())
              .Append("\r\n").Append(L10n.Get("summary.repairs_section_colon")).Append(" ").Append(Money(data.RepairTotal)).Append(" ").Append(Cur())
              .Append("\r\n").Append(L10n.Get("summary.expenses_section_colon")).Append(" ").Append(Money(data.ExpenseTotal)).Append(" ").Append(Cur()).Append("\r\n");

            if (data.AnyPurpose)
            {
                sb.Append("\r\n").Append(L10n.Get("report.fuel_by_purpose_personal")).Append(" ").Append(Money(data.PurposePersonal)).Append(" ").Append(Cur())
                  .Append("\r\n").Append(L10n.Get("purpose.work_colon")).Append(" ").Append(Money(data.PurposeWork)).Append(" ").Append(Cur());
                if (data.PurposeOther > 0)
                    sb.Append("\r\n").Append(L10n.Get("report.other_colon")).Append(" ").Append(Money(data.PurposeOther)).Append(" ").Append(Cur());
                sb.Append("\r\n");
            }

            if (data.StationStats.Count > 0)
            {
                sb.Append("\r\n").Append(L10n.Get("label.station_colon"));
                ArrayList stationNames = new ArrayList();
                foreach (string name in data.StationStats.Keys)
                    stationNames.Add(name);
                stationNames.Sort(new CaseInsensitiveComparer());
                for (int s = 0; s < stationNames.Count; s++)
                {
                    string name = (string)stationNames[s];
                    decimal[] bucket = data.StationStats[name];
                    int count = (int)bucket[0];
                    decimal avg = count > 0 ? bucket[1] / count : 0;
                    sb.Append("\r\n").Append(name).Append(": ").Append(count.ToString(CultureInfo.InvariantCulture))
                      .Append(" ").Append(L10n.Get("summary.dot_avg")).Append(" ").Append(Money(avg)).Append(" ")
                      .Append(Cur()).Append(L10n.Get("unit.per_liter"));
                }
                sb.Append("\r\n");
            }

            sb.Append(L10n.Get("summary.counted_cost_per_km")).Append(" ");
            if (data.MinimumMileage != Decimal.MaxValue && data.MaximumMileage > data.MinimumMileage)
            {
                sb.Append(Money((data.FuelTotal + data.RepairTotal + data.ExpenseTotal) /
                    (data.MaximumMileage - data.MinimumMileage))).Append(" ").Append(Cur())
                  .Append(L10n.Get("unit.per_km")).Append("\r\n");
            }
            else
            {
                sb.Append(L10n.Get("forecast.insufficient_mileage")).Append("\r\n");
            }

            sb.Append("\r\n").Append(L10n.Get("report.repairs_by_cat_colon")).Append("\r\n");
            foreach (KeyValuePair<string, decimal> pair in data.ByCategory)
                sb.Append(pair.Key).Append(": ").Append(Money(pair.Value)).Append(" ").Append(Cur()).Append("\r\n");
            sb.Append("\r\n").Append(L10n.Get("summary.utilities_all_time")).Append("\r\n")
              .Append(Money(data.UtilityTotal)).Append(" ").Append(Cur());
            return sb.ToString();
        }

        private string FormatSummaryPeriodsAndService(SummaryData data, string yearPrefix,
            List<string> cars, List<string[]> fuels, List<string[]> repairs, List<string[]> expenses,
            out ToIntervals intervals)
        {
            StringBuilder sb = new StringBuilder();
            string monthKey = DateTime.Now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            decimal monthFuel = 0, monthRepair = 0, monthExpense = 0, monthUtility = 0;
            decimal[] monthBucket;
            if (data.MonthlyTotals.TryGetValue(monthKey, out monthBucket))
            {
                monthFuel = monthBucket[0];
                monthRepair = monthBucket[1];
                monthUtility = monthBucket[2];
                monthExpense = monthBucket.Length > 3 ? monthBucket[3] : 0m;
            }
            sb.Append(FormatBudgetBlock(monthKey, monthFuel + monthRepair + monthExpense, monthUtility));
            sb.Append("\r\n\r\n").Append(L10n.Get("summary.year_totals")).Append(" ").Append(yearPrefix).Append(":\r\n")
              .Append(L10n.Get("label.fuel_colon")).Append(" ").Append(Money(data.YearFuel)).Append(" ").Append(Cur()).Append("\r\n")
              .Append(L10n.Get("label.repairs_colon")).Append(" ").Append(Money(data.YearRepair)).Append(" ").Append(Cur()).Append("\r\n")
              .Append(L10n.Get("label.expenses_colon")).Append(" ").Append(Money(data.YearExpense)).Append(" ").Append(Cur()).Append("\r\n")
              .Append(L10n.Get("label.utilities_colon")).Append(" ").Append(Money(data.YearUtility)).Append(" ").Append(Cur()).Append("\r\n")
              .Append(L10n.Get("report.total_colon")).Append(" ")
              .Append(Money(data.YearFuel + data.YearRepair + data.YearExpense + data.YearUtility))
              .Append(" ").Append(Cur()).Append("\r\n\r\n").Append(L10n.Get("summary.monthly_expenses_12")).Append("\r\n");

            List<string> months = new List<string>(data.MonthlyTotals.Keys);
            months.Sort(StringComparer.Ordinal);
            int firstMonth = Math.Max(0, months.Count - 12);
            for (int i = firstMonth; i < months.Count; i++)
            {
                decimal[] totals = data.MonthlyTotals[months[i]];
                sb.Append(months[i]).Append(L10n.Get("summary.colon_fuel")).Append(" ").Append(Money(totals[0]))
                  .Append(L10n.Get("summary.comma_repairs")).Append(" ").Append(Money(totals[1]))
                  .Append(L10n.Get("summary.comma_utilities")).Append(" ").Append(Money(totals[2]))
                  .Append(L10n.Get("summary.comma_expenses")).Append(" ")
                  .Append(Money(totals.Length > 3 ? totals[3] : 0m)).Append(" ").Append(Cur()).Append("\r\n");
            }
            sb.Append("\r\n").Append(CarCompare.FormatBlock(
                CarCompare.Build(cars, fuels, repairs, expenses), Cur())).Append("\r\n");
            sb.Append("\r\n").Append(L10n.Get("forecast.current_odometer_colon")).Append(" ")
              .Append(Money(data.CurrentMileage)).Append(" ").Append(L10n.Get("unit.km")).Append("\r\n");
            intervals = ToSettings.Load();
            sb.Append(ServiceStatus(L10n.Get("service.oil_change"), data.CurrentMileage, data.LastOilMileage,
                data.LastOilDate, intervals.OilInterval, intervals.OilWarn)).Append("\r\n");
            sb.Append(ServiceStatus(L10n.Get("service.timing_belt"), data.CurrentMileage, data.LastTimingMileage,
                data.LastTimingDate, intervals.BeltInterval, intervals.BeltWarn));
            return sb.ToString();
        }

        private static void AddMonthlyAmount(Dictionary<string, decimal[]> totals,
            string date, int category, decimal amount)
        {
            DateTime month;
            if (date == null || date.Length < 7 || !DataStore.TryParseYm(date.Substring(0, 7), out month))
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

        private static void AddMileageReading(string value, ref decimal currentMileage,
            ref decimal minimumMileage, ref decimal maximumMileage)
        {
            decimal mileage;
            if (!DataStore.TryNumber(value, out mileage) || mileage < 0)
                return;
            if (mileage > currentMileage)
                currentMileage = mileage;
            if (mileage < minimumMileage)
                minimumMileage = mileage;
            if (mileage > maximumMileage)
                maximumMileage = mileage;
        }

        private static string ServiceStatus(string name, decimal currentMileage,
            decimal lastMileage, string lastDate, decimal interval, decimal warningDistance)
        {
            if (lastMileage == 0)
                return name + L10n.Get("forecast.no_replacement");
            string lastService = (L10n.Get("summary.last_record") + " ") + lastDate + ", " +
                Money(lastMileage) + (" " + L10n.Get("unit.km_semi") + " ");
            decimal since = currentMileage - lastMileage;
            if (since >= interval)
                return name + ": " + lastService + L10n.Get("forecast.replacement_needed");
            if (since >= interval - warningDistance)
                return name + ": " + lastService + L10n.Get("forecast.due_soon_open") +
                    Money(interval - since) + (" " + L10n.Get("unit.km_close"));
            return name + ": " + lastService + L10n.Get("forecast.ok_open") +
                Money(interval - since) + (" " + L10n.Get("unit.km_close"));
        }

        private void ShowDataIntegrityFromMenu(object sender, EventArgs e)
        {
            try
            {
                DataIntegrity.Report report = DataIntegrity.Check();
                string text = DataIntegrity.Format(report);
                if (report.CanSimpleFix)
                {
                    DialogResult answer = MessageBox.Show(
                        text + ("\r\n\r\n" + L10n.Get("confirm.quick_fix_categories")),
                        L10n.Get("button.data_integrity"), MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                    if (answer == DialogResult.Yes)
                    {
                        int n = DataIntegrity.ApplySimpleFixes(report);
                        MessageBox.Show(n > 0
                            ? (L10n.Get("msg.categories_added") + " ") + n + "."
                            : L10n.Get("integrity.nothing_to_fix"),
                            L10n.Get("button.data_integrity"));
                    }
                }
                else
                {
                    MessageBox.Show(text, L10n.Get("button.data_integrity"));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show((L10n.Get("error.integrity_check_failed") + " ") + ex.Message,
                    L10n.Get("button.data_integrity"));
            }
        }

        private void ShowDuplicatesFromMenu(object sender, EventArgs e)
        {
            List<DuplicateFinder.Group> groups;
            try
            {
                groups = DuplicateFinder.FindAll();
            }
            catch (Exception ex)
            {
                MessageBox.Show((L10n.Get("error.find_duplicates_failed") + " ") + ex.Message, L10n.Get("title.error"));
                return;
            }
            if (groups.Count == 0)
            {
                MessageBox.Show(L10n.Get("msg.no_duplicates"), L10n.Get("button.duplicates"));
                return;
            }

            using (Form dialog = new Form())
            {
                dialog.Text = L10n.Get("button.duplicates");
                dialog.WindowState = FormWindowState.Maximized;
                dialog.MinimizeBox = false;

                ListBox list = new ListBox();
                list.Location = new Point(4, 4);
                dialog.Controls.Add(list);

                List<object> items = new List<object>();
                for (int g = 0; g < groups.Count; g++)
                {
                    DuplicateFinder.Group group = groups[g];
                    list.Items.Add("--- " + group.Title + " · " + group.Reason +
                        " (" + group.Indexes.Count.ToString() + ") ---");
                    items.Add(null);
                    for (int i = 0; i < group.Rows.Count; i++)
                    {
                        list.Items.Add((i == 0 ? "  ✓ " : "  · ") +
                            DuplicateFinder.FormatRow(group.Rows[i]));
                        items.Add(group);
                    }
                }

                MainMenu menu = new MainMenu();
                MenuItem actions = CreateMenuItem(L10n.Get("menu.actions"));
                actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.delete_extra_keep_first"),
                    new EventHandler(delegate
                    {
                        int selected = list.SelectedIndex;
                        if (selected < 0 || selected >= items.Count || items[selected] == null)
                        {
                            MessageBox.Show(L10n.Get("error.select_record_in_dup_group"), L10n.Get("button.duplicates"));
                            return;
                        }
                        DuplicateFinder.Group group = (DuplicateFinder.Group)items[selected];
                        if (MessageBox.Show(
                            (L10n.Get("button.delete") + " ") + (group.Indexes.Count - 1).ToString() +
                            (" " + L10n.Get("dup.confirm_delete_extra_suffix")),
                            L10n.Get("button.duplicates"), MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                            return;
                        List<int> toDelete = new List<int>();
                        for (int i = 1; i < group.Indexes.Count; i++)
                            toDelete.Add(group.Indexes[i]);
                        toDelete.Sort();
                        bool ok = TrySave(delegate
                        {
                            for (int i = toDelete.Count - 1; i >= 0; i--)
                            {
                                int index = toDelete[i];
                                if (group.FileName == "fuel.dat")
                                    DataStore.DeleteFuelAt(index);
                                else if (group.FileName == "repairs.dat")
                                    DataStore.DeleteRepairAt(index);
                                else if (group.FileName == "expenses.dat")
                                    DataStore.DeleteExpenseAt(index);
                                else if (group.FileName == "utilities.dat")
                                    DataStore.DeleteUtilityAt(index);
                            }
                        });
                        if (!ok)
                            return;
                        dialog.Close();
                        MessageBox.Show(L10n.Get("msg.extra_records_deleted"), L10n.Get("button.duplicates"));
                    })));
                menu.MenuItems.Add(actions);
                menu.MenuItems.Add(CreateMenuItem(L10n.Get("button.close"), new EventHandler(delegate
                {
                    dialog.Close();
                })));
                dialog.Menu = menu;

                dialog.Resize += new EventHandler(delegate
                {
                    list.Size = new Size(dialog.ClientSize.Width - 8, dialog.ClientSize.Height - 8);
                });
                list.Size = new Size(dialog.ClientSize.Width - 8, dialog.ClientSize.Height - 8);
                dialog.ShowDialog();
            }
        }

        private void ShowGlobalSearch(object sender, EventArgs e)
        {
            using (Form searchForm = new Form())
            {
                searchForm.Text = L10n.Get("title.search");
                searchForm.WindowState = FormWindowState.Maximized;
                searchForm.MinimizeBox = false;

                Label hint = new Label();
                hint.Text = L10n.Get("label.text_search_colon");
                searchForm.Controls.Add(hint);

                TextBox queryBox = new TextBox();
                searchForm.Controls.Add(queryBox);

                Button findButton = new Button();
                findButton.Text = L10n.Get("button.search");
                searchForm.Controls.Add(findButton);

                Button closeButton = new Button();
                closeButton.Text = L10n.Get("button.close");
                closeButton.Click += delegate { searchForm.Close(); };
                searchForm.Controls.Add(closeButton);

                ListBox results = new ListBox();
                searchForm.Controls.Add(results);

                EventHandler layoutSearch = delegate
                {
                    int w = Math.Max(180, searchForm.ClientSize.Width);
                    int h = Math.Max(180, searchForm.ClientSize.Height);
                    int btnW = Math.Max(80, (w - 24) / 2);
                    hint.Location = new Point(8, 8);
                    hint.Size = new Size(w - 16, 20);
                    queryBox.Location = new Point(8, 30);
                    queryBox.Size = new Size(w - 16, 22);
                    findButton.Location = new Point(8, 58);
                    findButton.Size = new Size(btnW, 28);
                    closeButton.Location = new Point(16 + btnW, 58);
                    closeButton.Size = new Size(btnW, 28);
                    results.Location = new Point(8, 92);
                    results.Size = new Size(w - 16, Math.Max(40, h - 100));
                };
                searchForm.Resize += layoutSearch;
                layoutSearch(searchForm, EventArgs.Empty);

                List<string> hitSections = new List<string>();
                List<string> hitCars = new List<string>();
                List<int> hitIndexes = new List<int>();

                findButton.Click += delegate
                {
                    results.Items.Clear();
                    hitSections.Clear();
                    hitCars.Clear();
                    hitIndexes.Clear();
                    string q = (queryBox.Text ?? "").Trim().ToLower();
                    if (q.Length == 0)
                        return;
                    CollectKpkHits(results, hitSections, hitCars, hitIndexes, FuelSection,
                        q, DataStore.LoadFuel(), delegate(string[] row)
                        {
                            return FieldAt(row, 6) + " " + GetPurpose(row) + " " +
                                GetStation(row) + " " + FieldAt(row, 1);
                        });
                    CollectKpkHits(results, hitSections, hitCars, hitIndexes, RepairSection,
                        q, DataStore.LoadRepairs(), delegate(string[] row)
                        {
                            return FieldAt(row, 3) + " " + FieldAt(row, 4) + " " + FieldAt(row, 5) +
                                " " + FieldAt(row, 8) + " " + FieldAt(row, 1);
                        });
                    CollectKpkHits(results, hitSections, hitCars, hitIndexes, ExpensesSection,
                        q, DataStore.LoadExpenses(), delegate(string[] row)
                        {
                            return FieldAt(row, 2) + " " + FieldAt(row, 3) + " " + FieldAt(row, 5) +
                                " " + FieldAt(row, 1);
                        });
                    CollectKpkHits(results, hitSections, hitCars, hitIndexes, UtilitiesSection,
                        q, DataStore.LoadUtilities(), delegate(string[] row)
                        {
                            StringBuilder sb = new StringBuilder(FieldAt(row, 0));
                            for (int i = 0; i < DataStore.UtilityLabels.Length && i + 1 < row.Length; i++)
                                sb.Append(' ').Append(DataStore.GetUtilityLabel(i)).Append(' ')
                                    .Append(row[i + 1]);
                            return sb.ToString();
                        });
                    if (results.Items.Count == 0)
                        results.Items.Add(L10n.Get("search.nothing_found"));
                };

                results.SelectedIndexChanged += delegate
                {
                    int index = results.SelectedIndex;
                    if (index < 0 || index >= hitSections.Count)
                        return;
                    string section = hitSections[index];
                    string car = hitCars[index];
                    if (car != null && car.Length > 0)
                        currentCar = car;
                    searchForm.DialogResult = DialogResult.OK;
                    searchForm.Close();
                    ShowRecords(section);
                };

                searchForm.ShowDialog();
            }
        }

        private static void CollectKpkHits(ListBox results, List<string> sections, List<string> cars,
            List<int> indexes, string section, string queryLower,
            List<string[]> rows, SearchHaystack haystack)
        {
            string label = SectionDisplayName(section);
            for (int i = 0; i < rows.Count; i++)
            {
                string text = haystack(rows[i]) ?? "";
                if (text.ToLower().IndexOf(queryLower) < 0)
                    continue;
                string date = FieldAt(rows[i], 0);
                string car = section == UtilitiesSection ? "" : FieldAt(rows[i], 1);
                string line = label + " · " + date +
                    (car.Length > 0 ? " · " + car : "") + " — " + ShortText(text.Trim(), 28);
                results.Items.Add(line);
                sections.Add(section);
                cars.Add(car);
                indexes.Add(i);
            }
        }
    }
}
