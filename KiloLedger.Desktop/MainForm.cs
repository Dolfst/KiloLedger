using KiloLedger.Localization;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using KiloLedger.Desktop.Data;

namespace KiloLedger.Desktop
{
    internal sealed partial class MainForm : Form
    {
        private const string AppVersion = "1.39.4";
        private const string BoostySupportUrl = "https://boosty.to/kiloledger";
        private bool chartShowsCostPerKm;
        private bool _firstRun;

        private string Cur()
        {
            return ToSettings.GetCurrency(repository.Settings);
        }

        private readonly KiloLedgerRepository repository = new KiloLedgerRepository();
        private readonly TextBox pathBox = new TextBox();
        private readonly TabControl tabs = new TabControl();
        private readonly DataGridView carsGrid = DesktopTheme.CreateGrid();
        private readonly DataGridView fuelGrid = DesktopTheme.CreateGrid();
        private readonly DataGridView repairsGrid = DesktopTheme.CreateGrid();
        private readonly DataGridView utilitiesGrid = DesktopTheme.CreateGrid();
        private readonly DataGridView categoriesGrid = DesktopTheme.CreateGrid();
        private readonly DataGridView expensesGrid = DesktopTheme.CreateGrid();
        private readonly DataGridView expenseCategoriesGrid = DesktopTheme.CreateGrid();
        private readonly TextBox summaryBox = new TextBox();
        private readonly MonthlyChartPanel summaryChart = new MonthlyChartPanel();
        private readonly TabPage summaryTab = new TabPage(L10n.Get("tab.summary")) { Tag = "tab.summary" };
        private readonly TabPage settingsTab = new TabPage(L10n.Get("tab.settings")) { Tag = "tab.settings" };
        private readonly List<Control> settingsLocalizable = new List<Control>();
        private readonly TextBox oilIntervalBox = new TextBox();
        private readonly TextBox oilWarnBox = new TextBox();
        private readonly TextBox beltIntervalBox = new TextBox();
        private readonly TextBox beltWarnBox = new TextBox();
        private readonly TextBox currencyBox = new TextBox();
        private readonly TextBox budgetBox = new TextBox();
        private readonly TextBox budgetWarnBox = new TextBox();
        private readonly TextBox backupRemindBox = new TextBox();
        private readonly TextBox reminderWarnBox = new TextBox();
        private readonly Panel sidebarPanel = new Panel();
        private readonly FlowLayoutPanel navList = new FlowLayoutPanel();
        private readonly List<Button> navButtons = new List<Button>();
        private readonly List<ToolStripMenuItem> localizableMenuItems = new List<ToolStripMenuItem>();
        private readonly List<Control> headerActions = new List<Control>();
        private readonly Label brandTitleLabel = new Label();
        private readonly Label brandVersionLabel = new Label();
        private readonly Label sectionTitleLabel = new Label();
        private Button quickFuelButton;
        private Button saveButton;
        private readonly ContextMenuStrip dbMenu = new ContextMenuStrip();
        private readonly ContextMenuStrip exchangeMenu = new ContextMenuStrip();
        private readonly ContextMenuStrip toolsMenu = new ContextMenuStrip();
        private readonly FlowLayoutPanel intervalRow;
        private readonly ComboBox defaultCarBox = new ComboBox();
        private readonly ComboBox languageBox = new ComboBox();
        private readonly StatusStrip statusStrip = new StatusStrip();
        private readonly ToolStripStatusLabel statusLabel = new ToolStripStatusLabel(L10n.Get("hint.open_folder_or_zip"));
        private readonly ToolStripStatusLabel reportLinkLabel = new ToolStripStatusLabel();
        private string lastDetailedReport = "";
        private string lastReportTitle = "KiloLedger";
        private readonly TextBox googleUrlBox = new TextBox();
        private bool suppressDirty;
        private bool dirty;
        private bool refreshingSummary;

        private readonly TextBox fuelFilterFrom = new TextBox();
        private readonly TextBox fuelFilterTo = new TextBox();
        private readonly TextBox fuelFilterText = new TextBox();
        private readonly ComboBox fuelFilterPurpose = new ComboBox();
        private readonly ComboBox fuelFilterStation = new ComboBox();
        private string fuelFilterFromValue = "";
        private string fuelFilterToValue = "";
        private string fuelFilterTextValue = "";
        private string fuelFilterPurposeValue = "";
        private string fuelFilterStationValue = "";

        private readonly TextBox repairFilterFrom = new TextBox();
        private readonly TextBox repairFilterTo = new TextBox();
        private readonly TextBox repairFilterText = new TextBox();
        private readonly ComboBox repairFilterCategory = new ComboBox();
        private string repairFilterFromValue = "";
        private string repairFilterToValue = "";
        private string repairFilterTextValue = "";
        private string repairFilterCategoryValue = "";

        private readonly TextBox expenseFilterFrom = new TextBox();
        private readonly TextBox expenseFilterTo = new TextBox();
        private readonly TextBox expenseFilterText = new TextBox();
        private readonly ComboBox expenseFilterCategory = new ComboBox();
        private string expenseFilterFromValue = "";
        private string expenseFilterToValue = "";
        private string expenseFilterTextValue = "";
        private string expenseFilterCategoryValue = "";

        private readonly TextBox utilityFilterFrom = new TextBox();
        private readonly TextBox utilityFilterTo = new TextBox();
        private readonly TextBox utilityFilterText = new TextBox();
        private string utilityFilterFromValue = "";
        private string utilityFilterToValue = "";
        private string utilityFilterTextValue = "";

        private readonly TextBox globalSearchBox = new TextBox();
        private bool suppressingMileagePrompt;
        private DataGridView mileageEditGrid;
        private int mileageEditRow = -1;
        private int mileageEditCol = -1;
        private object mileageEditPrevValue;

        public MainForm()
        {
            string savedLang = LoadStartupLanguage();
            if (String.IsNullOrEmpty(savedLang))
                savedLang = ToSettings.GetLanguage(repository.Settings);
            _firstRun = String.IsNullOrEmpty(savedLang);
            LocalizationManager.Instance.CurrentLanguage = _firstRun ? "ru" : savedLang;

            statusLabel.Text = L10n.Get("hint.open_folder_or_zip");
            summaryTab.Text = L10n.Get("tab.summary");
            settingsTab.Text = L10n.Get("tab.settings");

            Text = "KiloLedger " + ResolveVersion();
            Width = 1180;
            Height = 760;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(940, 600);
            Font = DesktopTheme.UiFont;
            BackColor = DesktopTheme.SurfaceBg;
            ForeColor = DesktopTheme.Navy;
            Icon loadedIcon = DesktopTheme.LoadAppIcon();
            if (loadedIcon != null)
                Icon = loadedIcon;

            sidebarPanel.Dock = DockStyle.Left;
            sidebarPanel.Width = 212;
            sidebarPanel.BackColor = DesktopTheme.Navy;

            Panel brandHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = DesktopTheme.NavyDark,
                Padding = new Padding(14, 12, 12, 8)
            };
            PictureBox brandIcon = new PictureBox
            {
                Width = 34,
                Height = 34,
                Dock = DockStyle.Left,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 10, 0)
            };
            try
            {
                if (Icon != null)
                {
                    using (Icon small = new Icon(Icon, new Size(32, 32)))
                        brandIcon.Image = small.ToBitmap();
                }
            }
            catch { }
            Panel brandTextHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10, 0, 0, 0),
                BackColor = Color.Transparent
            };
            brandTitleLabel.Text = "KiloLedger";
            brandTitleLabel.Font = DesktopTheme.BrandTitleFont;
            brandTitleLabel.ForeColor = Color.White;
            brandTitleLabel.Dock = DockStyle.Top;
            brandTitleLabel.Height = 24;
            brandVersionLabel.Text = "v" + ResolveVersion();
            brandVersionLabel.Font = DesktopTheme.SmallFont;
            brandVersionLabel.ForeColor = DesktopTheme.BrandVersionText;
            brandVersionLabel.Dock = DockStyle.Top;
            brandVersionLabel.Height = 18;
            brandTextHost.Controls.Add(brandVersionLabel);
            brandTextHost.Controls.Add(brandTitleLabel);
            Panel brandAccent = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 3,
                BackColor = DesktopTheme.AccentRed
            };
            brandHeader.Controls.Add(brandTextHost);
            if (brandIcon.Image != null)
                brandHeader.Controls.Add(brandIcon);
            brandHeader.Controls.Add(brandAccent);

            navList.Dock = DockStyle.Fill;
            navList.FlowDirection = FlowDirection.TopDown;
            navList.WrapContents = false;
            navList.AutoScroll = true;
            navList.Padding = new Padding(0, 10, 0, 10);
            navList.BackColor = DesktopTheme.Navy;

            sidebarPanel.Controls.Add(navList);
            sidebarPanel.Controls.Add(brandHeader);

            Panel headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.White,
                Padding = new Padding(16, 8, 16, 6)
            };
            headerPanel.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(DesktopTheme.CardBorder))
                    pe.Graphics.DrawLine(p, 0, headerPanel.Height - 1, headerPanel.Width, headerPanel.Height - 1);
            };

            Panel headerTopRow = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.White
            };

            Panel headerLeft = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White
            };
            sectionTitleLabel.Text = L10n.Get("tab.vehicles");
            sectionTitleLabel.Font = DesktopTheme.SectionTitleFont;
            sectionTitleLabel.ForeColor = DesktopTheme.Navy;
            sectionTitleLabel.Dock = DockStyle.Top;
            sectionTitleLabel.Height = 24;
            pathBox.ReadOnly = true;
            pathBox.BorderStyle = BorderStyle.None;
            pathBox.BackColor = Color.White;
            pathBox.ForeColor = DesktopTheme.SubtitleText;
            pathBox.Font = DesktopTheme.SmallFont;
            pathBox.Dock = DockStyle.Top;
            pathBox.Height = 18;
            pathBox.Text = L10n.Get("hint.open_folder_or_zip");
            headerLeft.Controls.Add(pathBox);
            headerLeft.Controls.Add(sectionTitleLabel);

            FlowLayoutPanel searchCluster = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                Padding = new Padding(8, 2, 0, 0),
                BackColor = Color.White
            };
            globalSearchBox.Width = 175;
            globalSearchBox.Margin = new Padding(0, 6, 4, 4);
            globalSearchBox.Text = L10n.Get("button.search_ellipsis");
            globalSearchBox.ForeColor = Color.Gray;
            globalSearchBox.GotFocus += delegate
            {
                if (globalSearchBox.ForeColor == Color.Gray)
                {
                    globalSearchBox.Text = "";
                    globalSearchBox.ForeColor = SystemColors.WindowText;
                }
            };
            globalSearchBox.KeyDown += GlobalSearchKeyDown;
            searchCluster.Controls.Add(globalSearchBox);
            Control searchBtn = DesktopTheme.MakeButton("button.search", OpenGlobalSearch);
            headerActions.Add(searchBtn);
            searchCluster.Controls.Add(searchBtn);

            headerTopRow.Controls.Add(headerLeft);
            headerTopRow.Controls.Add(searchCluster);

            FlowLayoutPanel actionsBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(0, 4, 0, 2),
                Margin = new Padding(0),
                BackColor = Color.White
            };

            quickFuelButton = DesktopTheme.MakeAccentButton("button.quick_fuel", OpenQuickFuelEntry);
            headerActions.Add(quickFuelButton);
            actionsBar.Controls.Add(quickFuelButton);

            saveButton = DesktopTheme.MakeButton("button.save_data", SaveData);
            headerActions.Add(saveButton);
            actionsBar.Controls.Add(saveButton);

            dbMenu.Items.Add(MakeMenuItem("button.open_folder", OpenFolder));
            dbMenu.Items.Add(MakeMenuItem("button.open_zip", OpenZip));
            dbMenu.Items.Add(MakeMenuItem("button.new_folder", CreateFolder));
            dbMenu.Items.Add(new ToolStripSeparator());
            dbMenu.Items.Add(MakeMenuItem("button.export_zip", SaveZip));
            Control dbBtn = DesktopTheme.MakeDropdownButton("menu.database", dbMenu);
            headerActions.Add(dbBtn);
            actionsBar.Controls.Add(dbBtn);

            exchangeMenu.Items.Add(MakeMenuItem("title.google_sync_hub", OpenGoogleSyncHub));
            exchangeMenu.Items.Add(new ToolStripSeparator());
            exchangeMenu.Items.Add(MakeMenuItem("button.import", OpenImportWizard));
            exchangeMenu.Items.Add(new ToolStripSeparator());
            exchangeMenu.Items.Add(MakeMenuItem("button.export_excel", ExportExcel));
            exchangeMenu.Items.Add(MakeMenuItem("button.import_excel", ImportExcel));
            exchangeMenu.Items.Add(new ToolStripSeparator());
            exchangeMenu.Items.Add(MakeMenuItem("button.export_csv", ExportCsv));
            exchangeMenu.Items.Add(MakeMenuItem("button.import_csv_folder", ImportCsvFolder));
            exchangeMenu.Items.Add(MakeMenuItem("button.csv_templates", ExportCsvTemplates));
            exchangeMenu.Items.Add(new ToolStripSeparator());
            exchangeMenu.Items.Add(MakeMenuItem("button.google_sync", SyncGoogle));
            exchangeMenu.Items.Add(MakeMenuItem("button.import_google", ImportGoogle));
            exchangeMenu.Items.Add(MakeMenuItem("button.google_wizard", OpenGoogleSyncWizard));
            exchangeMenu.Items.Add(MakeMenuItem("button.google_settings", ConfigureGoogleSync));
            Control exBtn = DesktopTheme.MakeDropdownButton("menu.exchange", exchangeMenu);
            headerActions.Add(exBtn);
            actionsBar.Controls.Add(exBtn);

            toolsMenu.Items.Add(MakeMenuItem("button.trip", OpenTripEntry));
            toolsMenu.Items.Add(MakeMenuItem("button.trip_report", ShowTripReport));
            toolsMenu.Items.Add(new ToolStripSeparator());
            toolsMenu.Items.Add(MakeMenuItem("button.attach_receipt", AttachReceiptPhoto));
            toolsMenu.Items.Add(MakeMenuItem("button.delete_receipt", DeleteReceiptPhoto));
            toolsMenu.Items.Add(new ToolStripSeparator());
            toolsMenu.Items.Add(MakeMenuItem("button.duplicates", OpenDuplicates));
            toolsMenu.Items.Add(MakeMenuItem("button.data_integrity", OpenDataIntegrity));
            toolsMenu.Items.Add(new ToolStripSeparator());
            toolsMenu.Items.Add(MakeMenuItem("title.about", ShowAboutDialog));
            Control toolsBtn = DesktopTheme.MakeDropdownButton("menu.tools", toolsMenu);
            headerActions.Add(toolsBtn);
            actionsBar.Controls.Add(toolsBtn);

            headerPanel.Controls.Add(actionsBar);
            headerPanel.Controls.Add(headerTopRow);

            tabs.Dock = DockStyle.Fill;
            tabs.Appearance = TabAppearance.FlatButtons;
            tabs.ItemSize = new Size(0, 1);
            tabs.SizeMode = TabSizeMode.Fixed;
            tabs.TabPages.Add(WrapGrid("tab.vehicles", carsGrid));
            tabs.TabPages.Add(WrapFilteredGrid("tab.fuel", fuelGrid, BuildFuelFilterBar(), BuildFuelContextBar()));
            tabs.TabPages.Add(WrapFilteredGrid("tab.repairs", repairsGrid, BuildRepairFilterBar(), BuildRecordContextBar()));
            tabs.TabPages.Add(WrapFilteredGrid("tab.expenses", expensesGrid, BuildExpenseFilterBar(), BuildRecordContextBar()));
            tabs.TabPages.Add(WrapGrid("tab.expense_categories", expenseCategoriesGrid));
            tabs.TabPages.Add(WrapFilteredGrid("tab.utilities", utilitiesGrid, BuildUtilityFilterBar()));
            tabs.TabPages.Add(WrapGrid("tab.categories", categoriesGrid));

            summaryTab.BackColor = DesktopTheme.SurfaceBg;
            summaryBox.Multiline = true;
            summaryBox.ReadOnly = true;
            summaryBox.ScrollBars = ScrollBars.Vertical;
            summaryBox.Dock = DockStyle.Fill;
            summaryBox.Font = DesktopTheme.MonoFont;
            summaryBox.BackColor = Color.White;
            summaryBox.ForeColor = DesktopTheme.Navy;
            summaryBox.BorderStyle = BorderStyle.None;
            summaryBox.Text = L10n.Get("message.select_folder");

            TableLayoutPanel summaryLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(0),
                BackColor = DesktopTheme.SurfaceBg
            };
            summaryLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            summaryLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 232));
            summaryLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            intervalRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 8),
                Padding = new Padding(6, 4, 6, 4),
                BackColor = Color.White
            };
            DesktopTheme.AttachBorderPaint(intervalRow, DesktopTheme.CardBorder);
            intervalRow.Controls.Add(DesktopTheme.MakeButton("button.compare_periods", ShowPeriodCompare));
            intervalRow.Controls.Add(DesktopTheme.MakeButton("button.period_report", ShowPeriodReport));
            intervalRow.Controls.Add(DesktopTheme.MakeButton("button.timeline", ShowCarTimeline));
            intervalRow.Controls.Add(DesktopTheme.MakeButton("button.save_summary", SaveSummaryText));
            intervalRow.Controls.Add(DesktopTheme.MakeButton("button.chart_cost_per_km", ToggleCostPerKmChart));
            intervalRow.Controls.Add(DesktopTheme.MakeButton("button.add_reminder", AddDateReminder));
            intervalRow.Controls.Add(DesktopTheme.MakeButton("button.delete_reminder", DeleteDateReminder));
            intervalRow.Controls.Add(DesktopTheme.MakeButton("button.add_note", AddCarNote));
            intervalRow.Controls.Add(DesktopTheme.MakeButton("button.edit_note", EditCarNote));
            intervalRow.Controls.Add(DesktopTheme.MakeButton("button.delete_note", DeleteCarNote));

            summaryChart.Dock = DockStyle.Fill;
            Panel chartCard = DesktopTheme.CreateBorderedCard(new Padding(8), new Padding(0, 0, 0, 8));
            chartCard.Dock = DockStyle.Fill;
            chartCard.Controls.Add(summaryChart);

            Panel summaryTextCard = DesktopTheme.CreateBorderedCard(new Padding(10), new Padding(0));
            summaryTextCard.Dock = DockStyle.Fill;
            summaryTextCard.Controls.Add(summaryBox);

            summaryLayout.Controls.Add(intervalRow, 0, 0);
            summaryLayout.Controls.Add(chartCard, 0, 1);
            summaryLayout.Controls.Add(summaryTextCard, 0, 2);
            summaryTab.Controls.Add(summaryLayout);
            tabs.TabPages.Add(summaryTab);

            settingsTab.BackColor = DesktopTheme.SurfaceBg;
            settingsTab.Controls.Add(BuildSettingsPage());
            tabs.TabPages.Add(settingsTab);
            tabs.SelectedIndexChanged += SummaryTabSelected;
            tabs.SelectedIndexChanged += delegate
            {
                SyncSidebarSelection();
                if (tabs.SelectedTab == settingsTab)
                    settingsTab.PerformLayout();
            };

            BuildSidebarNavItems();
            SyncSidebarSelection();

            Panel tabsHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 10, 12, 6),
                BackColor = DesktopTheme.SurfaceBg
            };
            tabsHost.Controls.Add(tabs);

            statusLabel.Spring = true;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            reportLinkLabel.Text = L10n.Get("button.last_report");
            reportLinkLabel.IsLink = true;
            reportLinkLabel.LinkColor = DesktopTheme.AccentRed;
            reportLinkLabel.Visible = false;
            reportLinkLabel.Click += delegate { ShowLastReportDialog(); };
            statusStrip.SizingGrip = false;
            statusStrip.BackColor = Color.White;
            statusStrip.Padding = new Padding(8, 2, 12, 2);
            statusStrip.Items.Add(statusLabel);
            statusStrip.Items.Add(reportLinkLabel);
            statusStrip.Dock = DockStyle.Bottom;

            Panel workspacePanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = DesktopTheme.SurfaceBg
            };
            workspacePanel.Controls.Add(tabsHost);
            workspacePanel.Controls.Add(headerPanel);
            workspacePanel.Controls.Add(statusStrip);

            Controls.Add(workspacePanel);
            Controls.Add(sidebarPanel);

            SetupCarsGrid();
            SetupFuelGrid();
            SetupRepairsGrid();
            SetupExpensesGrid();
            SetupExpenseCategoriesGrid();
            SetupUtilitiesGrid();
            SetupCategoriesGrid();

            WireDirty(carsGrid);
            WireDirty(fuelGrid);
            WireDirty(repairsGrid);
            WireDirty(expensesGrid);
            WireDirty(expenseCategoriesGrid);
            fuelGrid.DefaultValuesNeeded += FuelGridDefaultValuesNeeded;
            repairsGrid.DefaultValuesNeeded += EntityGridDefaultCarNeeded;
            expensesGrid.DefaultValuesNeeded += EntityGridDefaultCarNeeded;
            fuelGrid.CellBeginEdit += MileageCellBeginEdit;
            fuelGrid.CellEndEdit += MileageCellEndEdit;
            fuelGrid.DataError += delegate(object sender, DataGridViewDataErrorEventArgs e)
            {
                e.ThrowException = false;
            };
            repairsGrid.CellBeginEdit += MileageCellBeginEdit;
            repairsGrid.CellEndEdit += MileageCellEndEdit;
            WireDirty(utilitiesGrid);
            WireDirty(categoriesGrid);

            defaultCarBox.DropDownStyle = ComboBoxStyle.DropDownList;
            defaultCarBox.Width = 140;

            if (_firstRun)
                ShowLanguageSelectionDialog();
            else
                ApplyLanguageToUI();

            dirty = false;
            UpdateSaveDirtyVisual();
            statusLabel.Text = L10n.Get("hint.open_folder_or_zip");
            Shown += delegate
            {
                if (String.IsNullOrEmpty(repository.DirectoryPath) && carsGrid.Rows.Count <= 1 && fuelGrid.Rows.Count <= 1)
                {
                    dirty = false;
                    UpdateSaveDirtyVisual();
                    statusLabel.Text = L10n.Get("hint.open_folder_or_zip");
                }
                MaybeWarnRunningFromDownloads();
            };
        }

        private string LastFuelPricePerLiterFromGrid()
        {
            return LastFuelPricePerLiterForCar(null);
        }

        private string LastFuelPricePerLiterForCar(string car)
        {
            string bestDate = "";
            string bestPrice = "";
            for (int i = 0; i < fuelGrid.Rows.Count; i++)
            {
                DataGridViewRow row = fuelGrid.Rows[i];
                if (row.IsNewRow)
                    continue;
                if (!String.IsNullOrEmpty(car) &&
                    !String.Equals(CellText(row, 1), car, StringComparison.OrdinalIgnoreCase))
                    continue;
                string price = CellText(row, 5).Trim();
                if (price.Length == 0)
                    continue;
                string date = CellText(row, 0);
                if (bestPrice.Length == 0 ||
                    String.Compare(date, bestDate, StringComparison.Ordinal) >= 0)
                {
                    bestDate = date;
                    bestPrice = price;
                }
            }
            return bestPrice;
        }

        private string LastFuelKmForCar(string car)
        {
            decimal best = LatestMileageFromGrids(car);
            return best < 0 ? "" : best.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private bool LastFuelFullTankForCar(string car)
        {
            string bestDate = "";
            int bestIndex = -1;
            bool full = true;
            for (int i = 0; i < fuelGrid.Rows.Count; i++)
            {
                DataGridViewRow row = fuelGrid.Rows[i];
                if (row.IsNewRow)
                    continue;
                if (!String.IsNullOrEmpty(car) &&
                    !String.Equals(CellText(row, 1), car, StringComparison.OrdinalIgnoreCase))
                    continue;
                string date = CellText(row, 0);
                if (bestIndex < 0 ||
                    String.Compare(date, bestDate, StringComparison.Ordinal) > 0 ||
                    (date == bestDate && i > bestIndex))
                {
                    bestDate = date;
                    bestIndex = i;
                    object val = row.Cells.Count > 7 ? row.Cells[7].Value : null;
                    if (val is bool)
                        full = (bool)val;
                    else
                    {
                        string raw = Convert.ToString(val) ?? "";
                        full = raw != "0" &&
                            !String.Equals(raw, "false", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            return full;
        }

        private void ShowTripReport(object sender, EventArgs e)
        {
            string car = ResolveSummaryCar();
            decimal personal = 0;
            decimal work = 0;
            int count = 0;
            for (int i = 0; i < repository.TripsRows.Count; i++)
            {
                string[] content = RecordIds.StripId(repository.TripsRows[i]);
                if (content.Length < 7 ||
                    !String.Equals(content[1] ?? "", car, StringComparison.OrdinalIgnoreCase))
                    continue;
                decimal startKm;
                decimal endKm;
                if (!KiloLedgerCodec.TryNumber(content[2], out startKm) ||
                    !KiloLedgerCodec.TryNumber(content[3], out endKm) || endKm < startKm)
                    continue;
                decimal distance = endKm - startKm;
                if (String.Equals((content[4] ?? "").Trim(), "Работа",
                    StringComparison.OrdinalIgnoreCase))
                    work += distance;
                else
                    personal += distance;
                count++;
            }
            MessageBox.Show(this,
                (L10n.Get("trips.report_title_dot") + " ") + car +
                ("\n" + L10n.Get("label.quantity_colon") + " ") + count +
                ("\n" + L10n.Get("report.personal_colon") + " ") + personal.ToString("0.##", CultureInfo.InvariantCulture) + (" " + L10n.Get("unit.km")) +
                ("\n" + L10n.Get("report.work_colon") + " ") + work.ToString("0.##", CultureInfo.InvariantCulture) + (" " + L10n.Get("unit.km")) +
                ("\n" + L10n.Get("report.total_colon") + " ") + (personal + work).ToString("0.##", CultureInfo.InvariantCulture) + (" " + L10n.Get("unit.km")),
                L10n.Get("label.trips"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private List<string> CollectCarNames()
        {
            List<string> cars = new List<string>();
            for (int i = 0; i < repository.Cars.Count; i++)
            {
                string[] content = RecordIds.StripId(repository.Cars[i]);
                string name = content.Length > 0 ? (content[0] ?? "").Trim() : "";
                if (name.Length > 0)
                    cars.Add(name);
            }
            return cars;
        }

        private void OpenTripEntry(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                List<string> cars = CollectCarNames();
                if (cars.Count == 0)
                {
                    MessageBox.Show(this, L10n.Get("error.no_cars"), L10n.Get("button.trip"),
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                using (Form dialog = DesktopTheme.CreateFixedDialog(L10n.Get("title.new_trip"), 420, 390))
                {
                    ComboBox carBox = new ComboBox { Left = 16, Top = 82, Width = 370, DropDownStyle = ComboBoxStyle.DropDownList };
                    for (int i = 0; i < cars.Count; i++) carBox.Items.Add(cars[i]);
                    carBox.SelectedIndex = 0;
                    TextBox dateBox = new TextBox
                    {
                        Left = 16,
                        Top = 36,
                        Width = 370,
                        Text = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    };
                    TextBox startBox = new TextBox { Left = 16, Top = 126, Width = 180 };
                    TextBox endBox = new TextBox { Left = 206, Top = 126, Width = 180 };
                    ComboBox purposeBox = new ComboBox { Left = 16, Top = 180, Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
                    purposeBox.Items.Add("Личный");
                    purposeBox.Items.Add("Работа");
                    purposeBox.SelectedIndex = 0;
                    TextBox driverBox = new TextBox { Left = 206, Top = 180, Width = 180 };
                    TextBox commentBox = new TextBox { Left = 16, Top = 234, Width = 370 };

                    Button ok = new Button { Text = L10n.Get("button.save"), Left = 206, Top = 310, Width = 90, DialogResult = DialogResult.OK };
                    Button cancel = new Button { Text = L10n.Get("button.cancel"), Left = 306, Top = 310, Width = 80, DialogResult = DialogResult.Cancel };
                    dialog.Controls.AddRange(new Control[]
                    {
                        new Label { Text = L10n.Get("label.date"), Left = 16, Top = 16, Width = 370 },
                        dateBox,
                        new Label { Text = L10n.Get("label.vehicle"), Left = 16, Top = 62, Width = 370 },
                        carBox,
                        new Label { Text = L10n.Get("label.odometer_start_km"), Left = 16, Top = 106, Width = 180 },
                        startBox,
                        new Label { Text = L10n.Get("label.odometer_end_km"), Left = 206, Top = 106, Width = 180 },
                        endBox,
                        new Label { Text = L10n.Get("label.purpose_alt"), Left = 16, Top = 160, Width = 180 },
                        purposeBox,
                        new Label { Text = L10n.Get("label.driver"), Left = 206, Top = 160, Width = 180 },
                        driverBox,
                        new Label { Text = L10n.Get("label.comment"), Left = 16, Top = 214, Width = 370 },
                        commentBox,
                        ok, cancel
                    });
                    dialog.AcceptButton = ok;
                    dialog.CancelButton = cancel;
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                        return;

                    decimal startKm;
                    decimal endKm;
                    DateTime parsedTripDate;
                    if (!DateTime.TryParseExact(dateBox.Text.Trim(), "yyyy-MM-dd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedTripDate) ||
                        carBox.SelectedItem == null ||
                        !KiloLedgerCodec.TryNumber(startBox.Text, out startKm) || startKm < 0 ||
                        !KiloLedgerCodec.TryNumber(endBox.Text, out endKm) || endKm < startKm)
                    {
                        MessageBox.Show(this,
                            L10n.Get("error.check_trip_date_odometer"),
                            L10n.Get("button.trip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    string[] trip = new string[]
                    {
                        dateBox.Text.Trim(),
                        carBox.SelectedItem.ToString(),
                        startBox.Text.Trim(),
                        endBox.Text.Trim(),
                        purposeBox.SelectedItem != null ? purposeBox.SelectedItem.ToString() : "",
                        driverBox.Text.Trim(),
                        commentBox.Text.Trim()
                    };
                    repository.TripsRows.Add(trip);
                    repository.Save();
                    BindAll();
                    SetStatus((L10n.Get("msg.trip_saved") + " ") +
                        (endKm - startKm).ToString("0.##", CultureInfo.InvariantCulture) + (" " + L10n.Get("unit.km")));
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void OpenQuickFuelEntry(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                List<string> cars = CollectCarNames();
                if (cars.Count == 0)
                {
                    MessageBox.Show(this, L10n.Get("error.no_cars_add_tab"),
                        L10n.Get("button.quick_fuel"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                string preferred = ToSettings.ResolvePreferredCar(repository.Cars, repository.Settings);
                if (String.IsNullOrEmpty(preferred))
                    preferred = cars[0];

                using (Form dialog = DesktopTheme.CreateFixedDialog(L10n.Get("button.quick_fuel"), 420, 340, false, DesktopTheme.DialogBg))
                {
                    Label carLabel = new Label { Text = L10n.Get("label.vehicle"), Left = 16, Top = 16, Width = 370 };
                    ComboBox carBox = new ComboBox
                    {
                        Left = 16, Top = 36, Width = 370, DropDownStyle = ComboBoxStyle.DropDownList
                    };
                    for (int i = 0; i < cars.Count; i++)
                        carBox.Items.Add(cars[i]);
                    int sel = cars.IndexOf(preferred);
                    carBox.SelectedIndex = sel >= 0 ? sel : 0;

                    Label kmLabel = new Label { Text = L10n.Get("label.odometer_km"), Left = 16, Top = 70, Width = 370 };
                    TextBox kmBox = new TextBox { Left = 16, Top = 90, Width = 370 };
                    Label litersLabel = new Label { Text = L10n.Get("label.liters"), Left = 16, Top = 124, Width = 180 };
                    TextBox litersBox = new TextBox { Left = 16, Top = 144, Width = 180 };
                    Label costLabel = new Label { Text = (L10n.Get("label.cost_comma") + " ") + Cur(), Left = 206, Top = 124, Width = 180 };
                    TextBox costBox = new TextBox { Left = 206, Top = 144, Width = 180 };
                    Label priceLabel = new Label
                    {
                        Text = (L10n.Get("label.price_per_l_comma") + " ") + Cur() + (" " + L10n.Get("label.auto_paren")),
                        Left = 16, Top = 178, Width = 370
                    };
                    TextBox priceBox = new TextBox { Left = 16, Top = 198, Width = 370 };
                    CheckBox fullTankBox = new CheckBox
                    {
                        Text = L10n.Get("label.full_tank"),
                        Left = 16, Top = 232, Width = 200,
                        Checked = true,
                        BackColor = dialog.BackColor
                    };

                    Action refreshPrefill = delegate
                    {
                        string car = carBox.SelectedItem != null ? carBox.SelectedItem.ToString() : "";
                        kmBox.Text = LastFuelKmForCar(car);
                        string lastPrice = LastFuelPricePerLiterForCar(car);
                        if (!String.IsNullOrEmpty(lastPrice))
                            priceBox.Text = lastPrice;
                        fullTankBox.Checked = LastFuelFullTankForCar(car);
                    };
                    refreshPrefill();
                    carBox.SelectedIndexChanged += delegate { refreshPrefill(); };

                    bool priceTouched = priceBox.Text.Trim().Length > 0;
                    priceBox.TextChanged += delegate
                    {
                        if (priceBox.Focused)
                            priceTouched = true;
                    };
                    EventHandler recalc = delegate
                    {
                        if (priceTouched && priceBox.Text.Trim().Length > 0)
                            return;
                        decimal litersVal;
                        decimal costVal;
                        if (!KiloLedgerCodec.TryNumber(litersBox.Text, out litersVal) || litersVal <= 0 ||
                            !KiloLedgerCodec.TryNumber(costBox.Text, out costVal) || costVal <= 0)
                            return;
                        string next = (costVal / litersVal).ToString("0.##", CultureInfo.InvariantCulture);
                        if (priceBox.Text != next)
                            priceBox.Text = next;
                    };
                    litersBox.TextChanged += recalc;
                    costBox.TextChanged += recalc;

                    Button ok = new Button
                    {
                        Text = L10n.Get("button.save"), Left = 206, Top = 268, Width = 90,
                        DialogResult = DialogResult.OK
                    };
                    Button cancel = new Button
                    {
                        Text = L10n.Get("button.cancel"), Left = 306, Top = 268, Width = 80,
                        DialogResult = DialogResult.Cancel
                    };
                    dialog.Controls.AddRange(new Control[]
                    {
                        carLabel, carBox, kmLabel, kmBox, litersLabel, litersBox,
                        costLabel, costBox, priceLabel, priceBox, fullTankBox, ok, cancel
                    });
                    dialog.AcceptButton = ok;
                    dialog.CancelButton = cancel;
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                        return;

                    string carName = carBox.SelectedItem != null ? carBox.SelectedItem.ToString() : "";
                    string km = kmBox.Text.Trim();
                    string liters = litersBox.Text.Trim();
                    string cost = costBox.Text.Trim();
                    string price = priceBox.Text.Trim();
                    if (carName.Length == 0 || km.Length == 0 || liters.Length == 0 || cost.Length == 0)
                    {
                        MessageBox.Show(this, L10n.Get("error.fill_car_km_liters_cost"),
                            L10n.Get("button.quick_fuel"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    decimal kmN;
                    decimal litersN;
                    decimal costN;
                    decimal priceN;
                    if (!KiloLedgerCodec.TryNumber(km, out kmN) || kmN < 0 ||
                        !KiloLedgerCodec.TryNumber(liters, out litersN) || litersN <= 0 ||
                        !KiloLedgerCodec.TryNumber(cost, out costN) || costN <= 0 ||
                        (price.Length > 0 &&
                            (!KiloLedgerCodec.TryNumber(price, out priceN) || priceN <= 0)))
                    {
                        MessageBox.Show(this,
                            L10n.Get("error.check_fuel_values"),
                            L10n.Get("button.quick_fuel"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (price.Length == 0 &&
                        KiloLedgerCodec.TryNumber(liters, out litersN) && litersN > 0 &&
                        KiloLedgerCodec.TryNumber(cost, out costN) && costN > 0)
                        price = (costN / litersN).ToString("0.##", CultureInfo.InvariantCulture);

                    decimal newKm;
                    if (KiloLedgerCodec.TryNumber(km, out newKm))
                    {
                        decimal prevKm;
                        decimal nextKm;
                        FindMileageNeighborsFromGrids(carName, DateTime.Today, null, -1, true,
                            out prevKm, out nextKm);
                        string warning = FormatMileageWarning(newKm, prevKm, nextKm);
                        if (warning != null &&
                            MessageBox.Show(this, warning, L10n.Get("label.odometer"), MessageBoxButtons.YesNo,
                                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                            return;
                    }

                    string date = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    object[] values = new object[]
                    {
                        date, carName, km, liters, cost, price, "",
                        fullTankBox.Checked, "", ""
                    };
                    int index = fuelGrid.Rows.Add(values);
                    fuelGrid.ClearSelection();
                    if (index >= 0 && index < fuelGrid.Rows.Count)
                        fuelGrid.Rows[index].Selected = true;
                    if (tabs.TabPages.Count > 1)
                        tabs.SelectedIndex = 1;
                    MarkDirty();

                    PullAll();
                    repository.Save();
                    dirty = false;
                    BindAll();
                    SetStatus((L10n.Get("msg.quick_fuel_saved") + " ") + carName + ", " + liters + (" " + L10n.Get("unit.liters_dot_end")));
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private Control BuildSettingsPage()
        {
            Panel host = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = DesktopTheme.SurfaceBg,
                Padding = new Padding(4, 2, 12, 12)
            };

            TableLayoutPanel stack = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 6,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int r = 0; r < 6; r++)
                stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            FlowLayoutPanel maintBody = CreateSettingsFlowBody();
            ToIntervals defaults = new ToIntervals();
            oilIntervalBox.Width = 76;
            oilIntervalBox.Text = defaults.OilInterval.ToString(CultureInfo.InvariantCulture);
            oilWarnBox.Width = 64;
            oilWarnBox.Text = defaults.OilWarn.ToString(CultureInfo.InvariantCulture);
            beltIntervalBox.Width = 76;
            beltIntervalBox.Text = defaults.BeltInterval.ToString(CultureInfo.InvariantCulture);
            beltWarnBox.Width = 64;
            beltWarnBox.Text = defaults.BeltWarn.ToString(CultureInfo.InvariantCulture);
            maintBody.Controls.Add(MakeSettingsLabel("label.oil_interval"));
            maintBody.Controls.Add(oilIntervalBox);
            maintBody.Controls.Add(MakeSettingsLabel("label.warning"));
            maintBody.Controls.Add(oilWarnBox);
            maintBody.Controls.Add(MakeSettingsLabel("label.belt_interval"));
            maintBody.Controls.Add(beltIntervalBox);
            maintBody.Controls.Add(MakeSettingsLabel("label.warning"));
            maintBody.Controls.Add(beltWarnBox);
            maintBody.Controls.Add(MakeSettingsButton("button.save_intervals", SaveToIntervals));
            stack.Controls.Add(MakeSettingsCard("settings.card_maintenance", maintBody), 0, 0);

            FlowLayoutPanel financeBody = CreateSettingsFlowBody();
            currencyBox.Width = 66;
            currencyBox.Text = "BYN";
            budgetBox.Width = 76;
            budgetBox.Text = "0";
            budgetWarnBox.Width = 46;
            budgetWarnBox.Text = "80";
            financeBody.Controls.Add(MakeSettingsLabel("label.currency"));
            financeBody.Controls.Add(currencyBox);
            financeBody.Controls.Add(MakeSettingsButton("button.save_currency", SaveCurrency));
            financeBody.Controls.Add(MakeSettingsLabel("label.budget_month"));
            financeBody.Controls.Add(budgetBox);
            financeBody.Controls.Add(MakeSettingsLabel("label.warn_pct_compact"));
            financeBody.Controls.Add(budgetWarnBox);
            financeBody.Controls.Add(MakeSettingsButton("button.save_budget", SaveBudget));
            stack.Controls.Add(MakeSettingsCard("settings.card_currency_budget", financeBody), 0, 1);

            FlowLayoutPanel remindBody = CreateSettingsFlowBody();
            backupRemindBox.Width = 52;
            backupRemindBox.Text = "7";
            reminderWarnBox.Width = 52;
            reminderWarnBox.Text = "14";
            remindBody.Controls.Add(MakeSettingsLabel("label.backup_remind"));
            remindBody.Controls.Add(backupRemindBox);
            remindBody.Controls.Add(MakeSettingsButton("button.save_backup_remind", SaveBackupRemind));
            remindBody.Controls.Add(MakeSettingsLabel("label.reminder_days"));
            remindBody.Controls.Add(reminderWarnBox);
            remindBody.Controls.Add(MakeSettingsButton("button.save_reminder_days", SaveReminderWarnDays));
            stack.Controls.Add(MakeSettingsCard("settings.card_reminders", remindBody), 0, 2);

            FlowLayoutPanel generalBody = CreateSettingsFlowBody();
            defaultCarBox.Width = 170;
            RefreshDefaultCarBox();
            languageBox.Width = 110;
            languageBox.DropDownStyle = ComboBoxStyle.DropDownList;
            languageBox.Items.Clear();
            foreach (var lang in L10n.GetAvailableLanguages())
                languageBox.Items.Add(lang);
            languageBox.Text = LocalizationManager.Instance.CurrentLanguage;
            generalBody.Controls.Add(MakeSettingsLabel("label.default_car"));
            generalBody.Controls.Add(defaultCarBox);
            generalBody.Controls.Add(MakeSettingsButton("button.save_car", SaveDefaultCar));
            generalBody.Controls.Add(MakeSettingsLabel("dialog.language"));
            generalBody.Controls.Add(languageBox);
            generalBody.Controls.Add(MakeSettingsButton("button.save_language", SaveLanguage));
            stack.Controls.Add(MakeSettingsCard("settings.card_general", generalBody), 0, 3);

            FlowLayoutPanel syncBody = CreateSettingsFlowBody();
            syncBody.Controls.Add(MakeSettingsButton("button.open_folder", OpenFolder));
            syncBody.Controls.Add(MakeSettingsButton("button.open_zip", OpenZip));
            syncBody.Controls.Add(MakeSettingsButton("button.google_wizard", OpenGoogleSyncWizard));
            syncBody.Controls.Add(MakeSettingsButton("button.google_settings", ConfigureGoogleSync));
            stack.Controls.Add(MakeSettingsCard("title.google_sync_hub", syncBody), 0, 4);

            FlowLayoutPanel aboutBody = CreateSettingsFlowBody();
            aboutBody.Controls.Add(MakeSettingsButton("title.about", ShowAboutDialog));
            aboutBody.Controls.Add(MakeSettingsButton("button.support_project", delegate { OpenExternalUrl("https://github.com/Dolfst/KiloLedger#support"); }));
            aboutBody.Controls.Add(MakeSettingsButton("button.support_boosty", delegate { OpenExternalUrl(BoostySupportUrl); }));
            stack.Controls.Add(MakeSettingsCard("title.about", aboutBody), 0, 5);

            host.Controls.Add(stack);
            return host;
        }

        private void OpenExternalUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, url + "\r\n\r\n" + ex.Message, L10n.Get("title.about"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void ShowAboutDialog(object sender, EventArgs e)
        {
            using (Form dlg = DesktopTheme.CreateFixedDialog(L10n.Get("title.about"), 520, 460))
            {
                if (Icon != null)
                    dlg.Icon = Icon;

                Panel banner = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 68,
                    BackColor = DesktopTheme.Navy,
                    Padding = new Padding(16, 12, 16, 10)
                };
                PictureBox logo = new PictureBox
                {
                    Width = 40,
                    Height = 40,
                    Left = 16,
                    Top = 14,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    BackColor = Color.Transparent
                };
                try
                {
                    if (Icon != null)
                    {
                        using (Icon small = new Icon(Icon, new Size(40, 40)))
                            logo.Image = small.ToBitmap();
                    }
                }
                catch { }
                Label titleLbl = new Label
                {
                    Text = "KiloLedger  v" + ResolveVersion(),
                    Font = DesktopTheme.BrandTitleFont,
                    ForeColor = Color.White,
                    Left = 68,
                    Top = 12,
                    Width = 420,
                    Height = 26
                };
                Label platLbl = new Label
                {
                    Text = L10n.Get("about.platforms_line"),
                    Font = DesktopTheme.SmallFont,
                    ForeColor = Color.FromArgb(180, 195, 214),
                    Left = 68,
                    Top = 38,
                    Width = 420,
                    Height = 20
                };
                banner.Controls.Add(titleLbl);
                banner.Controls.Add(platLbl);
                if (logo.Image != null)
                    banner.Controls.Add(logo);

                Panel body = new Panel
                {
                    Dock = DockStyle.Fill,
                    Padding = new Padding(18, 14, 18, 12),
                    BackColor = Color.White
                };

                Label taglineLbl = new Label
                {
                    Text = L10n.Get("about.tagline"),
                    Font = DesktopTheme.NavBoldFont,
                    ForeColor = DesktopTheme.Navy,
                    Left = 18,
                    Top = 14,
                    Width = 465,
                    Height = 36
                };

                Label siteLabel = new Label
                {
                    Text = L10n.Get("about.website_label"),
                    ForeColor = DesktopTheme.MutedText,
                    Left = 18,
                    Top = 58,
                    Width = 465,
                    Height = 20
                };

                LinkLabel repoLink = new LinkLabel
                {
                    Text = "https://github.com/Dolfst/KiloLedger",
                    LinkColor = DesktopTheme.AccentRed,
                    Left = 18,
                    Top = 80,
                    Width = 465,
                    Height = 22
                };
                repoLink.LinkClicked += delegate { OpenExternalUrl("https://github.com/Dolfst/KiloLedger"); };

                Label supportLbl = new Label
                {
                    Text = L10n.Get("about.support_hint"),
                    ForeColor = DesktopTheme.MutedText,
                    Left = 18,
                    Top = 114,
                    Width = 465,
                    Height = 48
                };

                LinkLabel supportLink = new LinkLabel
                {
                    Text = "https://github.com/Dolfst/KiloLedger#support",
                    LinkColor = DesktopTheme.Navy,
                    Left = 18,
                    Top = 166,
                    Width = 465,
                    Height = 22
                };
                supportLink.LinkClicked += delegate { OpenExternalUrl("https://github.com/Dolfst/KiloLedger#support"); };

                LinkLabel boostyLink = new LinkLabel
                {
                    Text = BoostySupportUrl,
                    LinkColor = DesktopTheme.AccentRed,
                    Left = 18,
                    Top = 196,
                    Width = 465,
                    Height = 22
                };
                boostyLink.LinkClicked += delegate { OpenExternalUrl(BoostySupportUrl); };

                Button supportBtn = DesktopTheme.MakeAccentButton("button.support_boosty", delegate
                {
                    OpenExternalUrl(BoostySupportUrl);
                });
                supportBtn.AutoSize = false;
                supportBtn.Width = 220;
                supportBtn.Height = 34;
                supportBtn.Left = 18;
                supportBtn.Top = 230;

                Button closeBtn = DesktopTheme.MakeButton("button.close", delegate { dlg.Close(); });
                closeBtn.AutoSize = false;
                closeBtn.Width = 110;
                closeBtn.Height = 34;
                closeBtn.Left = 374;
                closeBtn.Top = 230;

                body.Controls.AddRange(new Control[]
                {
                    taglineLbl, siteLabel, repoLink, supportLbl, supportLink, boostyLink, supportBtn, closeBtn
                });

                dlg.Controls.Add(body);
                dlg.Controls.Add(banner);
                dlg.AcceptButton = closeBtn;
                dlg.CancelButton = closeBtn;
                dlg.ShowDialog(this);
            }
        }

        private void SaveToIntervals(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                ToIntervals values = new ToIntervals();
                decimal oilInterval, oilWarn, beltInterval, beltWarn;
                if (!KiloLedgerCodec.TryNumber(oilIntervalBox.Text, out oilInterval) || oilInterval <= 0 ||
                    !KiloLedgerCodec.TryNumber(oilWarnBox.Text, out oilWarn) || oilWarn <= 0 ||
                    !KiloLedgerCodec.TryNumber(beltIntervalBox.Text, out beltInterval) || beltInterval <= 0 ||
                    !KiloLedgerCodec.TryNumber(beltWarnBox.Text, out beltWarn) || beltWarn <= 0)
                    throw new InvalidOperationException(L10n.Get("error.enter_positive_intervals"));
                values.OilInterval = oilInterval;
                values.OilWarn = oilWarn;
                values.BeltInterval = beltInterval;
                values.BeltWarn = beltWarn;
                repository.Settings = ToSettings.ApplyIntervals(repository.Settings, values);
                PullAll();
                repository.Save();
                dirty = false;
                SetStatus(L10n.Get("msg.intervals_saved"));
                RefreshSummaryText();
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void SaveCurrency(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                repository.Settings = ToSettings.SetCurrency(repository.Settings, currencyBox.Text);
                PullAll();
                repository.Save();
                dirty = false;
                currencyBox.Text = Cur();
                SetupFuelGrid();
                SetupRepairsGrid();
                SetupExpensesGrid();
                SetStatus((L10n.Get("msg.currency_colon") + " ") + Cur() + (" " + L10n.Get("msg.amounts_not_recalculated")));
                RefreshSummaryText();
                BindAll();
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void SaveBudget(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                decimal monthLimit, warnPct;
                if (!KiloLedgerCodec.TryNumber(budgetBox.Text, out monthLimit) || monthLimit < 0)
                    throw new InvalidOperationException(L10n.Get("error.budget_invalid"));
                if (!KiloLedgerCodec.TryNumber(budgetWarnBox.Text, out warnPct) || warnPct <= 0 || warnPct > 100)
                    throw new InvalidOperationException(L10n.Get("error.warn_pct_range"));
                repository.Settings = ToSettings.SetBudget(repository.Settings, monthLimit, warnPct);
                PullAll();
                repository.Save();
                dirty = false;
                budgetBox.Text = ToSettings.GetBudgetMonth(repository.Settings)
                    .ToString(CultureInfo.InvariantCulture);
                budgetWarnBox.Text = ToSettings.GetBudgetWarnPct(repository.Settings)
                    .ToString(CultureInfo.InvariantCulture);
                if (monthLimit <= 0)
                    SetStatus(L10n.Get("msg.budget_disabled"));
                else
                    SetStatus((L10n.Get("summary.monthly_budget_colon") + " ") + Money(monthLimit) + " " + Cur() +
                        (L10n.Get("summary.warn_from") + " ") + Money(warnPct) + "%.");
                RefreshSummaryText();
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void SaveBackupRemind(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                decimal days;
                if (!KiloLedgerCodec.TryNumber(backupRemindBox.Text, out days) || days < 0 || days > 3650 ||
                    days != Decimal.Truncate(days))
                    throw new InvalidOperationException(L10n.Get("error.reminder_interval_int"));
                repository.Settings = ToSettings.SetBackupRemindDays(repository.Settings, (int)days);
                PullAll();
                repository.Save();
                dirty = false;
                backupRemindBox.Text = ToSettings.GetBackupRemindDays(repository.Settings)
                    .ToString(CultureInfo.InvariantCulture);
                if (days <= 0)
                    SetStatus(L10n.Get("msg.backup_reminder_off"));
                else
                    SetStatus((L10n.Get("msg.backup_remind_every") + " ") + ((int)days) + (" " + L10n.Get("reminder.days_no_backup")));
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void SaveReminderWarnDays(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                decimal days;
                if (!KiloLedgerCodec.TryNumber(reminderWarnBox.Text, out days) || days < 0 || days > 3650 ||
                    days != Decimal.Truncate(days))
                    throw new InvalidOperationException(L10n.Get("error.reminder_term_int"));
                repository.Settings = ToSettings.SetReminderWarnDays(repository.Settings, (int)days);
                PullAll();
                repository.Save();
                dirty = false;
                reminderWarnBox.Text = ToSettings.GetReminderWarnDays(repository.Settings)
                    .ToString(CultureInfo.InvariantCulture);
                SetStatus((L10n.Get("label.warn_before") + " ") + ((int)days) + (" " + L10n.Get("msg.days_before_reminder_saved")));
                RefreshSummaryText();
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void MaybeShowBackupReminder()
        {
            try
            {
                if (String.IsNullOrEmpty(repository.DirectoryPath))
                    return;
                if (!ToSettings.ShouldShowBackupReminder(repository.Settings))
                    return;
                repository.Settings = ToSettings.MarkBackupNagShown(repository.Settings);
                try { repository.Save(); }
                catch { dirty = true; }
                int days = ToSettings.DaysSinceLastBackup(repository.Settings);
                string age = days < 0 ? L10n.Get("summary.no_backup_yet") : ((L10n.Get("forecast.elapsed") + " ") + days + (" " + L10n.Get("unit.days_short")));
                MessageBox.Show(this,
                    L10n.Get("reminder.backup_overdue_open") + age + ").\r\n" +
                    L10n.Get("hint.recommend_export_all_zip"),
                    L10n.Get("title.backup"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch
            {
                // Напоминание не должно блокировать открытие папки.
            }
        }

        private int PickItemIndexDialog(string title, string actionButtonText, List<string> displayItems)
        {
            using (Form dialog = DesktopTheme.CreateFixedDialog(title, 520, 140, true))
            {
                ComboBox pick = new ComboBox
                {
                    Left = 12,
                    Top = 16,
                    Width = 490,
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                for (int i = 0; i < displayItems.Count; i++)
                    pick.Items.Add(displayItems[i]);
                if (pick.Items.Count > 0)
                    pick.SelectedIndex = 0;
                Button ok = new Button { Text = actionButtonText, DialogResult = DialogResult.OK, Left = 320, Top = 70, Width = 90 };
                Button cancel = new Button { Text = L10n.Get("button.cancel"), DialogResult = DialogResult.Cancel, Left = 420, Top = 70, Width = 80 };
                dialog.Controls.AddRange(new Control[] { pick, ok, cancel });
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                return dialog.ShowDialog(this) == DialogResult.OK ? pick.SelectedIndex : -1;
            }
        }

        private void AddDateReminder(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                PullAll();
                string car = ToSettings.ResolvePreferredCar(repository.Cars, repository.Settings);
                using (Form dialog = DesktopTheme.CreateFixedDialog(L10n.Get("title.new_reminder"), 420, 200, true))
                {
                    Label dateLabel = new Label { Text = L10n.Get("label.date_fmt_upper"), Left = 12, Top = 14, Width = 160 };
                    TextBox dateBox = new TextBox
                    {
                        Left = 180, Top = 12, Width = 220,
                        Text = DateTime.Today.AddDays(30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    };
                    Label carLabel = new Label { Text = L10n.Get("label.vehicle"), Left = 12, Top = 44, Width = 160 };
                    TextBox carBox = new TextBox { Left = 180, Top = 42, Width = 220, Text = car };
                    Label titleLabel = new Label { Text = L10n.Get("label.name"), Left = 12, Top = 74, Width = 160 };
                    TextBox titleBox = new TextBox { Left = 180, Top = 72, Width = 220 };
                    Label typeLabel = new Label { Text = L10n.Get("label.type"), Left = 12, Top = 104, Width = 160 };
                    ComboBox typeBox = new ComboBox
                    {
                        Left = 180, Top = 102, Width = 220, DropDownStyle = ComboBoxStyle.DropDownList
                    };
                    typeBox.Items.AddRange(new object[] { L10n.Get("reminder.insurance"), L10n.Get("reminder.inspection"), L10n.Get("reminder.custom") });
                    typeBox.SelectedIndex = 0;
                    Button ok = new Button { Text = L10n.Get("button.save"), DialogResult = DialogResult.OK, Left = 220, Top = 150, Width = 90 };
                    Button cancel = new Button { Text = L10n.Get("button.cancel"), DialogResult = DialogResult.Cancel, Left = 320, Top = 150, Width = 80 };
                    dialog.Controls.AddRange(new Control[]
                    {
                        dateLabel, dateBox, carLabel, carBox, titleLabel, titleBox, typeLabel, typeBox, ok, cancel
                    });
                    dialog.AcceptButton = ok;
                    dialog.CancelButton = cancel;
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                        return;
                    DateReminder item = new DateReminder
                    {
                        Date = (dateBox.Text ?? "").Trim(),
                        Car = (carBox.Text ?? "").Trim(),
                        Title = (titleBox.Text ?? "").Trim(),
                        Type = DateReminders.NormalizeType(Convert.ToString(typeBox.SelectedItem))
                    };
                    if (repository.RemindersRows == null)
                        repository.RemindersRows = new List<string[]>();
                    DateReminders.Upsert(repository.RemindersRows, repository.Deleted, item);
                    repository.Save();
                    dirty = false;
                    SetStatus(L10n.Get("msg.reminder_saved"));
                    RefreshSummaryText();
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void DeleteDateReminder(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                PullAll();
                List<DateReminder> list = DateReminders.FromRows(repository.RemindersRows);
                if (list.Count == 0)
                {
                    MessageBox.Show(this, L10n.Get("msg.no_reminders"), L10n.Get("label.reminders"),
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                List<string> labels = new List<string>(list.Count);
                for (int i = 0; i < list.Count; i++)
                    labels.Add(DateReminders.FormatLine(list[i], DateTime.Today));
                int index = PickItemIndexDialog(L10n.Get("button.delete_reminder"), L10n.Get("button.delete"), labels);
                if (index < 0)
                    return;
                DateReminder item = list[index];
                DateReminders.DeleteById(repository.RemindersRows, repository.Deleted, item.Id);
                repository.Save();
                dirty = false;
                SetStatus(L10n.Get("msg.reminder_deleted"));
                RefreshSummaryText();
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private string ResolveSummaryCar()
        {
            return ToSettings.ResolvePreferredCar(repository.Cars, repository.Settings);
        }

        private bool EditCarNoteDialog(string title, CarNote item)
        {
            using (Form dialog = DesktopTheme.CreateFixedDialog(title, 460, 220, true))
            {
                Label dateLabel = new Label { Text = L10n.Get("label.date_fmt_upper"), Left = 12, Top = 14, Width = 160 };
                TextBox dateBox = new TextBox { Left = 180, Top = 12, Width = 260, Text = item.Date ?? "" };
                Label carLabel = new Label { Text = L10n.Get("label.vehicle"), Left = 12, Top = 44, Width = 160 };
                TextBox carBox = new TextBox { Left = 180, Top = 42, Width = 260, Text = item.Car ?? "" };
                Label textLabel = new Label { Text = L10n.Get("label.text"), Left = 12, Top = 74, Width = 160 };
                TextBox textBox = new TextBox
                {
                    Left = 180,
                    Top = 72,
                    Width = 260,
                    Height = 80,
                    Multiline = true,
                    ScrollBars = ScrollBars.Vertical,
                    Text = item.Text ?? ""
                };
                Button ok = new Button { Text = L10n.Get("button.save"), DialogResult = DialogResult.OK, Left = 260, Top = 170, Width = 90 };
                Button cancel = new Button { Text = L10n.Get("button.cancel"), DialogResult = DialogResult.Cancel, Left = 360, Top = 170, Width = 80 };
                dialog.Controls.AddRange(new Control[]
                {
                    dateLabel, dateBox, carLabel, carBox, textLabel, textBox, ok, cancel
                });
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return false;
                item.Date = (dateBox.Text ?? "").Trim();
                item.Car = (carBox.Text ?? "").Trim();
                item.Text = (textBox.Text ?? "").Trim();
                return true;
            }
        }

        private void AddCarNote(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                PullAll();
                CarNote item = new CarNote
                {
                    Date = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Car = ResolveSummaryCar(),
                    Text = ""
                };
                if (!EditCarNoteDialog(L10n.Get("title.new_note"), item))
                    return;
                if (repository.NotesRows == null)
                    repository.NotesRows = new List<string[]>();
                CarNotes.Upsert(repository.NotesRows, repository.Deleted, item);
                repository.Save();
                dirty = false;
                SetStatus(L10n.Get("msg.note_saved"));
                RefreshSummaryText();
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void EditCarNote(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                PullAll();
                string car = ResolveSummaryCar();
                List<CarNote> list = CarNotes.ListForCar(repository.NotesRows, car);
                if (list.Count == 0)
                {
                    MessageBox.Show(this, L10n.Get("msg.no_notes_for_car"), L10n.Get("label.notes"),
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                List<string> labels = new List<string>(list.Count);
                for (int i = 0; i < list.Count; i++)
                    labels.Add(CarNotes.FormatLine(list[i]));
                int index = PickItemIndexDialog(L10n.Get("button.edit_note"), L10n.Get("button.edit"), labels);
                if (index < 0)
                    return;
                CarNote item = list[index];
                if (!EditCarNoteDialog(L10n.Get("button.edit_note"), item))
                    return;
                if (repository.NotesRows == null)
                    repository.NotesRows = new List<string[]>();
                CarNotes.Upsert(repository.NotesRows, repository.Deleted, item);
                repository.Save();
                dirty = false;
                SetStatus(L10n.Get("msg.note_saved"));
                RefreshSummaryText();
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void DeleteCarNote(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                PullAll();
                string car = ResolveSummaryCar();
                List<CarNote> list = CarNotes.ListForCar(repository.NotesRows, car);
                if (list.Count == 0)
                {
                    MessageBox.Show(this, L10n.Get("msg.no_notes_for_car"), L10n.Get("label.notes"),
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                List<string> labels = new List<string>(list.Count);
                for (int i = 0; i < list.Count; i++)
                    labels.Add(CarNotes.FormatLine(list[i]));
                int index = PickItemIndexDialog(L10n.Get("button.delete_note"), L10n.Get("button.delete"), labels);
                if (index < 0)
                    return;
                CarNote item = list[index];
                CarNotes.DeleteById(repository.NotesRows, repository.Deleted, item.Id);
                repository.Save();
                dirty = false;
                SetStatus(L10n.Get("msg.note_deleted"));
                RefreshSummaryText();
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void SaveDefaultCar(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                string name = "";
                if (defaultCarBox.SelectedIndex > 0)
                    name = Convert.ToString(defaultCarBox.SelectedItem) ?? "";
                repository.Settings = ToSettings.SetDefaultCar(repository.Settings, name);
                MarkDirty();
                repository.Save();
                dirty = false;
                SetStatus(name.Length == 0
                    ? L10n.Get("msg.default_car_cleared")
                    : (L10n.Get("msg.default_car_set") + " ") + name);
                RefreshSummaryText();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, L10n.Get("label.default_car_full"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenImportWizard(object sender, EventArgs e)
        {
            try
            {
                using (ImportWizardForm wizard = new ImportWizardForm(repository, EnsurePathForImport))
                {
                    if (wizard.ShowDialog(this) != DialogResult.OK)
                        return;
                    pathBox.Text = repository.DirectoryPath ?? "";
                    BindAll();
                    dirty = false;
                    string safety = wizard.SafetyPath;
                    SetStatus(L10n.Get("msg.import_complete") +
                        (safety != null ? " " + L10n.Get("backup.safety_copy_colon") + " " + safety : ""));
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void ExportCsvTemplates(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = L10n.Get("prompt.where_save_csv_templates_long");
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    string folder = Path.Combine(dialog.SelectedPath, "KiloLedger-csv-templates");
                    Exchange.CsvExchange.ExportTemplates(folder);
                    SetStatus((L10n.Get("label.csv_templates_colon") + " ") + folder);
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
        }

        private string ActiveTemplateType()
        {
            if (tabs.SelectedTab == null)
                return null;
            string title = tabs.SelectedTab.Text ?? "";
            if (title.StartsWith(L10n.Get("tab.fuel")))
                return RecordTemplates.TypeFuel;
            if (title.StartsWith(L10n.Get("tab.repairs")))
                return RecordTemplates.TypeRepair;
            if (title.StartsWith(L10n.Get("tab.expenses")))
                return RecordTemplates.TypeExpense;
            return null;
        }

        private DataGridView ActiveEntityGrid()
        {
            string type = ActiveTemplateType();
            if (type == RecordTemplates.TypeFuel) return fuelGrid;
            if (type == RecordTemplates.TypeRepair) return repairsGrid;
            if (type == RecordTemplates.TypeExpense) return expensesGrid;
            return null;
        }

        private void ApplyTemplateToActiveGrid(object sender, EventArgs e)
        {
            try
            {
                string type = ActiveTemplateType();
                DataGridView grid = ActiveEntityGrid();
                if (type == null || grid == null)
                {
                    MessageBox.Show(this,
                        L10n.Get("error.open_tab_fuel_repairs_expenses"),
                        L10n.Get("button.apply_template"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (repository.TemplatesRows == null)
                    repository.TemplatesRows = new List<string[]>();
                List<RecordTemplate> list = RecordTemplates.ListByType(repository.TemplatesRows, type);
                if (list.Count == 0)
                {
                    MessageBox.Show(this, L10n.Get("msg.no_templates_of_type"),
                        L10n.Get("button.apply_template"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                string[] names = new string[list.Count];
                for (int i = 0; i < list.Count; i++)
                    names[i] = list[i].Name;
                string chosen = PickFromList(L10n.Get("button.apply_template"), names);
                if (chosen == null)
                    return;
                RecordTemplate tpl = null;
                for (int i = 0; i < list.Count; i++)
                    if (String.Equals(list[i].Name, chosen, StringComparison.OrdinalIgnoreCase))
                        tpl = list[i];
                if (tpl == null)
                    return;
                string date = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                string car = ToSettings.ResolvePreferredCar(repository.Cars, repository.Settings);
                string[] entity = RecordTemplates.BuildEntityRow(tpl, date, car);
                int cols = type == RecordTemplates.TypeFuel ? 9
                    : type == RecordTemplates.TypeRepair ? 9 : 6;
                object[] values = new object[cols];
                for (int c = 0; c < cols; c++)
                    values[c] = c < entity.Length ? entity[c] : "";
                if (type == RecordTemplates.TypeFuel && cols > 7 &&
                    (values[7] == null || Convert.ToString(values[7]).Length == 0))
                    values[7] = true;
                int index = grid.Rows.Add(values);
                grid.ClearSelection();
                if (index >= 0 && index < grid.Rows.Count)
                    grid.Rows[index].Selected = true;
                MarkDirty();
                SetStatus(L10n.Get("msg.row_from_template_open") + chosen + L10n.Get("msg.added_save_dat_suffix"));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, L10n.Get("button.apply_template"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SaveActiveRowAsTemplate(object sender, EventArgs e)
        {
            try
            {
                string type = ActiveTemplateType();
                DataGridView grid = ActiveEntityGrid();
                if (type == null || grid == null)
                {
                    MessageBox.Show(this,
                        L10n.Get("error.open_tab_select_row"),
                        L10n.Get("label.template"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (grid.CurrentRow == null || grid.CurrentRow.IsNewRow)
                {
                    MessageBox.Show(this, L10n.Get("error.select_filled_row"),
                        L10n.Get("label.template"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                DataGridViewRow row = grid.CurrentRow;
                int cols = type == RecordTemplates.TypeFuel ? 9
                    : type == RecordTemplates.TypeRepair ? 9 : 6;
                string[] entity = new string[cols];
                for (int c = 0; c < cols; c++)
                {
                    object val = c < row.Cells.Count ? row.Cells[c].Value : null;
                    if (type == RecordTemplates.TypeFuel && c == 7)
                    {
                        bool full = true;
                        if (val is bool)
                            full = (bool)val;
                        else
                        {
                            string raw = Convert.ToString(val) ?? "";
                            full = raw != "0" && !String.Equals(raw, "false", StringComparison.OrdinalIgnoreCase);
                        }
                        entity[c] = full ? "1" : "0";
                    }
                    else
                        entity[c] = Convert.ToString(val) ?? "";
                }
                string name = PromptText(L10n.Get("button.save_template"), L10n.Get("label.template_name_colon"),
                    RecordTemplates.TypeLabelRu(type));
                if (name == null)
                    return;
                RecordTemplate item = new RecordTemplate
                {
                    Type = type,
                    Name = name,
                    Payload = RecordTemplates.PayloadFromEntity(type, entity)
                };
                if (repository.TemplatesRows == null)
                    repository.TemplatesRows = new List<string[]>();
                repository.TemplatesRows = RecordTemplates.Upsert(repository.TemplatesRows, item);
                MarkDirty();
                repository.Save();
                dirty = false;
                SetStatus((L10n.Get("msg.template_saved_colon") + " ") + name);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, L10n.Get("label.template"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SummaryTabSelected(object sender, EventArgs e)
        {
            if (tabs.SelectedTab != summaryTab || refreshingSummary)
                return;
            try
            {
                refreshingSummary = true;
                if (!String.IsNullOrEmpty(repository.DirectoryPath) ||
                    carsGrid.Rows.Count > 1 || fuelGrid.Rows.Count > 1)
                    PullAll();
                RefreshSummaryText();
            }
            catch (Exception ex)
            {
                summaryBox.Text = (L10n.Get("error.refresh_summary_failed") + " ") + ex.Message;
            }
            finally
            {
                refreshingSummary = false;
            }
        }

        private void RefreshSummaryText()
        {
            if (repository.Cars.Count == 0 && repository.Fuel.Count == 0 &&
                repository.Repairs.Count == 0 && repository.Utilities.Count == 0 &&
                repository.Expenses.Count == 0)
            {
                summaryBox.Text = L10n.Get("message.select_folder");
                chartShowsCostPerKm = false;
                summaryChart.SetData(new List<string>(), new List<decimal[]>());
                return;
            }
            string car = ToSettings.ResolvePreferredCar(repository.Cars, repository.Settings);
            summaryBox.Text = BuildSummary(car);
            RefreshSummaryChart();
        }

        private void RefreshSummaryChart()
        {
            if (chartShowsCostPerKm)
            {
                List<string> cars = CollectCarNames();
                List<CarCompare.Stats> stats = CarCompare.Build(
                    cars, repository.Fuel, repository.Repairs, repository.Expenses);
                List<string> labels = new List<string>();
                List<decimal> values = new List<decimal>();
                for (int i = 0; i < stats.Count; i++)
                {
                    decimal cpk = CarCompare.CostPerKm(stats[i]);
                    if (cpk <= 0)
                        continue;
                    labels.Add(stats[i].Name);
                    values.Add(cpk);
                }
                summaryChart.SetCompareData(labels, values, Cur() + L10n.Get("unit.per_km"));
                return;
            }

            Dictionary<string, decimal[]> monthlyTotals = new Dictionary<string, decimal[]>();
            for (int i = 0; i < repository.Fuel.Count; i++)
            {
                if (repository.Fuel[i].Length < 5)
                    continue;
                AddMonthlyAmount(monthlyTotals, repository.Fuel[i][0], 0, NumberOrZero(repository.Fuel[i][4]));
            }
            for (int i = 0; i < repository.Repairs.Count; i++)
            {
                if (repository.Repairs[i].Length < 8)
                    continue;
                AddMonthlyAmount(monthlyTotals, repository.Repairs[i][0], 1, NumberOrZero(repository.Repairs[i][7]));
            }
            for (int i = 0; i < repository.Expenses.Count; i++)
            {
                if (repository.Expenses[i].Length < 5)
                    continue;
                AddMonthlyAmount(monthlyTotals, repository.Expenses[i][0], 3, NumberOrZero(repository.Expenses[i][4]));
            }
            for (int i = 0; i < repository.Utilities.Count; i++)
                AddMonthlyAmount(monthlyTotals, repository.Utilities[i][0], 2, UtilityTotal(repository.Utilities[i]));

            List<string> months = new List<string>();
            List<decimal[]> totals = new List<decimal[]>();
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
            summaryChart.SetData(months, totals);
        }

        private void ToggleCostPerKmChart(object sender, EventArgs e)
        {
            chartShowsCostPerKm = !chartShowsCostPerKm;
            RefreshSummaryChart();
            SetStatus(chartShowsCostPerKm
                ? L10n.Get("chart.caption_cost_per_km")
                : L10n.Get("chart.caption_monthly"));
        }

        private void SaveSummaryText(object sender, EventArgs e)
        {
            try
            {
                if (!String.IsNullOrEmpty(repository.DirectoryPath) ||
                    carsGrid.Rows.Count > 1 || fuelGrid.Rows.Count > 1)
                    PullAll();
                RefreshSummaryText();
            }
            catch (Exception ex)
            {
                ShowError(ex);
                return;
            }
            string text = summaryBox.Text ?? "";
            if (text.Length == 0 || text.IndexOf("Откройте папку", StringComparison.Ordinal) >= 0)
            {
                MessageBox.Show(this, L10n.Get("error.open_folder_first"), L10n.Get("tab.summary"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = L10n.Get("filter.txt_files");
                dialog.FileName = "Summary_" +
                    DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".txt";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    File.WriteAllText(dialog.FileName, text, Encoding.UTF8);
                    SetStatus((L10n.Get("msg.summary_saved_colon") + " ") + dialog.FileName);
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
        }

        private void ShowCarTimeline(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                PullAll();
                string car = repository.Cars.Count > 0
                    ? (RecordIds.StripId(repository.Cars[0])[0] ?? "")
                    : "";
                if (car.Length == 0)
                    throw new InvalidOperationException(L10n.Get("error.no_car_for_timeline"));
                CarPassport passport = FindPassport(car);
                string text = CarTimeline.FormatList(
                    CarTimeline.Build(repository.Fuel, repository.Repairs, repository.Expenses,
                        repository.NotesRows, car),
                    car,
                    FormatPassportSuffix(passport));
                using (Form dialog = new Form())
                {
                    dialog.Text = (L10n.Get("title.timeline_dot") + " ") + car;
                    dialog.StartPosition = FormStartPosition.CenterParent;
                    dialog.Size = new Size(640, 480);
                    dialog.MinimizeBox = false;
                    dialog.MaximizeBox = true;
                    TextBox box = new TextBox
                    {
                        Multiline = true,
                        ReadOnly = true,
                        ScrollBars = ScrollBars.Vertical,
                        Dock = DockStyle.Fill,
                        Font = DesktopTheme.MonoFont,
                        Text = text
                    };
                    dialog.Controls.Add(box);
                    dialog.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void ShowPeriodCompare(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                PullAll();
                string car = repository.Cars.Count > 0
                    ? (RecordIds.StripId(repository.Cars[0])[0] ?? "")
                    : "";
                if (car.Length == 0)
                    throw new InvalidOperationException(L10n.Get("error.no_car_for_compare"));

                string aFrom, aTo, bFrom, bTo;
                PeriodCompare.ThisVsPreviousMonth(out aFrom, out aTo, out bFrom, out bTo);

                using (Form dialog = DesktopTheme.CreateFixedDialog((L10n.Get("compare.periods_dot") + " ") + car, 520, 420))
                {
                    TableLayoutPanel layout = new TableLayoutPanel
                    {
                        Dock = DockStyle.Fill,
                        ColumnCount = 2,
                        RowCount = 7,
                        Padding = new Padding(12)
                    };
                    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
                    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    for (int r = 0; r < 6; r++)
                        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
                    layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

                    TextBox aFromBox = new TextBox { Text = aFrom, Dock = DockStyle.Fill };
                    TextBox aToBox = new TextBox { Text = aTo, Dock = DockStyle.Fill };
                    TextBox bFromBox = new TextBox { Text = bFrom, Dock = DockStyle.Fill };
                    TextBox bToBox = new TextBox { Text = bTo, Dock = DockStyle.Fill };
                    layout.Controls.Add(new Label { Text = L10n.Get("compare.a_from"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
                    layout.Controls.Add(aFromBox, 1, 0);
                    layout.Controls.Add(new Label { Text = L10n.Get("compare.a_to"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
                    layout.Controls.Add(aToBox, 1, 1);
                    layout.Controls.Add(new Label { Text = L10n.Get("compare.b_from"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
                    layout.Controls.Add(bFromBox, 1, 2);
                    layout.Controls.Add(new Label { Text = L10n.Get("compare.b_to"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 3);
                    layout.Controls.Add(bToBox, 1, 3);

                    FlowLayoutPanel presets = new FlowLayoutPanel
                    {
                        Dock = DockStyle.Fill,
                        WrapContents = true
                    };
                    Button thisVsPrev = new Button { Text = L10n.Get("preset.this_or_last_month"), AutoSize = true };
                    thisVsPrev.Click += delegate
                    {
                        string af, at, bf, bt;
                        PeriodCompare.ThisVsPreviousMonth(out af, out at, out bf, out bt);
                        aFromBox.Text = af;
                        aToBox.Text = at;
                        bFromBox.Text = bf;
                        bToBox.Text = bt;
                    };
                    presets.Controls.Add(thisVsPrev);
                    layout.Controls.Add(new Label { Text = L10n.Get("label.preset"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 4);
                    layout.Controls.Add(presets, 1, 4);

                    FlowLayoutPanel buttons = new FlowLayoutPanel
                    {
                        Dock = DockStyle.Fill,
                        FlowDirection = FlowDirection.RightToLeft
                    };
                    Button cancel = new Button { Text = L10n.Get("button.cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
                    Button ok = new Button { Text = L10n.Get("button.compare"), DialogResult = DialogResult.OK, AutoSize = true };
                    buttons.Controls.Add(ok);
                    buttons.Controls.Add(cancel);
                    layout.Controls.Add(buttons, 0, 5);
                    layout.SetColumnSpan(buttons, 2);

                    Label hint = new Label
                    {
                        Text = L10n.Get("compare.dates_hint"),
                        AutoSize = true,
                        Dock = DockStyle.Top
                    };
                    layout.Controls.Add(hint, 0, 6);
                    layout.SetColumnSpan(hint, 2);

                    dialog.Controls.Add(layout);
                    dialog.AcceptButton = ok;
                    dialog.CancelButton = cancel;
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                        return;

                    string af2 = (aFromBox.Text ?? "").Trim();
                    string at2 = (aToBox.Text ?? "").Trim();
                    string bf2 = (bFromBox.Text ?? "").Trim();
                    string bt2 = (bToBox.Text ?? "").Trim();
                    if (!IsDay(af2) || !IsDay(at2) || !IsDay(bf2) || !IsDay(bt2))
                        throw new InvalidOperationException(L10n.Get("error.dates_yyyy_mm_dd"));
                    if (String.CompareOrdinal(af2, at2) > 0 || String.CompareOrdinal(bf2, bt2) > 0)
                        throw new InvalidOperationException(L10n.Get("error.period_from_after_to"));

                    PeriodCompare.Totals ta = PeriodCompare.Build(
                        car, repository.Fuel, repository.Repairs, repository.Expenses,
                        repository.Utilities, af2, at2);
                    PeriodCompare.Totals tb = PeriodCompare.Build(
                        car, repository.Fuel, repository.Repairs, repository.Expenses,
                        repository.Utilities, bf2, bt2);
                    string text = PeriodCompare.FormatComparison(
                        ta, tb,
                        PeriodCompare.FormatRangeLabel(af2, at2),
                        PeriodCompare.FormatRangeLabel(bf2, bt2),
                        Cur(), Money);

                    using (Form result = new Form())
                    {
                        result.Text = (L10n.Get("compare.short_dot") + " ") + car;
                        result.StartPosition = FormStartPosition.CenterParent;
                        result.Size = new Size(560, 480);
                        result.MinimizeBox = false;
                        TextBox box = new TextBox
                        {
                            Multiline = true,
                            ReadOnly = true,
                            ScrollBars = ScrollBars.Vertical,
                            Dock = DockStyle.Fill,
                            Font = DesktopTheme.MonoFont,
                            Text = text
                        };
                        result.Controls.Add(box);
                        result.ShowDialog(this);
                    }
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private static bool IsDay(string value)
        {
            DateTime parsed;
            return value != null && value.Length == 10 &&
                DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out parsed);
        }

        private void ShowPeriodReport(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                PullAll();
                string car = ToSettings.ResolvePreferredCar(repository.Cars, repository.Settings);
                if (car == null || car.Length == 0)
                    throw new InvalidOperationException(L10n.Get("error.no_car_for_report"));

                string from, to, prevFrom, prevTo;
                PeriodCompare.ThisVsPreviousMonth(out from, out to, out prevFrom, out prevTo);

                using (Form dialog = DesktopTheme.CreateFixedDialog((L10n.Get("report.title_dot") + " ") + car, 480, 280))
                {
                    TableLayoutPanel layout = new TableLayoutPanel
                    {
                        Dock = DockStyle.Fill,
                        ColumnCount = 2,
                        RowCount = 5,
                        Padding = new Padding(12)
                    };
                    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
                    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    for (int r = 0; r < 4; r++)
                        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
                    layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

                    TextBox fromBox = new TextBox { Text = from, Dock = DockStyle.Fill };
                    TextBox toBox = new TextBox { Text = to, Dock = DockStyle.Fill };
                    layout.Controls.Add(new Label { Text = L10n.Get("label.from"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
                    layout.Controls.Add(fromBox, 1, 0);
                    layout.Controls.Add(new Label { Text = L10n.Get("label.to"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
                    layout.Controls.Add(toBox, 1, 1);

                    FlowLayoutPanel presets = new FlowLayoutPanel
                    {
                        Dock = DockStyle.Fill,
                        WrapContents = true
                    };
                    Button thisMonth = new Button { Text = L10n.Get("preset.this_month"), AutoSize = true };
                    thisMonth.Click += delegate
                    {
                        string af, at, bf, bt;
                        PeriodCompare.ThisVsPreviousMonth(out af, out at, out bf, out bt);
                        fromBox.Text = af;
                        toBox.Text = at;
                    };
                    Button prevMonth = new Button { Text = L10n.Get("preset.last_month"), AutoSize = true };
                    prevMonth.Click += delegate
                    {
                        string af, at, bf, bt;
                        PeriodCompare.ThisVsPreviousMonth(out af, out at, out bf, out bt);
                        fromBox.Text = bf;
                        toBox.Text = bt;
                    };
                    Button thisYear = new Button { Text = L10n.Get("preset.this_year"), AutoSize = true };
                    thisYear.Click += delegate
                    {
                        DateTime today = DateTime.Today;
                        fromBox.Text = PeriodCompare.FormatDay(new DateTime(today.Year, 1, 1));
                        toBox.Text = PeriodCompare.FormatDay(today);
                    };
                    presets.Controls.Add(thisMonth);
                    presets.Controls.Add(prevMonth);
                    presets.Controls.Add(thisYear);
                    layout.Controls.Add(new Label { Text = L10n.Get("label.preset"), AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
                    layout.Controls.Add(presets, 1, 2);

                    FlowLayoutPanel buttons = new FlowLayoutPanel
                    {
                        Dock = DockStyle.Fill,
                        FlowDirection = FlowDirection.RightToLeft
                    };
                    Button cancel = new Button { Text = L10n.Get("button.cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
                    Button ok = new Button { Text = L10n.Get("button.show"), DialogResult = DialogResult.OK, AutoSize = true };
                    buttons.Controls.Add(ok);
                    buttons.Controls.Add(cancel);
                    layout.Controls.Add(buttons, 0, 3);
                    layout.SetColumnSpan(buttons, 2);

                    Label hint = new Label
                    {
                        Text = L10n.Get("report.dates_hint"),
                        AutoSize = true,
                        Dock = DockStyle.Top
                    };
                    layout.Controls.Add(hint, 0, 4);
                    layout.SetColumnSpan(hint, 2);

                    dialog.Controls.Add(layout);
                    dialog.AcceptButton = ok;
                    dialog.CancelButton = cancel;
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                        return;

                    string f = (fromBox.Text ?? "").Trim();
                    string t = (toBox.Text ?? "").Trim();
                    if (!IsDay(f) || !IsDay(t))
                        throw new InvalidOperationException(L10n.Get("error.dates_yyyy_mm_dd"));
                    if (String.CompareOrdinal(f, t) > 0)
                        throw new InvalidOperationException(L10n.Get("error.date_from_after_to"));

                    PeriodCompare.Totals totals = PeriodCompare.Build(
                        car, repository.Fuel, repository.Repairs, repository.Expenses,
                        repository.Utilities, f, t);
                    PeriodCompare.AddTripKm(totals, car, repository.TripsRows, f, t);
                    PeriodCompare.ApplyBudget(totals, ToSettings.GetBudgetMonth(repository.Settings), f, t);
                    string text = PeriodReport.FormatText(car, f, t, totals, Cur(), Money);
                    string html = PeriodReport.FormatHtml(car, f, t, totals, Cur(), Money);
                    ShowPeriodReportResult(car, f, t, text, html);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void ShowPeriodReportResult(string car, string from, string to, string text, string html)
        {
            using (Form result = new Form())
            {
                result.Text = (L10n.Get("report.short_dot") + " ") + car + " · " + PeriodCompare.FormatRangeLabel(from, to);
                result.StartPosition = FormStartPosition.CenterParent;
                result.Size = new Size(560, 520);
                result.MinimizeBox = false;

                TableLayoutPanel layout = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 2,
                    Padding = new Padding(8)
                };
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

                FlowLayoutPanel buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    WrapContents = false
                };
                Button saveTxt = new Button { Text = L10n.Get("button.save_txt"), AutoSize = true };
                Button saveHtml = new Button { Text = L10n.Get("button.save_html"), AutoSize = true };
                Button print = new Button { Text = L10n.Get("button.print_ellipsis"), AutoSize = true };
                Button close = new Button { Text = L10n.Get("button.close"), DialogResult = DialogResult.OK, AutoSize = true };
                saveTxt.Click += delegate
                {
                    SavePeriodReportFile(text, L10n.Get("filter.txt_files"),
                        "Report_" + from + "_" + to + ".txt", Encoding.UTF8);
                };
                saveHtml.Click += delegate
                {
                    SavePeriodReportFile(html, "HTML (*.html)|*.html",
                        "Report_" + from + "_" + to + ".html", Encoding.UTF8);
                };
                print.Click += delegate { PrintPeriodReport(text); };
                buttons.Controls.Add(saveTxt);
                buttons.Controls.Add(saveHtml);
                buttons.Controls.Add(print);
                buttons.Controls.Add(close);

                TextBox box = new TextBox
                {
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    Dock = DockStyle.Fill,
                    Font = DesktopTheme.MonoFont,
                    Text = text
                };
                layout.Controls.Add(buttons, 0, 0);
                layout.Controls.Add(box, 0, 1);
                result.Controls.Add(layout);
                result.AcceptButton = close;
                result.ShowDialog(this);
            }
        }

        private void SavePeriodReportFile(string content, string filter, string fileName, Encoding encoding)
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = filter;
                dialog.FileName = fileName;
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    File.WriteAllText(dialog.FileName, content ?? "", encoding);
                    SetStatus((L10n.Get("msg.report_saved_colon") + " ") + dialog.FileName);
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
        }

        private void PrintPeriodReport(string text)
        {
            try
            {
                string[] lines = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                int index = 0;
                PrintDocument doc = new PrintDocument();
                doc.DocumentName = L10n.Get("report.header");
                doc.PrintPage += delegate(object s, PrintPageEventArgs e)
                {
                    float y = e.MarginBounds.Top;
                    float lineHeight = DesktopTheme.MonoFont.GetHeight(e.Graphics);
                    while (index < lines.Length)
                    {
                        if (y + lineHeight > e.MarginBounds.Bottom)
                        {
                            e.HasMorePages = true;
                            return;
                        }
                        e.Graphics.DrawString(lines[index], DesktopTheme.MonoFont, Brushes.Black,
                            e.MarginBounds.Left, y);
                        y += lineHeight;
                        index++;
                    }
                    e.HasMorePages = false;
                };
                using (PrintDialog dialog = new PrintDialog())
                {
                    dialog.Document = doc;
                    dialog.AllowSomePages = false;
                    dialog.UseEXDialog = true;
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        doc.Print();
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private CarPassport FindPassport(string carName)
        {
            if (repository.CarsMetaRows != null)
            {
                for (int i = 0; i < repository.CarsMetaRows.Count; i++)
                {
                    CarPassport meta = CarsMeta.FromRow(repository.CarsMetaRows[i]);
                    if (String.Equals(meta.CarName, carName, StringComparison.OrdinalIgnoreCase))
                        return meta;
                }
            }
            return new CarPassport { CarName = carName };
        }

        private static string FormatPassportSuffix(CarPassport meta)
        {
            if (meta == null)
                return "";
            StringBuilder sb = new StringBuilder();
            if (meta.Year.Length > 0)
                sb.Append(" · ").Append(meta.Year);
            if (meta.Plate.Length > 0)
                sb.Append(" · ").Append(meta.Plate);
            return sb.ToString();
        }

        private string BuildSummary(string currentCar)
        {
            decimal fuelTotal = 0;
            decimal yearFuel = 0;
            decimal yearRepair = 0;
            decimal yearExpense = 0;
            decimal yearUtility = 0;
            decimal purposePersonal = 0;
            decimal purposeWork = 0;
            decimal purposeOther = 0;
            bool anyPurpose = false;
            Dictionary<string, decimal[]> stationStats = new Dictionary<string, decimal[]>(
                StringComparer.OrdinalIgnoreCase);
            string yearPrefix = DateTime.Now.ToString("yyyy", CultureInfo.InvariantCulture);
            List<string[]> fuels = repository.Fuel;
            Dictionary<string, decimal[]> monthlyTotals = new Dictionary<string, decimal[]>();
            List<string> cars = CollectCarNames();

            for (int i = 0; i < fuels.Count; i++)
            {
                string[] row = fuels[i];
                if (row.Length < 5)
                    continue;
                decimal amount = NumberOrZero(row[4]);
                AddMonthlyAmount(monthlyTotals, row[0], 0, amount);
                if (row[1] == currentCar)
                {
                    fuelTotal += amount;
                    if (row[0] != null && row[0].StartsWith(yearPrefix, StringComparison.Ordinal))
                        yearFuel += amount;
                    string purpose = KiloLedgerCodec.GetPurpose(row);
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
                    string station = KiloLedgerCodec.GetStation(row);
                    if (station.Length > 0)
                    {
                        decimal price = NumberOrZero(row.Length > 5 ? row[5] : "");
                        if (price <= 0)
                        {
                            decimal liters = NumberOrZero(row[3]);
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
                }
            }

            decimal repairTotal = 0;
            Dictionary<string, decimal> byCategory = new Dictionary<string, decimal>();
            List<string[]> repairs = repository.Repairs;
            for (int i = 0; i < repairs.Count; i++)
            {
                string[] row = repairs[i];
                if (row.Length < 8)
                    continue;
                decimal amount = NumberOrZero(row[7]);
                AddMonthlyAmount(monthlyTotals, row[0], 1, amount);
                if (row[1] != currentCar)
                    continue;
                repairTotal += amount;
                if (row[0] != null && row[0].StartsWith(yearPrefix, StringComparison.Ordinal))
                    yearRepair += amount;
                string category = row[3];
                if (!byCategory.ContainsKey(category))
                    byCategory.Add(category, 0);
                byCategory[category] += amount;
            }

            decimal expenseTotal = 0;
            List<string[]> expenses = repository.Expenses;
            for (int i = 0; i < expenses.Count; i++)
            {
                string[] row = expenses[i];
                if (row.Length < 5)
                    continue;
                decimal amount = NumberOrZero(row[4]);
                AddMonthlyAmount(monthlyTotals, row[0], 3, amount);
                if (row[1] == currentCar)
                {
                    expenseTotal += amount;
                    if (row[0] != null && row[0].StartsWith(yearPrefix, StringComparison.Ordinal))
                        yearExpense += amount;
                }
            }

            decimal utilityTotal = 0;
            List<string[]> utilities = repository.Utilities;
            for (int i = 0; i < utilities.Count; i++)
            {
                decimal amount = UtilityTotal(utilities[i]);
                utilityTotal += amount;
                AddMonthlyAmount(monthlyTotals, utilities[i][0], 2, amount);
                if (utilities[i][0] != null &&
                    utilities[i][0].StartsWith(yearPrefix, StringComparison.Ordinal))
                    yearUtility += amount;
            }

            StringBuilder result = new StringBuilder();
            CarPassport passport = FindPassport(currentCar);
            result.Append(currentCar).Append(FormatPassportSuffix(passport));
            if (passport.Vin.Length > 0 || passport.TankLiters.Length > 0 || passport.Note.Length > 0)
            {
                result.Append("\r\n");
                if (passport.Vin.Length > 0)
                    result.Append("VIN: ").Append(passport.Vin);
                if (passport.TankLiters.Length > 0)
                {
                    if (passport.Vin.Length > 0)
                        result.Append(" · ");
                    result.Append((L10n.Get("label.tank_short") + " ")).Append(passport.TankLiters).Append((" " + L10n.Get("unit.liters_short")));
                }
                if (passport.Note.Length > 0)
                    result.Append("\r\n").Append(passport.Note);
            }
            result.Append(("\r\n\r\n" + L10n.Get("summary.fuel_section_colon") + " ")).Append(Money(fuelTotal))
                .Append(" " + Cur() + ("\r\n" + L10n.Get("summary.repairs_section_colon") + " ")).Append(Money(repairTotal)).Append(" " + Cur() + ("\r\n" + L10n.Get("summary.expenses_section_colon") + " ")).Append(Money(expenseTotal)).Append(" " + Cur() + "\r\n");
            if (anyPurpose)
            {
                result.Append(("\r\n" + L10n.Get("report.fuel_by_purpose_personal") + " ")).Append(Money(purposePersonal))
                    .Append(" " + Cur() + ("\r\n" + L10n.Get("purpose.work_colon") + " ")).Append(Money(purposeWork)).Append(" " + Cur());
                if (purposeOther > 0)
                    result.Append(("\r\n" + L10n.Get("report.other_colon") + " ")).Append(Money(purposeOther)).Append(" " + Cur());
                result.Append("\r\n");
            }
            if (stationStats.Count > 0)
            {
                result.Append(("\r\n" + L10n.Get("label.station_colon")));
                List<string> stationNames = new List<string>(stationStats.Keys);
                stationNames.Sort(StringComparer.OrdinalIgnoreCase);
                for (int s = 0; s < stationNames.Count; s++)
                {
                    decimal[] bucket = stationStats[stationNames[s]];
                    int count = (int)bucket[0];
                    decimal avg = count > 0 ? bucket[1] / count : 0;
                    result.Append("\r\n").Append(stationNames[s])
                        .Append(": ").Append(count.ToString(CultureInfo.InvariantCulture))
                        .Append((" " + L10n.Get("summary.dot_avg") + " ")).Append(Money(avg)).Append(" " + Cur()).Append(L10n.Get("unit.per_liter"));
                }
                result.Append("\r\n");
            }

            decimal minimumMileage = Decimal.MaxValue;
            decimal maximumMileage = 0;
            decimal currentMileage = 0;
            decimal lastOilMileage = 0;
            decimal lastTimingMileage = 0;
            string lastOilDate = "";
            string lastTimingDate = "";
            for (int i = 0; i < fuels.Count; i++)
                if (fuels[i].Length > 2 && fuels[i][1] == currentCar)
                    AddMileageReading(fuels[i][2], ref currentMileage,
                        ref minimumMileage, ref maximumMileage);
            for (int i = 0; i < repairs.Count; i++)
            {
                string[] row = repairs[i];
                if (row.Length < 4 || row[1] != currentCar)
                    continue;
                decimal mileage;
                if (KiloLedgerCodec.TryNumber(row[2], out mileage) && mileage >= 0)
                    AddMileageReading(row[2], ref currentMileage,
                        ref minimumMileage, ref maximumMileage);
                if (!KiloLedgerCodec.TryNumber(row[2], out mileage) || mileage < 0)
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
            result.Append((L10n.Get("summary.counted_cost_per_km") + " "));
            if (minimumMileage != Decimal.MaxValue && maximumMileage > minimumMileage)
                result.Append(Money((fuelTotal + repairTotal + expenseTotal) /
                    (maximumMileage - minimumMileage))).Append(" " + Cur() + (L10n.Get("unit.per_km") + "\r\n"));
            else
                result.Append((L10n.Get("forecast.insufficient_mileage") + "\r\n"));

            result.Append(("\r\n" + L10n.Get("report.repairs_by_cat_colon") + "\r\n"));
            foreach (KeyValuePair<string, decimal> pair in byCategory)
                result.Append(pair.Key).Append(": ").Append(Money(pair.Value)).Append(" " + Cur() + "\r\n");
            result.Append(("\r\n" + L10n.Get("summary.utilities_all_time") + "\r\n")).Append(Money(utilityTotal))
                .Append(" " + Cur());
            string monthKey = DateTime.Now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            decimal monthFuel = 0, monthRepair = 0, monthExpense = 0, monthUtility = 0;
            decimal[] monthBucket;
            if (monthlyTotals.TryGetValue(monthKey, out monthBucket))
            {
                monthFuel = monthBucket[0];
                monthRepair = monthBucket[1];
                monthUtility = monthBucket[2];
                monthExpense = monthBucket.Length > 3 ? monthBucket[3] : 0;
            }
            AppendBudgetBlock(result, monthKey, monthFuel + monthRepair + monthExpense, monthUtility);
            result.Append(("\r\n\r\n" + L10n.Get("summary.year_totals") + " ")).Append(yearPrefix).Append(":\r\n")
                .Append((L10n.Get("label.fuel_colon") + " ")).Append(Money(yearFuel)).Append(" " + Cur() + "\r\n")
                .Append((L10n.Get("label.repairs_colon") + " ")).Append(Money(yearRepair)).Append(" " + Cur() + "\r\n")
                .Append((L10n.Get("label.expenses_colon") + " ")).Append(Money(yearExpense)).Append(" " + Cur() + "\r\n")
                .Append((L10n.Get("label.utilities_colon") + " ")).Append(Money(yearUtility)).Append(" " + Cur() + "\r\n")
                .Append((L10n.Get("report.total_colon") + " ")).Append(Money(yearFuel + yearRepair + yearExpense + yearUtility))
                .Append(" " + Cur() + ("\r\n\r\n" + L10n.Get("summary.monthly_expenses_12") + "\r\n"));
            List<string> months = new List<string>(monthlyTotals.Keys);
            months.Sort(StringComparer.Ordinal);
            int firstMonth = Math.Max(0, months.Count - 12);
            for (int i = firstMonth; i < months.Count; i++)
            {
                decimal[] totals = monthlyTotals[months[i]];
                result.Append(months[i]).Append((L10n.Get("summary.colon_fuel") + " ")).Append(Money(totals[0]))
                    .Append((L10n.Get("summary.comma_repairs") + " ")).Append(Money(totals[1])).Append((L10n.Get("summary.comma_utilities") + " ")).Append(Money(totals[2])).Append((L10n.Get("summary.comma_expenses") + " "))
                    .Append(Money(totals.Length > 3 ? totals[3] : 0)).Append(" " + Cur() + "\r\n");
            }
            result.Append("\r\n").Append(CarCompare.FormatBlock(
                CarCompare.Build(cars, fuels, repairs, expenses), Cur(), Money)).Append("\r\n");
            result.Append(("\r\n" + L10n.Get("forecast.current_odometer_colon") + " ")).Append(Money(currentMileage)).Append((" " + L10n.Get("unit.km") + "\r\n"));
            ToIntervals intervals = ToSettings.FromRows(repository.Settings);
            result.Append(ServiceStatus(L10n.Get("service.oil_change"), currentMileage, lastOilMileage,
                lastOilDate, intervals.OilInterval, intervals.OilWarn)).Append("\r\n");
            result.Append(ServiceStatus(L10n.Get("service.timing_belt"), currentMileage, lastTimingMileage,
                lastTimingDate, intervals.BeltInterval, intervals.BeltWarn));
            result.Append(ForecastInsights.FormatBlock(
                currentCar, fuels, repairs, currentMileage,
                lastOilMileage, lastTimingMileage,
                intervals.OilInterval, intervals.BeltInterval,
                DateTime.Today, "\r\n"));
            int warnDays = ToSettings.GetReminderWarnDays(repository.Settings);
            result.Append(DateReminders.FormatUpcomingBlock(
                repository.RemindersRows, warnDays, DateTime.Today));
            result.Append(CarNotes.FormatRecentBlock(repository.NotesRows, currentCar, 3));
            return result.ToString();
        }

        private void AppendBudgetBlock(StringBuilder result, string monthKey,
            decimal spent, decimal utilitiesMonth)
        {
            decimal budget = ToSettings.GetBudgetMonth(repository.Settings);
            if (budget <= 0)
                return;
            decimal warnPct = ToSettings.GetBudgetWarnPct(repository.Settings);
            decimal pct = budget > 0 ? (spent * 100m) / budget : 0;
            result.Append(("\r\n\r\n" + L10n.Get("label.monthly_budget") + " ")).Append(monthKey).Append(":\r\n")
                .Append((L10n.Get("summary.spent_total_colon") + " "))
                .Append(Money(spent)).Append(" / ").Append(Money(budget)).Append(" ").Append(Cur())
                .Append(" (").Append(Money(pct)).Append("%)\r\n")
                .Append((L10n.Get("summary.utilities_this_month") + " "))
                .Append(Money(utilitiesMonth)).Append(" ").Append(Cur());
            if (spent >= budget)
                result.Append(("\r\n" + L10n.Get("summary.budget_exceeded_warn")));
            else if (pct >= warnPct)
                result.Append(("\r\n" + L10n.Get("summary.budget_warn_symbol"))).Append(Money(warnPct)).Append(L10n.Get("summary.pct_of_budget"));
        }

        private static bool TryParseYearMonth(string value, out DateTime month)
        {
            month = DateTime.MinValue;
            if (value == null || value.Length < 7 || value[4] != '-')
                return false;
            try
            {
                int year = int.Parse(value.Substring(0, 4), NumberStyles.None, CultureInfo.InvariantCulture);
                int monthNumber = int.Parse(value.Substring(5, 2), NumberStyles.None, CultureInfo.InvariantCulture);
                if (year < 1 || monthNumber < 1 || monthNumber > 12)
                    return false;
                month = new DateTime(year, monthNumber, 1);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
            catch (OverflowException)
            {
                return false;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        private static void AddMonthlyAmount(Dictionary<string, decimal[]> totals,
            string date, int category, decimal amount)
        {
            DateTime month;
            if (date == null || date.Length < 7 || !TryParseYearMonth(date.Substring(0, 7), out month))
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
            if (!KiloLedgerCodec.TryNumber(value, out mileage) || mileage < 0)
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

        private static decimal UtilityTotal(string[] row)
        {
            decimal total = 0;
            for (int i = 1; i < row.Length && i < 8; i++)
                total += NumberOrZero(row[i]);
            return total;
        }

        private static decimal NumberOrZero(string value)
        {
            decimal number;
            return KiloLedgerCodec.TryNumber(value, out number) ? number : 0;
        }

        private static string Money(decimal value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private string GetSelectedRecordId()
        {
            DataGridView grid = null;
            if (tabs.SelectedTab != null)
            {
                if (tabs.SelectedTab.Text == L10n.Get("tab.fuel"))
                    grid = fuelGrid;
                else if (tabs.SelectedTab.Text == L10n.Get("tab.repairs"))
                    grid = repairsGrid;
                else if (tabs.SelectedTab.Text == L10n.Get("tab.expenses"))
                    grid = expensesGrid;
            }
            if (grid == null || grid.CurrentRow == null || grid.CurrentRow.IsNewRow)
                throw new InvalidOperationException(L10n.Get("error.select_row_on_tab"));
            string id = grid.CurrentRow.Tag as string;
            if (String.IsNullOrEmpty(id) || !RecordIds.LooksLikeId(id))
                throw new InvalidOperationException(L10n.Get("error.row_no_id_save_reopen"));
            return id;
        }

        private void DeleteReceiptPhoto(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                string id = GetSelectedRecordId();
                if (!ReceiptStore.Exists(repository.DirectoryPath, id))
                {
                    MessageBox.Show(this, L10n.Get("error.no_receipt_for_record"),
                        L10n.Get("button.attach_receipt"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                DialogResult answer = MessageBox.Show(this,
                    L10n.Get("confirm.delete_receipt_photo"),
                    L10n.Get("button.attach_receipt"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer == DialogResult.Yes)
                {
                    ReceiptStore.Delete(repository.DirectoryPath, id);
                    SetStatus(L10n.Get("msg.receipt_deleted"));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, L10n.Get("button.attach_receipt"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void AttachReceiptPhoto(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                string id = GetSelectedRecordId();
                ReceiptStore.OpenOrAttach(repository.DirectoryPath, id, this);
                SetStatus(ReceiptStore.Exists(repository.DirectoryPath, id)
                    ? (L10n.Get("label.receipt_photo_colon") + " ") + ReceiptStore.PathForId(repository.DirectoryPath, id)
                    : L10n.Get("error.receipt_not_saved"));
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (dirty)
            {
                DialogResult result = MessageBox.Show(this,
                    L10n.Get("confirm.unsaved_exit"),
                    "KiloLedger Desktop",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (result != DialogResult.Yes)
                    e.Cancel = true;
            }
            base.OnFormClosing(e);
        }
    }
}
