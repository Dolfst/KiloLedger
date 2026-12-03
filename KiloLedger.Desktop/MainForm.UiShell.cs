using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using KiloLedger.Desktop.Data;
using KiloLedger.Localization;

namespace KiloLedger.Desktop
{
    internal sealed partial class MainForm
    {
        private static string ResolveVersion()
        {
            try
            {
                Version version = Assembly.GetExecutingAssembly().GetName().Version;
                if (version != null)
                    return version.Major + "." + version.Minor + "." + version.Build;
            }
            catch { }
            return AppVersion;
        }

        private static string StartupLanguageFilePath()
        {
            string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(Path.Combine(appDataPath, "KiloLedger"), "language.txt");
        }

        private static string LoadStartupLanguage()
        {
            try
            {
                string path = StartupLanguageFilePath();
                if (!File.Exists(path))
                    return "";
                return (File.ReadAllText(path, Encoding.UTF8) ?? "").Trim().ToLowerInvariant();
            }
            catch
            {
                return "";
            }
        }

        private static void SaveStartupLanguage(string lang)
        {
            try
            {
                if (String.IsNullOrWhiteSpace(lang))
                    return;
                string path = StartupLanguageFilePath();
                string dir = Path.GetDirectoryName(path);
                if (!String.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(path, lang.Trim().ToLowerInvariant(), Encoding.UTF8);
            }
            catch { }
        }

        private static string DownloadsTipFilePath()
        {
            string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(Path.Combine(appDataPath, "KiloLedger"), "downloads_tip_seen.txt");
        }

        private static bool IsInDownloadsFolder(string folderPath)
        {
            if (String.IsNullOrWhiteSpace(folderPath))
                return false;
            try
            {
                string normalized = Path.GetFullPath(folderPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!String.IsNullOrEmpty(profile))
                {
                    string userDownloads = Path.GetFullPath(Path.Combine(profile, "Downloads"))
                        .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (String.Equals(normalized, userDownloads, StringComparison.OrdinalIgnoreCase) ||
                        normalized.StartsWith(userDownloads + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                string[] parts = normalized.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    if (String.Equals(parts[i], "Downloads", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(parts[i], "Загрузки", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private void MaybeWarnRunningFromDownloads()
        {
            try
            {
                string startupDir = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (!IsInDownloadsFolder(startupDir))
                    return;
                string flagPath = DownloadsTipFilePath();
                if (File.Exists(flagPath))
                {
                    string seenPath = (File.ReadAllText(flagPath, Encoding.UTF8) ?? "").Trim();
                    if (String.Equals(seenPath, startupDir, StringComparison.OrdinalIgnoreCase))
                        return;
                }
                MessageBox.Show(this,
                    L10n.Get("msg.downloads_folder_warning"),
                    L10n.Get("title.downloads_folder_warning"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                string dir = Path.GetDirectoryName(flagPath);
                if (!String.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(flagPath, startupDir, Encoding.UTF8);
            }
            catch { }
        }

        private void ShowLanguageSelectionDialog()
        {
            string[] langs = L10n.GetAvailableLanguages();
            if (langs.Length == 0)
            {
                LocalizationManager.Instance.CurrentLanguage = "ru";
                ApplyLanguageToUI();
                return;
            }

            using (Form dialog = DesktopTheme.CreateFixedDialog(L10n.Get("dialog.language"), 360, 145, true))
            {
                Label promptLbl = new Label
                {
                    Text = L10n.Get("title.language_selection"),
                    Left = 18,
                    Top = 16,
                    Width = 324,
                    ForeColor = DesktopTheme.Navy
                };

                ComboBox langCombo = new ComboBox
                {
                    Left = 18,
                    Top = 42,
                    Width = 324,
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                foreach (string lang in langs)
                    langCombo.Items.Add(L10n.GetLanguageDisplayName(lang) + " (" + lang + ")");
                if (langCombo.Items.Count > 0)
                    langCombo.SelectedIndex = 0;

                Button btnOk = DesktopTheme.MakeAccentButton("button.save", null);
                btnOk.Text = L10n.Get("button.save");
                btnOk.DialogResult = DialogResult.OK;
                btnOk.AutoSize = false;
                btnOk.Width = 104;
                btnOk.Height = 32;
                btnOk.Left = 140;
                btnOk.Top = 92;

                Button btnCancel = DesktopTheme.MakeButton("button.cancel", null);
                btnCancel.DialogResult = DialogResult.Cancel;
                btnCancel.AutoSize = false;
                btnCancel.Width = 90;
                btnCancel.Height = 32;
                btnCancel.Left = 252;
                btnCancel.Top = 92;

                dialog.AcceptButton = btnOk;
                dialog.CancelButton = btnCancel;
                dialog.Controls.AddRange(new Control[] { promptLbl, langCombo, btnOk, btnCancel });

                string selectedLang = "ru";
                if (dialog.ShowDialog() == DialogResult.OK &&
                    langCombo.SelectedIndex >= 0 &&
                    langCombo.SelectedIndex < langs.Length)
                {
                    selectedLang = langs[langCombo.SelectedIndex];
                }
                LocalizationManager.Instance.CurrentLanguage = selectedLang;
                SaveStartupLanguage(selectedLang);
                repository.Settings = ToSettings.SetLanguage(repository.Settings, selectedLang);
                if (!String.IsNullOrEmpty(repository.DirectoryPath))
                    repository.Save();
                ApplyLanguageToUI();
            }
        }

        private void SaveLanguage(object sender, EventArgs e)
        {
            try
            {
                string lang = languageBox.Text ?? "ru";
                LocalizationManager.SetLanguage(lang);
                SaveStartupLanguage(lang);
                if (!String.IsNullOrEmpty(repository.DirectoryPath))
                {
                    repository.Settings = ToSettings.SetLanguage(repository.Settings, lang);
                    repository.Save();
                    dirty = false;
                    UpdateSaveDirtyVisual();
                }
                ApplyLanguageToUI();
                SetStatus(L10n.Get("label.language_colon") + " " + L10n.GetLanguageDisplayName(lang));
                RefreshSummaryText();
                MessageBox.Show(this,
                    L10n.Get("msg.language_changed_to") + " " + L10n.GetLanguageDisplayName(lang),
                    L10n.Get("label.language"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, L10n.Get("label.language"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>
        /// Применить текущий язык ко всем элементам интерфейса без перезапуска приложения.
        /// </summary>
        private void ApplyLanguageToUI()
        {
            Text = "KiloLedger " + ResolveVersion();
            statusLabel.Text = L10n.Get("hint.open_folder_or_zip");
            reportLinkLabel.Text = L10n.Get("button.last_report");
            if (String.IsNullOrEmpty(repository.DirectoryPath))
                pathBox.Text = L10n.Get("hint.open_folder_or_zip");
            if (globalSearchBox.ForeColor == Color.Gray)
                globalSearchBox.Text = L10n.Get("button.search_ellipsis");
            summaryTab.Text = L10n.Get("tab.summary");
            settingsTab.Text = L10n.Get("tab.settings");

            foreach (Control ctrl in headerActions)
            {
                if (ctrl is Button btn && btn.Tag is string key)
                {
                    if (btn == quickFuelButton)
                        btn.Text = "+ " + L10n.Get(key);
                    else if (key.StartsWith("menu.", StringComparison.Ordinal))
                        btn.Text = L10n.Get(key) + " ▾";
                    else
                        btn.Text = L10n.Get(key);
                }
            }

            foreach (ToolStripMenuItem item in localizableMenuItems)
            {
                if (item.Tag is string mKey)
                    item.Text = L10n.Get(mKey);
            }

            foreach (Button navBtn in navButtons)
            {
                if (navBtn.Tag is string nKey)
                    navBtn.Text = L10n.Get(nKey);
            }

            foreach (Control ctrl in intervalRow.Controls)
            {
                if (ctrl is Button btn3 && btn3.Tag is string key3)
                    btn3.Text = L10n.Get(key3);
            }

            foreach (Control ctrl in settingsLocalizable)
            {
                if (ctrl.Tag is string sKey)
                    ctrl.Text = L10n.Get(sKey);
            }

            UpdateFilterBarButtons(fuelGrid);
            UpdateFilterBarButtons(repairsGrid);
            UpdateFilterBarButtons(expensesGrid);
            UpdateFilterBarButtons(utilitiesGrid);
            UpdateGridHeadersLanguage();

            foreach (TabPage page in tabs.TabPages)
            {
                if (page.Tag is string tabKey)
                    page.Text = L10n.Get(tabKey);
            }

            SyncSidebarSelection();
            summaryChart.Invalidate();
            languageBox.Text = LocalizationManager.Instance.CurrentLanguage;
        }

        private void UpdateGridHeadersLanguage()
        {
            if (carsGrid.Columns.Count >= 6)
            {
                carsGrid.Columns[0].HeaderText = L10n.Get("label.vehicle");
                carsGrid.Columns[1].HeaderText = L10n.Get("label.year");
                carsGrid.Columns[2].HeaderText = L10n.Get("label.plate");
                carsGrid.Columns[3].HeaderText = "VIN";
                carsGrid.Columns[4].HeaderText = L10n.Get("label.tank_l");
                carsGrid.Columns[5].HeaderText = L10n.Get("label.note");
            }
            if (fuelGrid.Columns.Count >= 10)
            {
                fuelGrid.Columns[0].HeaderText = L10n.Get("label.date");
                fuelGrid.Columns[1].HeaderText = L10n.Get("label.vehicle");
                fuelGrid.Columns[2].HeaderText = L10n.Get("label.odometer_km");
                fuelGrid.Columns[3].HeaderText = L10n.Get("label.liters");
                fuelGrid.Columns[4].HeaderText = (L10n.Get("label.amount_comma") + " ") + Cur();
                fuelGrid.Columns[5].HeaderText = L10n.Get("label.price_per_l");
                fuelGrid.Columns[6].HeaderText = L10n.Get("label.comment");
                fuelGrid.Columns[7].HeaderText = L10n.Get("label.full_tank");
                fuelGrid.Columns[8].HeaderText = L10n.Get("label.purpose");
                fuelGrid.Columns[9].HeaderText = L10n.Get("label.station_brand");
            }
            if (repairsGrid.Columns.Count >= 9)
            {
                repairsGrid.Columns[0].HeaderText = L10n.Get("label.date");
                repairsGrid.Columns[1].HeaderText = L10n.Get("label.vehicle");
                repairsGrid.Columns[2].HeaderText = L10n.Get("label.odometer_km");
                repairsGrid.Columns[3].HeaderText = L10n.Get("label.category");
                repairsGrid.Columns[4].HeaderText = L10n.Get("label.product");
                repairsGrid.Columns[5].HeaderText = L10n.Get("label.description");
                repairsGrid.Columns[6].HeaderText = L10n.Get("label.qty_short");
                repairsGrid.Columns[7].HeaderText = (L10n.Get("label.amount_comma") + " ") + Cur();
                repairsGrid.Columns[8].HeaderText = L10n.Get("label.comment");
            }
            if (expensesGrid.Columns.Count >= 6)
            {
                expensesGrid.Columns[0].HeaderText = L10n.Get("label.date");
                expensesGrid.Columns[1].HeaderText = L10n.Get("label.vehicle");
                expensesGrid.Columns[2].HeaderText = L10n.Get("label.category");
                expensesGrid.Columns[3].HeaderText = L10n.Get("label.name");
                expensesGrid.Columns[4].HeaderText = (L10n.Get("label.amount_comma") + " ") + Cur();
                expensesGrid.Columns[5].HeaderText = L10n.Get("label.comment");
            }
            if (utilitiesGrid.Columns.Count >= 1 + KiloLedgerCodec.UtilityLabels.Length)
            {
                utilitiesGrid.Columns[0].HeaderText = L10n.Get("label.month");
                for (int i = 0; i < KiloLedgerCodec.UtilityLabels.Length; i++)
                    utilitiesGrid.Columns[i + 1].HeaderText = KiloLedgerCodec.GetUtilityLabel(i);
            }
            if (categoriesGrid.Columns.Count >= 1)
                categoriesGrid.Columns[0].HeaderText = L10n.Get("label.category");
            if (expenseCategoriesGrid.Columns.Count >= 1)
                expenseCategoriesGrid.Columns[0].HeaderText = L10n.Get("label.category");
        }

        private static void UpdateFilterBarButtons(DataGridView grid)
        {
            if (grid == null || grid.Parent == null)
                return;
            foreach (Control ctrl in grid.Parent.Controls)
            {
                if (ctrl is FlowLayoutPanel bar)
                {
                    foreach (Control c in bar.Controls)
                    {
                        if (c is Button b && b.Tag is string key)
                            b.Text = L10n.Get(key);
                        else if (c is Label l && l.Tag is string lKey)
                            l.Text = L10n.Get(lKey);
                    }
                }
            }
        }

        private static TabPage WrapGrid(string locKey, DataGridView grid)
        {
            TabPage page = new TabPage(L10n.Get(locKey))
            {
                Tag = locKey,
                BackColor = DesktopTheme.SurfaceBg
            };
            Panel card = DesktopTheme.CreateBorderedCard(new Padding(1), new Padding(0));
            card.Dock = DockStyle.Fill;
            card.Controls.Add(grid);
            page.Controls.Add(card);
            return page;
        }

        private static TabPage WrapFilteredGrid(string locKey, DataGridView grid, Control filterBar, Control contextBar = null)
        {
            TabPage page = new TabPage(L10n.Get(locKey))
            {
                Tag = locKey,
                BackColor = DesktopTheme.SurfaceBg
            };
            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = contextBar != null ? 3 : 2,
                Padding = new Padding(1),
                BackColor = Color.White
            };
            DesktopTheme.AttachBorderPaint(layout, DesktopTheme.CardBorder);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            if (contextBar != null)
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            filterBar.Dock = DockStyle.Fill;
            layout.Controls.Add(filterBar, 0, 0);
            if (contextBar != null)
            {
                contextBar.Dock = DockStyle.Fill;
                layout.Controls.Add(contextBar, 0, 1);
                grid.Dock = DockStyle.Fill;
                layout.Controls.Add(grid, 0, 2);
            }
            else
            {
                grid.Dock = DockStyle.Fill;
                layout.Controls.Add(grid, 0, 1);
            }
            page.Controls.Add(layout);
            return page;
        }

        private FlowLayoutPanel BuildFuelContextBar()
        {
            FlowLayoutPanel bar = DesktopTheme.CreateContextStrip();
            bar.Controls.Add(DesktopTheme.MakeButton("button.apply_template", ApplyTemplateToActiveGrid));
            bar.Controls.Add(DesktopTheme.MakeButton("button.save_template", SaveActiveRowAsTemplate));
            bar.Controls.Add(DesktopTheme.MakeButton("button.attach_receipt", AttachReceiptPhoto));
            bar.Controls.Add(DesktopTheme.MakeButton("button.delete_receipt", DeleteReceiptPhoto));
            bar.Controls.Add(DesktopTheme.MakeButton("button.trip", OpenTripEntry));
            bar.Controls.Add(DesktopTheme.MakeButton("button.trip_report", ShowTripReport));
            return bar;
        }

        private FlowLayoutPanel BuildRecordContextBar()
        {
            FlowLayoutPanel bar = DesktopTheme.CreateContextStrip();
            bar.Controls.Add(DesktopTheme.MakeButton("tab.categories", ManageCategoriesFromContextBar));
            bar.Controls.Add(DesktopTheme.MakeButton("button.apply_template", ApplyTemplateToActiveGrid));
            bar.Controls.Add(DesktopTheme.MakeButton("button.save_template", SaveActiveRowAsTemplate));
            bar.Controls.Add(DesktopTheme.MakeButton("button.attach_receipt", AttachReceiptPhoto));
            bar.Controls.Add(DesktopTheme.MakeButton("button.delete_receipt", DeleteReceiptPhoto));
            return bar;
        }

        private void ManageCategoriesFromContextBar(object sender, EventArgs e)
        {
            if (tabs.SelectedTab != null && String.Equals(tabs.SelectedTab.Tag as string, "tab.expenses", StringComparison.OrdinalIgnoreCase))
                ShowManageExpenseCategoriesDialog();
            else
                ShowManageRepairCategoriesDialog();
        }

        private ToolStripMenuItem MakeMenuItem(string locKey, EventHandler click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(L10n.Get(locKey))
            {
                Tag = locKey
            };
            item.Click += click;
            localizableMenuItems.Add(item);
            return item;
        }

        private void BuildSidebarNavItems()
        {
            navList.Controls.Clear();
            navButtons.Clear();
            for (int i = 0; i < tabs.TabPages.Count; i++)
            {
                TabPage page = tabs.TabPages[i];
                if (i == tabs.TabPages.Count - 2)
                {
                    Panel sep = new Panel
                    {
                        Width = 180,
                        Height = 1,
                        Margin = new Padding(16, 8, 16, 8),
                        BackColor = DesktopTheme.NavyDivider
                    };
                    navList.Controls.Add(sep);
                }
                int idx = i;
                string key = page.Tag as string;
                Button navBtn = new Button
                {
                    Text = page.Text,
                    Width = 212,
                    Height = 38,
                    Margin = new Padding(0, 1, 0, 1),
                    Padding = new Padding(18, 0, 12, 0),
                    TextAlign = ContentAlignment.MiddleLeft,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = DesktopTheme.Navy,
                    ForeColor = DesktopTheme.NavMutedText,
                    Font = DesktopTheme.NavFont,
                    Cursor = Cursors.Hand,
                    Tag = key
                };
                navBtn.FlatAppearance.BorderSize = 0;
                navBtn.FlatAppearance.MouseOverBackColor = DesktopTheme.NavyActive;
                navBtn.Paint += delegate(object s, PaintEventArgs pe)
                {
                    if (tabs.SelectedIndex == idx)
                    {
                        using (SolidBrush b = new SolidBrush(DesktopTheme.AccentRed))
                            pe.Graphics.FillRectangle(b, 0, 4, 4, navBtn.Height - 8);
                    }
                };
                navBtn.Click += delegate
                {
                    tabs.SelectedIndex = idx;
                };
                navButtons.Add(navBtn);
                navList.Controls.Add(navBtn);
            }
        }

        private void SyncSidebarSelection()
        {
            int selected = tabs.SelectedIndex;
            for (int i = 0; i < navButtons.Count; i++)
            {
                bool active = (i == selected);
                Button btn = navButtons[i];
                btn.BackColor = active ? DesktopTheme.NavyActive : DesktopTheme.Navy;
                btn.ForeColor = active ? Color.White : DesktopTheme.NavText;
                btn.Font = active ? DesktopTheme.NavBoldFont : DesktopTheme.NavFont;
                btn.Invalidate();
            }
            if (selected >= 0 && selected < tabs.TabPages.Count)
                sectionTitleLabel.Text = tabs.TabPages[selected].Text;
        }

        private void UpdateSaveDirtyVisual()
        {
            if (saveButton == null)
                return;
            if (dirty)
            {
                saveButton.BackColor = Color.FromArgb(254, 242, 242);
                saveButton.ForeColor = Color.FromArgb(185, 28, 28);
                saveButton.FlatAppearance.BorderColor = Color.FromArgb(220, 38, 38);
            }
            else
            {
                saveButton.BackColor = DesktopTheme.ControlBg;
                saveButton.ForeColor = DesktopTheme.Navy;
                saveButton.FlatAppearance.BorderColor = DesktopTheme.ControlBorder;
            }
        }

        private Label MakeSettingsLabel(string locKey)
        {
            Label lbl = new Label
            {
                Text = L10n.Get(locKey),
                AutoSize = true,
                Padding = new Padding(0, 7, 4, 0),
                ForeColor = DesktopTheme.MutedText,
                Tag = locKey
            };
            settingsLocalizable.Add(lbl);
            return lbl;
        }

        private Button MakeSettingsButton(string locKey, EventHandler click)
        {
            Button btn = DesktopTheme.MakeButton(locKey, click);
            settingsLocalizable.Add(btn);
            return btn;
        }

        private Control MakeSettingsCard(string titleKey, Control content)
        {
            TableLayoutPanel card = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Color.White,
                Padding = new Padding(16, 12, 16, 14),
                Margin = new Padding(0, 0, 0, 12)
            };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, 10F));
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            DesktopTheme.AttachBorderPaint(card, DesktopTheme.CardBorder);

            Label header = new Label
            {
                Text = L10n.Get(titleKey),
                Font = DesktopTheme.CardHeaderFont,
                ForeColor = DesktopTheme.Navy,
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 4),
                Tag = titleKey
            };
            settingsLocalizable.Add(header);

            Panel divider = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = DesktopTheme.SubtleBorder,
                Margin = new Padding(0, 4, 0, 5)
            };

            content.Dock = DockStyle.Fill;
            content.Margin = new Padding(0);
            card.Controls.Add(header, 0, 0);
            card.Controls.Add(divider, 0, 1);
            card.Controls.Add(content, 0, 2);
            return card;
        }

        private static FlowLayoutPanel CreateSettingsFlowBody()
        {
            return new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Padding = new Padding(0, 2, 0, 0),
                Margin = new Padding(0),
                BackColor = Color.White
            };
        }
    }
}
