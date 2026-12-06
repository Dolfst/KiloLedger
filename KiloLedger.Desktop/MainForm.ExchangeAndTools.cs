using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using KiloLedger.Desktop.Data;
using KiloLedger.Desktop.Exchange;
using KiloLedger.Localization;

namespace KiloLedger.Desktop
{
    internal sealed partial class MainForm
    {
        private void OpenFolder(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = L10n.Get("import.dat_files_desc_long");
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    repository.LoadDirectory(dialog.SelectedPath);
                    BindAll();
                    pathBox.Text = dialog.SelectedPath;
                    dirty = false;
                    UpdateSaveDirtyVisual();
                    SetStatus(L10n.Get("msg.data_folder_opened"));
                    MaybeShowOnboardingTip();
                    MaybeShowBackupReminder();
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
        }

        private void OpenZip(object sender, EventArgs e)
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Filter = L10n.Get("filter.zip_files");
                dialog.Title = L10n.Get("title.zip_backup");
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    string extract = Path.Combine(Path.GetTempPath(), "KiloLedgerDesktop_" + Guid.NewGuid().ToString("N"));
                    repository.LoadZip(dialog.FileName, extract);
                    BindAll();
                    pathBox.Text = extract;
                    dirty = false;
                    SetStatus(L10n.Get("msg.zip_opened_save_permanent"));
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
        }

        private void CreateFolder(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = L10n.Get("prompt.where_create_folder");
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    if (IsInDownloadsFolder(dialog.SelectedPath))
                    {
                        if (MessageBox.Show(this,
                            L10n.Get("msg.downloads_create_confirm"),
                            L10n.Get("title.downloads_folder_warning"),
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning) != DialogResult.Yes)
                        {
                            return;
                        }
                    }
                    string target = Path.Combine(dialog.SelectedPath, "KiloLedger");
                    repository.CreateNew(target);
                    BindAll();
                    pathBox.Text = target;
                    dirty = false;
                    SetStatus((L10n.Get("msg.new_folder_created") + " ") + target);
                    MaybeShowOnboardingTip();
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
        }

        private void MaybeShowOnboardingTip()
        {
            try
            {
                if (String.IsNullOrEmpty(repository.DirectoryPath))
                    return;
                if (ToSettings.IsOnboardingSeen(repository.Settings))
                    return;
                bool empty = repository.Fuel.Count == 0 && repository.Repairs.Count == 0 &&
                    repository.Expenses.Count == 0 && repository.Utilities.Count == 0;
                repository.Settings = ToSettings.SetOnboardingSeen(repository.Settings, true);
                try { repository.Save(); }
                catch { dirty = true; }
                if (!empty)
                    return;
                string tip =
                    (L10n.Get("onboarding.title_colon") + "\r\n") +
                    (L10n.Get("about.bullet_wifi_phone_pda") + "\r\n") +
                    (L10n.Get("about.bullet_export_all_zip") + "\r\n") +
                    L10n.Get("about.bullet_summary_tab");
                MessageBox.Show(this, tip, "KiloLedger", MessageBoxButtons.OK, MessageBoxIcon.Information);
                SetStatus(L10n.Get("onboarding.shown_once_note"));
            }
            catch
            {
                // Подсказка не должна блокировать открытие папки.
            }
        }

        private void SaveData(object sender, EventArgs e)
        {
            try
            {
                EnsurePath();
                PullAll();
                if (!ConfirmAllMileageWarnings())
                {
                    SetStatus(L10n.Get("msg.save_cancelled_odometer"));
                    return;
                }
                repository.Save();
                dirty = false;
                UpdateSaveDirtyVisual();
                SetStatus((L10n.Get("msg.saved_to_dat") + " ") + repository.DirectoryPath);
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void SaveZip(object sender, EventArgs e)
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "ZIP (*.zip)|*.zip";
                dialog.FileName = "KiloLedger-data.zip";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    EnsurePath();
                    PullAll();
                    if (!ConfirmAllMileageWarnings())
                    {
                        SetStatus(L10n.Get("msg.zip_save_cancelled_odometer"));
                        return;
                    }
                    repository.SaveZip(dialog.FileName);
                    dirty = false;
                    SetStatus((L10n.Get("msg.export_all_zip_saved") + " ") + dialog.FileName);
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
        }

        private void ExportExcel(object sender, EventArgs e)
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "Excel (*.xlsx)|*.xlsx";
                dialog.FileName = "KiloLedger.xlsx";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    PullAll();
                    XlsxExchange.Export(repository, dialog.FileName);
                    SetStatus((L10n.Get("msg.excel_exported") + " ") + dialog.FileName);
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
        }

        private void ImportExcel(object sender, EventArgs e)
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Filter = "Excel (*.xlsx)|*.xlsx";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    EnsurePathForImport();
                    string safety = CreateSafetyIfPossible();
                    XlsxExchange.Import(repository, dialog.FileName);
                    BindAll();
                    dirty = true;
                    SetStatus(L10n.Get("msg.imported_excel_save") +
                        (safety != null ? " " + L10n.Get("backup.copy_colon") + " " + safety : ""));
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
        }

        private void ExportCsv(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = L10n.Get("prompt.csv_export_folder");
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    PullAll();
                    string folder = Path.Combine(dialog.SelectedPath, "KiloLedger-csv");
                    CsvExchange.ExportFolder(repository, folder);
                    SetStatus((L10n.Get("msg.csv_exported_to") + " ") + folder + L10n.Get("hint.google_sheets_file_import"));
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
        }

        private void ImportCsvFolder(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = L10n.Get("import.csv_files_desc_long");
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    EnsurePathForImport();
                    string safety = CreateSafetyIfPossible();
                    CsvExchange.ImportFolder(repository, dialog.SelectedPath);
                    BindAll();
                    dirty = true;
                    SetStatus(L10n.Get("msg.imported_csv_save") +
                        (safety != null ? " " + L10n.Get("backup.copy_colon") + " " + safety : ""));
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
        }

        private void ImportGoogle(object sender, EventArgs e)
        {
            string url = googleUrlBox.ForeColor == Color.Gray ? "" : googleUrlBox.Text.Trim();
            if (url.Length == 0)
            {
                GoogleSyncSettings gs = GoogleSyncSettings.Load();
                url = gs != null && gs.SpreadsheetUrl != null ? gs.SpreadsheetUrl.Trim() : "";
            }
            if (url.Length == 0)
            {
                using (Form prompt = DesktopTheme.CreateFixedDialog("Google Sheets", 520, 160))
                {
                    Label lbl = new Label { Text = L10n.Get("label.sheet_url_csv"), Left = 14, Top = 14, Width = 475 };
                    TextBox tb = new TextBox { Left = 14, Top = 38, Width = 475 };
                    Button ok = new Button { Text = L10n.Get("button.import"), Left = 290, Top = 78, Width = 100, DialogResult = DialogResult.OK };
                    Button cancel = new Button { Text = L10n.Get("button.cancel"), Left = 398, Top = 78, Width = 90, DialogResult = DialogResult.Cancel };
                    prompt.AcceptButton = ok;
                    prompt.CancelButton = cancel;
                    prompt.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                    if (prompt.ShowDialog(this) != DialogResult.OK)
                        return;
                    url = tb.Text.Trim();
                }
            }
            if (url.Length == 0)
            {
                MessageBox.Show(this,
                    L10n.Get("prompt.paste_google_sheet_link"),
                    "Google Sheets", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                EnsurePathForImport();
                Cursor = Cursors.WaitCursor;
                string safety = CreateSafetyIfPossible();
                CsvExchange.ImportGoogleSheetWorkbook(repository, url);
                BindAll();
                dirty = true;
                string imported = L10n.Get("msg.imported_google_save") +
                    (safety != null ? " " + L10n.Get("backup.copy_colon") + " " + safety : "");
                if (DengiFormat.DateNumberWarnings.Count > 0)
                {
                    imported += "\r\n\r\n" + L10n.Get("import.date_number_warnings");
                    for (int w = 0; w < DengiFormat.DateNumberWarnings.Count; w++)
                        imported += "\r\n" + DengiFormat.DateNumberWarnings[w];
                }
                SetStatus(imported);
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private string CreateSafetyIfPossible()
        {
            try
            {
                if (String.IsNullOrEmpty(repository.DirectoryPath))
                    return null;
                if (!File.Exists(Path.Combine(repository.DirectoryPath, "cars.dat")))
                    return null;
                return repository.CreateSafetyBackup(null);
            }
            catch
            {
                return null;
            }
        }

        private void EnsurePath()
        {
            if (!String.IsNullOrEmpty(repository.DirectoryPath))
                return;
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = L10n.Get("prompt.choose_folder_save");
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    throw new InvalidOperationException(L10n.Get("error.no_folder_selected"));
                string target = Path.Combine(dialog.SelectedPath, "KiloLedger");
                Directory.CreateDirectory(target);
                repository.CreateNew(target);
                pathBox.Text = target;
            }
        }

        private void EnsurePathForImport()
        {
            if (!String.IsNullOrEmpty(repository.DirectoryPath))
                return;
            string target = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "KiloLedger");
            Directory.CreateDirectory(target);
            if (!File.Exists(Path.Combine(target, "cars.dat")))
                repository.CreateNew(target);
            else
                repository.LoadDirectory(target);
            pathBox.Text = target;
        }

        private void OpenGoogleSyncHub(object sender, EventArgs e)
        {
            GoogleSyncSettings settings = GoogleSyncSettings.Load();
            using (Form hub = DesktopTheme.CreateFixedDialog(L10n.Get("title.google_sync_hub"), 620, 290))
            {
                bool configured = settings != null && !String.IsNullOrEmpty(settings.ScriptUrl);
                Label statusBadge = new Label
                {
                    Text = configured ? L10n.Get("label.script_configured_yes") : L10n.Get("label.script_configured_no"),
                    Left = 18,
                    Top = 16,
                    Width = 568,
                    Height = 28,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(10, 0, 10, 0),
                    BackColor = configured ? Color.FromArgb(236, 253, 245) : Color.FromArgb(254, 242, 242),
                    ForeColor = configured ? Color.FromArgb(21, 128, 61) : Color.FromArgb(185, 28, 28),
                    Font = DesktopTheme.UiBoldFont
                };

                Label hintLabel = new Label
                {
                    Text = L10n.Get("label.google_hub_hint"),
                    Left = 18,
                    Top = 52,
                    Width = 568,
                    Height = 32,
                    ForeColor = DesktopTheme.MutedText
                };

                Label sheetLabel = new Label
                {
                    Text = L10n.Get("label.sheet_url_csv"),
                    Left = 18,
                    Top = 90,
                    Width = 568
                };

                string initialUrl = googleUrlBox.ForeColor != Color.Gray && !String.IsNullOrWhiteSpace(googleUrlBox.Text)
                    ? googleUrlBox.Text.Trim()
                    : (settings != null && settings.SpreadsheetUrl != null ? settings.SpreadsheetUrl : "");
                TextBox sheetInput = new TextBox
                {
                    Left = 18,
                    Top = 112,
                    Width = 568,
                    Text = initialUrl
                };

                Button syncNowBtn = DesktopTheme.MakeAccentButton("button.google_sync", delegate
                {
                    SaveHubUrl(sheetInput.Text);
                    hub.Close();
                    SyncGoogle(this, EventArgs.Empty);
                });
                syncNowBtn.AutoSize = false;
                syncNowBtn.Width = 175;
                syncNowBtn.Height = 34;
                syncNowBtn.Left = 18;
                syncNowBtn.Top = 158;

                Button importSheetBtn = DesktopTheme.MakeButton("button.import_google", delegate
                {
                    SaveHubUrl(sheetInput.Text);
                    hub.Close();
                    ImportGoogle(this, EventArgs.Empty);
                });
                importSheetBtn.AutoSize = false;
                importSheetBtn.Width = 150;
                importSheetBtn.Height = 34;
                importSheetBtn.Left = 202;
                importSheetBtn.Top = 158;

                Button wizardBtn = DesktopTheme.MakeButton("button.google_wizard", delegate
                {
                    SaveHubUrl(sheetInput.Text);
                    hub.Close();
                    OpenGoogleSyncWizard(this, EventArgs.Empty);
                });
                wizardBtn.AutoSize = false;
                wizardBtn.Width = 140;
                wizardBtn.Height = 34;
                wizardBtn.Left = 360;
                wizardBtn.Top = 158;

                Button settingsBtn = DesktopTheme.MakeButton("button.google_settings", delegate
                {
                    SaveHubUrl(sheetInput.Text);
                    hub.Close();
                    ConfigureGoogleSync(this, EventArgs.Empty);
                });
                settingsBtn.AutoSize = false;
                settingsBtn.Width = 160;
                settingsBtn.Height = 34;
                settingsBtn.Left = 18;
                settingsBtn.Top = 202;

                Button closeBtn = DesktopTheme.MakeButton("button.close", delegate
                {
                    SaveHubUrl(sheetInput.Text);
                    hub.Close();
                });
                closeBtn.AutoSize = false;
                closeBtn.Width = 110;
                closeBtn.Height = 34;
                closeBtn.Left = 476;
                closeBtn.Top = 202;

                hub.Controls.AddRange(new Control[]
                {
                    statusBadge, hintLabel, sheetLabel, sheetInput,
                    syncNowBtn, importSheetBtn, wizardBtn, settingsBtn, closeBtn
                });
                hub.ShowDialog(this);
            }
        }

        private void SaveHubUrl(string rawUrl)
        {
            string url = (rawUrl ?? "").Trim();
            if (url.Length > 0)
            {
                googleUrlBox.Text = url;
                googleUrlBox.ForeColor = SystemColors.WindowText;
                GoogleSyncSettings s = GoogleSyncSettings.Load();
                s.SpreadsheetUrl = url;
                s.Save();
            }
        }

        private void OpenGoogleSyncWizard(object sender, EventArgs e)
        {
            GoogleSyncSettings settings = GoogleSyncSettings.Load();
            using (GoogleSyncWizardForm wizard = new GoogleSyncWizardForm(settings))
            {
                if (wizard.ShowDialog(this) != DialogResult.OK)
                    return;
                ApplyGoogleSettingsToUi(GoogleSyncSettings.Load());
                SetStatus(L10n.Get("wizard.gs_configured"));
            }
        }

        private void ConfigureGoogleSync(object sender, EventArgs e)
        {
            GoogleSyncSettings settings = GoogleSyncSettings.Load();
            using (Form dialog = DesktopTheme.CreateFixedDialog(L10n.Get("title.google_sync_advanced"), 640, 260, false, DesktopTheme.DialogBg))
            {
                Label urlLabel = new Label { Text = L10n.Get("google.script_url_label"), Left = 12, Top = 12, Width = 600 };
                TextBox urlBox = new TextBox { Left = 12, Top = 36, Width = 600, Text = settings.ScriptUrl ?? "" };
                Label tokenLabel = new Label { Text = "SYNC_TOKEN", Left = 12, Top = 70, Width = 600 };
                TextBox tokenBox = new TextBox { Left = 12, Top = 94, Width = 600, Text = settings.Token ?? "" };
                Label sheetLabel = new Label { Text = L10n.Get("label.sheet_url_csv"), Left = 12, Top = 128, Width = 600 };
                TextBox sheetBox = new TextBox { Left = 12, Top = 152, Width = 600, Text = settings.SpreadsheetUrl ?? "" };
                Button ok = new Button { Text = L10n.Get("button.save"), Left = 430, Top = 190, Width = 90, DialogResult = DialogResult.OK };
                Button cancel = new Button { Text = L10n.Get("button.cancel"), Left = 530, Top = 190, Width = 80, DialogResult = DialogResult.Cancel };
                dialog.Controls.AddRange(new Control[] { urlLabel, urlBox, tokenLabel, tokenBox, sheetLabel, sheetBox, ok, cancel });
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                settings.ScriptUrl = urlBox.Text.Trim();
                settings.Token = tokenBox.Text.Trim();
                settings.SpreadsheetUrl = sheetBox.Text.Trim();
                settings.Save();
                ApplyGoogleSettingsToUi(settings);
                SetStatus(L10n.Get("msg.google_settings_saved"));
            }
        }

        private void ApplyGoogleSettingsToUi(GoogleSyncSettings settings)
        {
            if (settings == null)
                return;
            if (!String.IsNullOrEmpty(settings.SpreadsheetUrl))
            {
                googleUrlBox.Text = settings.SpreadsheetUrl;
                googleUrlBox.ForeColor = SystemColors.WindowText;
            }
        }

        private void SyncGoogle(object sender, EventArgs e)
        {
            try
            {
                string defaultFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "KiloLedger");
                bool hasLocalDatabase = !String.IsNullOrEmpty(repository.DirectoryPath);
                if (!hasLocalDatabase && File.Exists(Path.Combine(defaultFolder, "cars.dat")))
                {
                    repository.LoadDirectory(defaultFolder);
                    pathBox.Text = defaultFolder;
                    hasLocalDatabase = true;
                }
                if (hasLocalDatabase)
                    PullAll();

                GoogleSyncSettings settings = GoogleSyncSettings.Load();
                if (settings == null || String.IsNullOrWhiteSpace(settings.ScriptUrl) ||
                    String.IsNullOrWhiteSpace(settings.Token))
                {
                    if (MessageBox.Show(this,
                        L10n.Get("error.specify_url_and_token_first"),
                        L10n.Get("button.google_sync"),
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Information) == DialogResult.Yes)
                    {
                        OpenGoogleSyncWizard(sender, e);
                    }
                    return;
                }

                Cursor = Cursors.WaitCursor;
                KiloLedgerRepository remote = GoogleSyncClient.PullRemote(settings);
                Cursor = Cursors.Default;

                if (!hasLocalDatabase && GoogleSyncClient.IsRemoteEmpty(remote))
                {
                    if (MessageBox.Show(this,
                        L10n.Get("msg.google_sheet_empty_add_car"),
                        L10n.Get("button.google_sync"),
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Information) == DialogResult.Yes)
                    {
                        CreateFolder(sender, e);
                    }
                    else
                    {
                        SetStatus(L10n.Get("msg.google_sync_cancelled"));
                    }
                    return;
                }

                string safetyPath = hasLocalDatabase ? repository.AllocateSafetyBackupPath() : "";
                using (SyncOptionsForm options = new SyncOptionsForm(repository, remote, safetyPath))
                {
                    if (options.ShowDialog(this) != DialogResult.OK)
                    {
                        SetStatus(L10n.Get("sync.cancelled"));
                        return;
                    }
                    if (!hasLocalDatabase)
                    {
                        if (!options.Plan.AddFromGoogle && remote.Cars.Count > 0)
                            throw new InvalidOperationException(L10n.Get("error.need_one_car"));
                        Directory.CreateDirectory(defaultFolder);
                        repository.DirectoryPath = defaultFolder;
                        pathBox.Text = defaultFolder;
                        if (repository.Settings.Count == 0)
                            repository.Settings = ToSettings.ToRows(new ToIntervals());
                    }
                    Cursor = Cursors.WaitCursor;
                    string actualSafetyPath = hasLocalDatabase ? repository.CreateSafetyBackup(safetyPath) : null;
                    string message = GoogleSyncClient.ApplyAndPush(
                        repository, remote, settings, options.Plan);
                    EnsureDesktopDefaultCategories();
                    BindAll();
                    repository.Save();
                    dirty = false;
                    UpdateSaveDirtyVisual();
                    SyncJournal journal = SyncMerge.LastJournal;
                    string fullReport = (journal != null ? journal.FormatSummary() : message) +
                        (!String.IsNullOrEmpty(actualSafetyPath)
                            ? ("\r\n\r\n" + L10n.Get("backup.copy_colon") + " ") + actualSafetyPath
                            : "");
                    string firstLine = (message ?? "").Replace("\r\n", "\n").Split('\n')[0];
                    SetStatusWithReport(firstLine, L10n.Get("button.google_sync"), fullReport);
                    if (journal != null)
                        MessageBox.Show(this, fullReport, L10n.Get("button.google_sync"),
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void EnsureDesktopDefaultCategories()
        {
            if (repository.Categories.Count == 0)
                for (int i = 0; i < KiloLedgerCodec.DefaultRepairCategories.Length; i++)
                    repository.Categories.Add(new string[] { KiloLedgerCodec.DefaultRepairCategories[i] });
            if (repository.ExpenseCategories.Count == 0)
                for (int i = 0; i < KiloLedgerCodec.DefaultExpenseCategories.Length; i++)
                    repository.ExpenseCategories.Add(new string[] { KiloLedgerCodec.DefaultExpenseCategories[i] });
        }

        private void SyncGridToRepositoryIfLoaded()
        {
            if (!String.IsNullOrEmpty(repository.DirectoryPath) ||
                carsGrid.Rows.Count > 1 || fuelGrid.Rows.Count > 1 ||
                repairsGrid.Rows.Count > 1 || expensesGrid.Rows.Count > 1 ||
                categoriesGrid.Rows.Count > 1 || expenseCategoriesGrid.Rows.Count > 1)
            {
                PullAll();
            }
        }

        private void ShowManageExpenseCategoriesDialog()
        {
            ShowManageCategoriesCore(
                L10n.Get("title.expense_categories"),
                L10n.Get("title.new_expense_category"),
                L10n.Get("title.rename_expense_category"),
                repository.ExpenseCategories,
                delegate(string name) { repository.AddExpenseCategory(name); },
                delegate(string oldName, string newName)
                {
                    repository.RenameExpenseCategory(oldName, newName);
                    if (String.Equals(expenseFilterCategoryValue, oldName, StringComparison.OrdinalIgnoreCase))
                        expenseFilterCategoryValue = newName.Trim();
                },
                delegate(string name)
                {
                    repository.DeleteExpenseCategory(name);
                    if (String.Equals(expenseFilterCategoryValue, name, StringComparison.OrdinalIgnoreCase))
                        expenseFilterCategoryValue = "Все категории";
                },
                delegate
                {
                    BindGrid(expenseCategoriesGrid, repository.ExpenseCategories, 1);
                    BindGrid(expensesGrid, repository.Expenses, 6);
                    ApplyExpenseFilterVisibility();
                });
        }

        private void ShowManageRepairCategoriesDialog()
        {
            ShowManageCategoriesCore(
                L10n.Get("title.repair_categories"),
                L10n.Get("title.new_category"),
                L10n.Get("title.rename_category"),
                repository.Categories,
                delegate(string name) { repository.AddRepairCategory(name); },
                delegate(string oldName, string newName)
                {
                    repository.RenameRepairCategory(oldName, newName);
                    if (String.Equals(repairFilterCategoryValue, oldName, StringComparison.OrdinalIgnoreCase))
                        repairFilterCategoryValue = newName.Trim();
                },
                delegate(string name)
                {
                    repository.DeleteRepairCategory(name);
                    if (String.Equals(repairFilterCategoryValue, name, StringComparison.OrdinalIgnoreCase))
                        repairFilterCategoryValue = "Все категории";
                },
                delegate
                {
                    BindGrid(categoriesGrid, repository.Categories, 1);
                    BindGrid(repairsGrid, repository.Repairs, 9);
                    ApplyRepairFilterVisibility();
                });
        }

        private void ShowManageCategoriesCore(
            string title,
            string addTitle,
            string renameTitle,
            List<string[]> sourceRows,
            Action<string> onAdd,
            Action<string, string> onRename,
            Action<string> onDelete,
            Action rebindGrids)
        {
            try
            {
                SyncGridToRepositoryIfLoaded();
            }
            catch (Exception ex)
            {
                ShowError(ex);
                return;
            }
            ShowCategoryManagerDialog(
                title,
                addTitle,
                renameTitle,
                delegate
                {
                    List<string> list = new List<string>();
                    for (int i = 0; i < sourceRows.Count; i++)
                    {
                        string[] c = RecordIds.StripId(sourceRows[i]);
                        if (c.Length > 0 && !String.IsNullOrEmpty(c[0]))
                            list.Add(c[0].Trim());
                    }
                    return list;
                },
                onAdd,
                onRename,
                onDelete,
                delegate
                {
                    suppressDirty = true;
                    try
                    {
                        rebindGrids();
                        RefreshCategoryFilterLists();
                        RefreshSummaryText();
                    }
                    finally
                    {
                        suppressDirty = false;
                    }
                    MarkDirty();
                });
        }

        private void ShowCategoryManagerDialog(
            string title,
            string addTitle,
            string renameTitle,
            Func<List<string>> getCategories,
            Action<string> onAdd,
            Action<string, string> onRename,
            Action<string> onDelete,
            Action onModified)
        {
            using (Form dialog = DesktopTheme.CreateFixedDialog(title, 430, 440, false, DesktopTheme.DialogBg))
            {
                ListBox listBox = new ListBox
                {
                    Left = 14,
                    Top = 14,
                    Width = 270,
                    Height = 360,
                    Font = DesktopTheme.MonoFont,
                    BackColor = Color.White
                };

                Action reloadList = delegate
                {
                    int sel = listBox.SelectedIndex;
                    listBox.Items.Clear();
                    List<string> items = getCategories();
                    for (int i = 0; i < items.Count; i++)
                        listBox.Items.Add(items[i]);
                    if (sel >= 0 && sel < listBox.Items.Count)
                        listBox.SelectedIndex = sel;
                    else if (listBox.Items.Count > 0)
                        listBox.SelectedIndex = 0;
                };

                reloadList();

                Button btnAdd = new Button
                {
                    Text = L10n.Get("button.add"),
                    Left = 296,
                    Top = 14,
                    Width = 104,
                    Height = 32,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = DesktopTheme.NavyActive,
                    ForeColor = Color.White
                };
                btnAdd.Click += delegate
                {
                    string name = PromptText(addTitle, L10n.Get("label.name"), "");
                    if (String.IsNullOrEmpty(name))
                        return;
                    try
                    {
                        onAdd(name);
                        reloadList();
                        onModified();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message, L10n.Get("title.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                Button btnRename = new Button
                {
                    Text = L10n.Get("button.rename"),
                    Left = 296,
                    Top = 54,
                    Width = 104,
                    Height = 32,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.White,
                    ForeColor = DesktopTheme.Navy
                };
                btnRename.Click += delegate
                {
                    if (listBox.SelectedIndex < 0)
                        return;
                    string oldName = listBox.SelectedItem.ToString();
                    string newName = PromptText(renameTitle, L10n.Get("label.new_name"), oldName);
                    if (String.IsNullOrEmpty(newName) || newName == oldName)
                        return;
                    try
                    {
                        onRename(oldName, newName);
                        reloadList();
                        onModified();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message, L10n.Get("title.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                Button btnDelete = new Button
                {
                    Text = L10n.Get("button.delete"),
                    Left = 296,
                    Top = 94,
                    Width = 104,
                    Height = 32,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.White,
                    ForeColor = Color.FromArgb(180, 40, 40)
                };
                btnDelete.Click += delegate
                {
                    if (listBox.SelectedIndex < 0)
                        return;
                    string name = listBox.SelectedItem.ToString();
                    if (MessageBox.Show(
                        L10n.Get("confirm.delete_category_detail"),
                        title,
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question) != DialogResult.Yes)
                        return;
                    try
                    {
                        onDelete(name);
                        reloadList();
                        onModified();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message, L10n.Get("title.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                Button btnClose = new Button
                {
                    Text = L10n.Get("button.close"),
                    Left = 296,
                    Top = 342,
                    Width = 104,
                    Height = 32,
                    DialogResult = DialogResult.OK
                };

                dialog.Controls.AddRange(new Control[] { listBox, btnAdd, btnRename, btnDelete, btnClose });
                dialog.CancelButton = btnClose;
                dialog.ShowDialog(this);
            }
        }

        private void OpenDataIntegrity(object sender, EventArgs e)
        {
            try
            {
                if (String.IsNullOrEmpty(repository.DirectoryPath))
                {
                    MessageBox.Show(this, L10n.Get("error.open_folder_first"), L10n.Get("button.data_integrity"),
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                PullAll();
                DataIntegrity.Report report = DataIntegrity.Check(repository);
                string text = DataIntegrity.Format(report);
                using (Form dialog = new Form())
                {
                    dialog.Text = L10n.Get("button.data_integrity");
                    dialog.Width = 640;
                    dialog.Height = 480;
                    dialog.StartPosition = FormStartPosition.CenterParent;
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
                    FlowLayoutPanel buttons = new FlowLayoutPanel
                    {
                        Dock = DockStyle.Bottom,
                        Height = 40,
                        FlowDirection = FlowDirection.RightToLeft
                    };
                    Button close = new Button { Text = L10n.Get("button.close"), Width = 100 };
                    close.Click += delegate { dialog.Close(); };
                    buttons.Controls.Add(close);
                    if (report.CanSimpleFix)
                    {
                        Button fix = new Button { Text = L10n.Get("button.fix_simple"), Width = 140 };
                        fix.Click += delegate
                        {
                            try
                            {
                                int n = DataIntegrity.ApplySimpleFixes(repository, report);
                                BindAll();
                                MessageBox.Show(dialog,
                                    n > 0 ? (L10n.Get("msg.categories_added") + " ") + n + "." : L10n.Get("integrity.nothing_to_fix"),
                                    L10n.Get("button.data_integrity"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                                dialog.Close();
                            }
                            catch (Exception ex)
                            {
                                ShowError(ex);
                            }
                        };
                        buttons.Controls.Add(fix);
                    }
                    dialog.Controls.Add(box);
                    dialog.Controls.Add(buttons);
                    dialog.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void OpenDuplicates(object sender, EventArgs e)
        {
            try
            {
                if (!String.IsNullOrEmpty(repository.DirectoryPath))
                    PullAll();
            }
            catch (Exception ex)
            {
                ShowError(ex);
                return;
            }

            List<DuplicateFinder.Group> groups = DuplicateFinder.FindAll(repository);
            if (groups.Count == 0)
            {
                MessageBox.Show(this, L10n.Get("msg.no_duplicates"), L10n.Get("button.duplicates"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (Form dialog = DesktopTheme.CreateFixedDialog(L10n.Get("button.duplicates"), 720, 520))
            {
                dialog.ShowIcon = false;

                ListBox list = new ListBox { Left = 12, Top = 12, Width = 680, Height = 400 };
                Button deleteExtras = new Button
                {
                    Text = L10n.Get("button.delete_extra_in_group"),
                    Left = 12,
                    Top = 430,
                    Width = 200
                };
                Button close = new Button { Text = L10n.Get("button.close"), Left = 580, Top = 430, Width = 110 };
                dialog.Controls.Add(list);
                dialog.Controls.Add(deleteExtras);
                dialog.Controls.Add(close);

                List<DuplicateFinder.Group> rowGroup = new List<DuplicateFinder.Group>();
                for (int g = 0; g < groups.Count; g++)
                {
                    DuplicateFinder.Group group = groups[g];
                    list.Items.Add("--- " + group.Title + " · " + group.Reason +
                        " (" + group.Indexes.Count + ") ---");
                    rowGroup.Add(null);
                    for (int i = 0; i < group.Rows.Count; i++)
                    {
                        list.Items.Add((i == 0 ? "  ✓ " : "  · ") +
                            DuplicateFinder.FormatRow(group.Rows[i]));
                        rowGroup.Add(group);
                    }
                }

                deleteExtras.Click += delegate
                {
                    int selected = list.SelectedIndex;
                    if (selected < 0 || selected >= rowGroup.Count || rowGroup[selected] == null)
                    {
                        MessageBox.Show(dialog, L10n.Get("error.select_record_in_group"), L10n.Get("button.duplicates"),
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    DuplicateFinder.Group group = rowGroup[selected];
                    if (MessageBox.Show(dialog,
                        (L10n.Get("button.delete") + " ") + (group.Indexes.Count - 1) +
                        (" " + L10n.Get("dup.confirm_delete_extra_suffix")),
                        L10n.Get("button.duplicates"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                        return;
                    try
                    {
                        DeleteDuplicateExtras(group);
                        BindAll();
                        MarkDirty();
                        dialog.DialogResult = DialogResult.OK;
                        dialog.Close();
                        SetStatus(L10n.Get("msg.extra_dups_deleted_open") + group.Title + ").");
                    }
                    catch (Exception ex)
                    {
                        ShowError(ex);
                    }
                };
                close.Click += delegate { dialog.Close(); };
                dialog.CancelButton = close;
                dialog.ShowDialog(this);
            }
        }

        private void DeleteDuplicateExtras(DuplicateFinder.Group group)
        {
            List<string[]> table = TableForFile(group.FileName);
            if (table == null)
                return;
            List<int> toDelete = new List<int>();
            for (int i = 1; i < group.Indexes.Count; i++)
                toDelete.Add(group.Indexes[i]);
            toDelete.Sort();
            for (int i = toDelete.Count - 1; i >= 0; i--)
            {
                int index = toDelete[i];
                if (index < 0 || index >= table.Count)
                    continue;
                string id = RecordIds.GetId(table[index]);
                if (!String.IsNullOrEmpty(id))
                    repository.NoteDeleted(group.FileName, id);
                table.RemoveAt(index);
            }
        }

        private List<string[]> TableForFile(string fileName)
        {
            if (fileName == "fuel.dat")
                return repository.Fuel;
            if (fileName == "repairs.dat")
                return repository.Repairs;
            if (fileName == KiloLedgerCodec.ExpensesFile)
                return repository.Expenses;
            if (fileName == "utilities.dat")
                return repository.Utilities;
            return null;
        }

        private void GlobalSearchKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                OpenGlobalSearch(sender, e);
            }
        }

        private void OpenGlobalSearch(object sender, EventArgs e)
        {
            string preset = globalSearchBox.ForeColor == Color.Gray ? "" : (globalSearchBox.Text ?? "").Trim();
            using (Form dialog = DesktopTheme.CreateFixedDialog(L10n.Get("title.search_records"), 640, 480))
            {
                dialog.ShowIcon = false;

                TextBox query = new TextBox { Left = 12, Top = 12, Width = 480, Text = preset };
                Button find = new Button { Text = L10n.Get("button.search"), Left = 500, Top = 10, Width = 100 };
                ListBox list = new ListBox { Left = 12, Top = 48, Width = 588, Height = 340 };
                Button open = new Button { Text = L10n.Get("button.open"), Left = 400, Top = 400, Width = 100 };
                Button close = new Button { Text = L10n.Get("button.close"), Left = 510, Top = 400, Width = 90 };
                dialog.Controls.AddRange(new Control[] { query, find, list, open, close });

                List<DesktopSearchHit> hits = new List<DesktopSearchHit>();
                Action run = delegate
                {
                    hits.Clear();
                    list.Items.Clear();
                    string q = (query.Text ?? "").Trim();
                    if (q.Length == 0)
                        return;
                    hits.AddRange(FindDesktopHits(q));
                    for (int i = 0; i < hits.Count; i++)
                        list.Items.Add(hits[i].Label);
                    if (list.Items.Count == 0)
                        list.Items.Add(L10n.Get("search.nothing_found"));
                };
                find.Click += delegate { run(); };
                query.KeyDown += delegate(object s, KeyEventArgs ke)
                {
                    if (ke.KeyCode == Keys.Enter)
                    {
                        ke.Handled = true;
                        ke.SuppressKeyPress = true;
                        run();
                    }
                };
                Action openSelected = delegate
                {
                    int index = list.SelectedIndex;
                    if (index < 0 || index >= hits.Count)
                        return;
                    DesktopSearchHit hit = hits[index];
                    dialog.DialogResult = DialogResult.OK;
                    dialog.Close();
                    JumpToSearchHit(hit);
                };
                open.Click += delegate { openSelected(); };
                list.DoubleClick += delegate { openSelected(); };
                close.Click += delegate { dialog.Close(); };
                dialog.AcceptButton = find;
                dialog.CancelButton = close;
                if (preset.Length > 0)
                    run();
                dialog.ShowDialog(this);
            }
        }

        private sealed class DesktopSearchHit
        {
            public string Tab;
            public string Label;
            public int RowIndex;
            public string Car;
        }

        private List<DesktopSearchHit> FindDesktopHits(string query)
        {
            string q = query.ToLowerInvariant();
            List<DesktopSearchHit> hits = new List<DesktopSearchHit>();
            CollectDesktopHits(hits, L10n.Get("tab.fuel"), fuelGrid, q, delegate(DataGridViewRow row)
            {
                return CellText(row, 6) + " " + CellText(row, 8) + " " + CellText(row, 1);
            });
            CollectDesktopHits(hits, L10n.Get("tab.repairs"), repairsGrid, q, delegate(DataGridViewRow row)
            {
                return CellText(row, 3) + " " + CellText(row, 4) + " " + CellText(row, 5) + " " +
                    CellText(row, 8) + " " + CellText(row, 1);
            });
            CollectDesktopHits(hits, L10n.Get("tab.expenses"), expensesGrid, q, delegate(DataGridViewRow row)
            {
                return CellText(row, 2) + " " + CellText(row, 3) + " " + CellText(row, 5) + " " +
                    CellText(row, 1);
            });
            CollectDesktopHits(hits, L10n.Get("tab.utilities"), utilitiesGrid, q, delegate(DataGridViewRow row)
            {
                StringBuilder sb = new StringBuilder(CellText(row, 0));
                for (int c = 1; c < row.Cells.Count; c++)
                    sb.Append(' ').Append(CellText(row, c));
                return sb.ToString();
            });
            return hits;
        }

        private static void CollectDesktopHits(List<DesktopSearchHit> hits, string tab,
            DataGridView grid, string queryLower, Func<DataGridViewRow, string> haystack)
        {
            for (int i = 0; i < grid.Rows.Count; i++)
            {
                DataGridViewRow row = grid.Rows[i];
                if (row.IsNewRow)
                    continue;
                string text = haystack(row) ?? "";
                if (text.ToLowerInvariant().IndexOf(queryLower, StringComparison.Ordinal) < 0)
                    continue;
                DesktopSearchHit hit = new DesktopSearchHit
                {
                    Tab = tab,
                    RowIndex = i,
                    Car = tab == L10n.Get("tab.utilities") ? "" : CellText(row, 1)
                };
                string date = CellText(row, 0);
                string detail = text.Trim();
                if (detail.Length > 48)
                    detail = detail.Substring(0, 48) + "…";
                hit.Label = tab + " · " + date +
                    (hit.Car.Length > 0 ? " · " + hit.Car : "") + " — " + detail;
                hits.Add(hit);
            }
        }

        private void JumpToSearchHit(DesktopSearchHit hit)
        {
            for (int i = 0; i < tabs.TabPages.Count; i++)
            {
                if (tabs.TabPages[i].Text != hit.Tab)
                    continue;
                tabs.SelectedIndex = i;
                break;
            }
            DataGridView grid = hit.Tab == L10n.Get("tab.fuel") ? fuelGrid
                : hit.Tab == L10n.Get("tab.repairs") ? repairsGrid
                : hit.Tab == L10n.Get("tab.expenses") ? expensesGrid
                : hit.Tab == L10n.Get("tab.utilities") ? utilitiesGrid
                : null;
            if (grid == null || hit.RowIndex < 0 || hit.RowIndex >= grid.Rows.Count)
                return;
            DataGridViewRow row = grid.Rows[hit.RowIndex];
            if (!row.Visible)
                row.Visible = true;
            grid.ClearSelection();
            row.Selected = true;
            if (row.Cells.Count > 0 && row.Cells[0].Visible)
                grid.CurrentCell = row.Cells[0];
            try { grid.FirstDisplayedScrollingRowIndex = hit.RowIndex; } catch { }
            SetStatus((L10n.Get("search.found_colon") + " ") + hit.Label);
        }

        private void SetStatus(string text)
        {
            string raw = text ?? "";
            if (raw.IndexOf('\n') >= 0 || raw.Length > 140)
            {
                lastReportTitle = "KiloLedger";
                lastDetailedReport = raw;
                reportLinkLabel.Text = L10n.Get("button.last_report");
                reportLinkLabel.Visible = true;
            }
            string compact = raw.Replace("\r\n", " · ").Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (compact.Length > 140)
                compact = compact.Substring(0, 137) + "…";
            statusLabel.Text = compact;
        }

        private void SetStatusWithReport(string shortText, string reportTitle, string fullReport)
        {
            lastReportTitle = String.IsNullOrEmpty(reportTitle) ? "KiloLedger" : reportTitle;
            lastDetailedReport = fullReport ?? "";
            reportLinkLabel.Text = L10n.Get("button.last_report");
            reportLinkLabel.Visible = lastDetailedReport.Length > 0;
            SetStatus(shortText);
        }

        private void ShowLastReportDialog()
        {
            if (String.IsNullOrEmpty(lastDetailedReport))
                return;
            using (Form dlg = DesktopTheme.CreateFixedDialog(lastReportTitle, 640, 460))
            {
                dlg.FormBorderStyle = FormBorderStyle.Sizable;
                dlg.MaximizeBox = true;
                TextBox box = new TextBox
                {
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    Dock = DockStyle.Fill,
                    Font = DesktopTheme.MonoSmallFont,
                    BackColor = Color.White,
                    Text = lastDetailedReport
                };
                Panel bottom = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(8) };
                Button close = new Button { Text = L10n.Get("button.close"), Width = 100, Dock = DockStyle.Right, DialogResult = DialogResult.OK };
                bottom.Controls.Add(close);
                dlg.AcceptButton = close;
                dlg.Controls.Add(box);
                dlg.Controls.Add(bottom);
                dlg.ShowDialog(this);
            }
        }

        private void ShowError(Exception ex)
        {
            MessageBox.Show(this, ex.Message, "KiloLedger Desktop", MessageBoxButtons.OK, MessageBoxIcon.Error);
            SetStatus((L10n.Get("label.error_colon") + " ") + ex.Message);
        }

        private static string PickFromList(string title, string[] items)
        {
            using (Form dialog = DesktopTheme.CreateFixedDialog(title, 360, 420))
            {
                ListBox list = new ListBox { Dock = DockStyle.Fill };
                list.Items.AddRange(items);
                if (items.Length > 0)
                    list.SelectedIndex = 0;
                FlowLayoutPanel buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    FlowDirection = FlowDirection.RightToLeft,
                    Height = 40
                };
                Button ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
                Button cancel = new Button { Text = L10n.Get("button.cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
                buttons.Controls.Add(ok);
                buttons.Controls.Add(cancel);
                dialog.Controls.Add(list);
                dialog.Controls.Add(buttons);
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog() != DialogResult.OK || list.SelectedItem == null)
                    return null;
                return Convert.ToString(list.SelectedItem);
            }
        }

        private static string PromptText(string title, string label, string initial)
        {
            using (Form dialog = DesktopTheme.CreateFixedDialog(title, 360, 160))
            {
                Label caption = new Label
                {
                    Text = label,
                    Dock = DockStyle.Top,
                    Height = 24,
                    Padding = new Padding(8, 8, 8, 0)
                };
                TextBox box = new TextBox
                {
                    Dock = DockStyle.Top,
                    Height = 28,
                    Text = initial ?? ""
                };
                FlowLayoutPanel buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    FlowDirection = FlowDirection.RightToLeft,
                    Height = 40
                };
                Button ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
                Button cancel = new Button { Text = L10n.Get("button.cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
                buttons.Controls.Add(ok);
                buttons.Controls.Add(cancel);
                dialog.Controls.Add(buttons);
                dialog.Controls.Add(box);
                dialog.Controls.Add(caption);
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog() != DialogResult.OK)
                    return null;
                string value = (box.Text ?? "").Trim();
                return value.Length == 0 ? null : value;
            }
        }
    }
}
