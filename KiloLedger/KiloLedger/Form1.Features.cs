using KiloLedger.Localization;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace CarExpenses
{
    public partial class Form1
    {
        private void ShowCars(object sender, EventArgs e)
        {
            screenType = "cars";
            homeCarLabel = null;
            homeLogoPanel = null;
            homeButtonsPanel = null;
            screenHeading = null;
            summaryBox = null;
            homeButtons = null;
            Controls.Clear();
            Text = L10n.Get("tab.vehicles");
            screenHeading = new Label();
            screenHeading.Text = (L10n.Get("label.current_car_colon") + " ") + currentCar;
            StyleHeading(screenHeading);
            Controls.Add(screenHeading);

            recordList = new ListBox();
            recordList.BackColor = Color.White;
            recordList.ForeColor = Color.FromArgb(35, 51, 70);
            Controls.Add(recordList);
            string[] cars;
            try
            {
                cars = DataStore.LoadCarNames().ToArray();
            }
            catch (Exception ex)
            {
                MessageBox.Show((L10n.Get("error.read_cars_failed") + " ") + ex.Message, L10n.Get("title.error"));
                ShowHome();
                return;
            }
            for (int i = 0; i < cars.Length; i++)
            {
                recordList.Items.Add(cars[i]);
                if (cars[i] == currentCar)
                    recordList.SelectedIndex = i;
            }

            MainMenu menu = new MainMenu();
            MenuItem actions = CreateMenuItem(L10n.Get("menu.actions"));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.choose"), new EventHandler(SelectCar)));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.add"), new EventHandler(AddCar)));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("title.properties"), new EventHandler(EditCarPassportFromList)));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("label.favorite"), new EventHandler(SetFavoriteCarFromMenu)));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.rename"), new EventHandler(RenameCar)));
            actions.MenuItems.Add(CreateMenuItem(L10n.Get("button.delete"), new EventHandler(DeleteCar)));
            menu.MenuItems.Add(actions);
            menu.MenuItems.Add(CreateMenuItem(L10n.Get("button.back"), new EventHandler(ShowHomeFromMenu)));
            Menu = menu;
            LayoutScreen();
        }

        private void EditCarPassport(object sender, EventArgs e)
        {
            EditCarPassportFor(currentCar);
        }

        private void EditCarPassportFromList(object sender, EventArgs e)
        {
            if (recordList == null || recordList.SelectedIndex < 0)
            {
                MessageBox.Show(L10n.Get("error.choose_car"), L10n.Get("title.accounting"));
                return;
            }
            EditCarPassportFor(recordList.SelectedItem.ToString());
        }

        private void EditCarPassportFor(string carName)
        {
            CarPassport meta = CarsMeta.Get(carName);
            EntryField[] fields = new EntryField[]
            {
                new EntryField(L10n.Get("label.year"), meta.Year, "text", false),
                new EntryField(L10n.Get("label.plate"), meta.Plate, "text", false),
                new EntryField("VIN", meta.Vin, "text", false),
                new EntryField(L10n.Get("label.tank_capacity_l"), meta.TankLiters, "number", false),
                new EntryField(L10n.Get("label.note"), meta.Note, "text", false)
            };
            using (EntryEditorForm editor = new EntryEditorForm((L10n.Get("title.properties_dot") + " ") + carName, fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                meta.CarName = carName;
                meta.Year = editor.Values[0];
                meta.Plate = editor.Values[1];
                meta.Vin = editor.Values[2];
                meta.TankLiters = editor.Values[3];
                meta.Note = editor.Values[4];
                if (!TrySave(delegate { CarsMeta.Upsert(meta); }))
                    return;
            }
            if (screenType == "cars")
                ShowCars(null, EventArgs.Empty);
            else
                ShowHome();
        }

        private void ShowCarTimeline(object sender, EventArgs e)
        {
            try
            {
                string text = CarTimeline.FormatList(currentCar);
                screenType = "timeline";
                homeCarLabel = null;
                homeLogoPanel = null;
                homeButtonsPanel = null;
                screenHeading = null;
                recordList = null;
                homeButtons = null;
                Controls.Clear();
                Text = L10n.Get("label.timeline");
                screenHeading = new Label();
                screenHeading.Text = (L10n.Get("title.timeline_dot") + " ") + currentCar + CarsMeta.HeaderSuffix(currentCar);
                StyleHeading(screenHeading);
                Controls.Add(screenHeading);
                summaryBox = new TextBox();
                summaryBox.Multiline = true;
                summaryBox.ReadOnly = true;
                summaryBox.ScrollBars = ScrollBars.Vertical;
                summaryBox.BackColor = Color.FromArgb(245, 248, 251);
                summaryBox.ForeColor = Color.FromArgb(35, 51, 70);
                summaryBox.Text = text;
                Controls.Add(summaryBox);
                MainMenu menu = new MainMenu();
                menu.MenuItems.Add(CreateMenuItem(L10n.Get("button.back"), new EventHandler(ShowHomeFromMenu)));
                Menu = menu;
                LayoutScreen();
            }
            catch (Exception ex)
            {
                MessageBox.Show((L10n.Get("error.build_timeline_failed") + " ") + ex.Message, L10n.Get("title.error"));
            }
        }

        private void SelectCar(object sender, EventArgs e)
        {
            if (recordList.SelectedIndex < 0)
            {
                MessageBox.Show(L10n.Get("error.choose_car"), L10n.Get("title.accounting"));
                return;
            }
            currentCar = recordList.SelectedItem.ToString();
            ShowCars(sender, e);
        }

        private void AddCar(object sender, EventArgs e)
        {
            EntryField[] fields = new EntryField[]
            {
                new EntryField(L10n.Get("label.car_name"), "", "text", true)
            };
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.add_car"), fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string name = editor.Values[0].Trim();
                if (!TrySave(delegate { DataStore.AddCar(name); }))
                    return;
                currentCar = name;
            }
            ShowCars(sender, e);
        }

        private void RenameCar(object sender, EventArgs e)
        {
            if (recordList.SelectedIndex < 0)
            {
                MessageBox.Show(L10n.Get("error.choose_car"), L10n.Get("title.accounting"));
                return;
            }
            string oldName = recordList.SelectedItem.ToString();
            EntryField[] fields = new EntryField[]
            {
                new EntryField(L10n.Get("label.new_name"), oldName, "text", true)
            };
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.rename_car"), fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string newName = editor.Values[0].Trim();
                if (!TrySave(delegate { DataStore.RenameCar(oldName, newName); }))
                    return;
                if (currentCar == oldName)
                    currentCar = newName;
            }
            ShowCars(sender, e);
        }

        private void DeleteCar(object sender, EventArgs e)
        {
            if (recordList.SelectedIndex < 0)
            {
                MessageBox.Show(L10n.Get("error.choose_car"), L10n.Get("title.accounting"));
                return;
            }
            string name = recordList.SelectedItem.ToString();
            if (!TrySave(delegate { DataStore.DeleteCar(name); }))
                return;
            if (currentCar == name)
                currentCar = DataStore.LoadCarNames()[0];
            ShowCars(sender, e);
        }

        private void SetFavoriteCarFromMenu(object sender, EventArgs e)
        {
            string name = currentCar;
            if (recordList != null && recordList.SelectedItem != null && screenType == "cars")
                name = recordList.SelectedItem.ToString();
            if (name == null || name.Length == 0)
            {
                MessageBox.Show(L10n.Get("error.choose_car"), L10n.Get("label.car_short"));
                return;
            }
            if (!TrySave(delegate { ToSettings.SetDefaultCar(name); }))
                return;
            currentCar = name;
            MessageBox.Show((L10n.Get("label.favorite_car_colon") + " ") + name, L10n.Get("label.car_short"));
        }

        private void EditToIntervals(object sender, EventArgs e)
        {
            ToIntervals values = ToSettings.Load();
            EntryField[] fields = new EntryField[]
            {
                new EntryField(L10n.Get("label.oil_interval_km"), values.OilInterval.ToString(CultureInfo.InvariantCulture), "number", true),
                new EntryField(L10n.Get("label.oil_warn_km"), values.OilWarn.ToString(CultureInfo.InvariantCulture), "number", true),
                new EntryField(L10n.Get("label.belt_interval_km"), values.BeltInterval.ToString(CultureInfo.InvariantCulture), "number", true),
                new EntryField(L10n.Get("label.belt_warn_km"), values.BeltWarn.ToString(CultureInfo.InvariantCulture), "number", true)
            };
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("label.service_intervals"), fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string[] raw = editor.Values;
                decimal oilInterval, oilWarn, beltInterval, beltWarn;
                if (!DataStore.TryNumber(raw[0], out oilInterval) || oilInterval <= 0 ||
                    !DataStore.TryNumber(raw[1], out oilWarn) || oilWarn <= 0 ||
                    !DataStore.TryNumber(raw[2], out beltInterval) || beltInterval <= 0 ||
                    !DataStore.TryNumber(raw[3], out beltWarn) || beltWarn <= 0)
                {
                    MessageBox.Show(L10n.Get("error.enter_positive_numbers"), L10n.Get("label.service_intervals"));
                    return;
                }
                values.OilInterval = oilInterval;
                values.OilWarn = oilWarn;
                values.BeltInterval = beltInterval;
                values.BeltWarn = beltWarn;
                if (!TrySave(delegate { ToSettings.Save(values); }))
                    return;
                MessageBox.Show(L10n.Get("msg.intervals_saved"), L10n.Get("label.service_intervals"));
            }
        }

        private void EditCurrency(object sender, EventArgs e)
        {
            string current = ToSettings.GetCurrency();
            EntryField[] fields = new EntryField[]
            {
                new EntryField(L10n.Get("label.currency_examples"), current, "text", true)
            };
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("label.currency"), fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                try
                {
                    if (!TrySave(delegate { ToSettings.SetCurrency(editor.Values[0]); }))
                        return;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, L10n.Get("label.currency"));
                    return;
                }
                MessageBox.Show((L10n.Get("msg.currency_colon") + " ") + ToSettings.GetCurrency() +
                    L10n.Get("msg.currency_no_recalc"), L10n.Get("label.currency"));
                if (summaryBox != null)
                    summaryBox.Text = BuildSummary();
            }
        }

        private void EditLanguage(object sender, EventArgs e)
        {
            string current = ToSettings.GetLanguage();
            string[] languages = L10n.GetAvailableLanguages();
            List<string> labels = new List<string>();
            string currentLabel = "";
            for (int i = 0; i < languages.Length; i++)
            {
                string item = L10n.GetLanguageDisplayName(languages[i]) + " (" + languages[i] + ")";
                labels.Add(item);
                if (languages[i] == current)
                    currentLabel = item;
            }
            if (currentLabel.Length == 0 && labels.Count > 0)
                currentLabel = labels[0];

            EntryField[] fields = new EntryField[]
            {
                new EntryField(L10n.Get("label.language_colon"), currentLabel, labels.ToArray(), true)
            };
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.language_selection"), fields))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                int selectedIndex = labels.IndexOf(editor.Values[0]);
                if (selectedIndex < 0) selectedIndex = 0;
                string selected = languages[selectedIndex];
                try
                {
                    if (!TrySave(delegate { ToSettings.SetLanguage(selected); }))
                        return;
                    LocalizationManager.SetLanguage(selected);
                    ShowHome();
                    MessageBox.Show(L10n.Get("msg.language_changed_to") + " " + L10n.GetLanguageDisplayName(selected),
                        L10n.Get("label.language"));
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, L10n.Get("label.language"));
                }
            }
        }

        private void ShowTemplatesForType(string type)
        {
            List<RecordTemplate> list = RecordTemplates.ListByType(type);
            StringBuilder sb = new StringBuilder();
            sb.Append((L10n.Get("title.templates_dot") + " ")).Append(RecordTemplates.TypeLabelRu(type));
            sb.Append("\r\n\r\n");
            if (list.Count == 0)
                sb.Append((L10n.Get("msg.no_templates_yet") + "\r\n"));
            else
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append("\r\n");
                    sb.Append(i + 1).Append(". ").Append(list[i].Name);
                }
            }

            string addAction = L10n.Get("title.add_from_template");
            string saveAction = L10n.Get("button.save_current_as_template");
            string deleteAction = L10n.Get("button.delete_template");
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("label.templates"),
                new EntryField[] {
                    new EntryField(L10n.Get("label.action"), addAction,
                        new string[] { addAction, saveAction, deleteAction }, true),
                    new EntryField(L10n.Get("label.number_or_name"), list.Count > 0 ? list[0].Name : "", "text", false)
                }))
            {
                MessageBox.Show(sb.ToString(), L10n.Get("label.templates"));
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string action = editor.Values[0];
                string name = editor.Values[1] == null ? "" : editor.Values[1].Trim();
                if (action == deleteAction || action == "Удалить шаблон")
                {
                    if (name.Length == 0)
                    {
                        MessageBox.Show(L10n.Get("error.specify_template_name"), L10n.Get("label.templates"));
                        return;
                    }
                    if (!TrySave(delegate { RecordTemplates.Delete(type, name); }))
                        return;
                    MessageBox.Show((L10n.Get("msg.deleted_colon") + " ") + name, L10n.Get("label.templates"));
                    return;
                }
                if (action == saveAction || action == "Сохранить текущую как шаблон")
                {
                    PromptSaveTemplate(type);
                    return;
                }
                RecordTemplate chosen = null;
                for (int i = 0; i < list.Count; i++)
                    if (String.Compare(list[i].Name, name, true, CultureInfo.InvariantCulture) == 0)
                        chosen = list[i];
                if (chosen == null && list.Count > 0 && name.Length == 0)
                    chosen = list[0];
                if (chosen == null)
                {
                    MessageBox.Show(L10n.Get("error.template_not_found"), L10n.Get("label.templates"));
                    return;
                }
                ApplyTemplate(chosen);
            }
        }

        private void PromptSaveTemplate(string type)
        {
            if (type == RecordTemplates.TypeFuel)
                SaveFuelAsTemplate();
            else if (type == RecordTemplates.TypeRepair)
                SaveRepairAsTemplate();
            else
                SaveExpenseAsTemplate();
        }

        private static EntryField[] PrependTemplateNameField(EntryField[] fields)
        {
            EntryField[] withName = new EntryField[fields.Length + 1];
            withName[0] = new EntryField(L10n.Get("label.template_name"), "", "text", true);
            for (int i = 0; i < fields.Length; i++)
                withName[i + 1] = fields[i];
            return withName;
        }

        private void SaveFuelAsTemplate()
        {
            string[] cars = DataStore.LoadCarNames().ToArray();
            EntryField[] payloadFields = new EntryField[]
            {
                new EntryField(L10n.Get("label.vehicle"), currentCar, cars, true),
                new EntryField(L10n.Get("label.odometer_km"), LastCarMileage(currentCar), "number", false),
                new EntryField(L10n.Get("label.liters"), "", "number", false),
                new EntryField(L10n.Get("label.cost"), "", "number", false),
                new EntryField(L10n.Get("label.price_per_liter"), LastFuelPricePerLiter(currentCar), "number", false),
                new EntryField(L10n.Get("label.comment"), "", "text", false),
                new EntryField(L10n.Get("label.full_tank_10"), "1", "text", false),
                new EntryField(L10n.Get("label.purpose"), "", "text", false),
                EntryField.Suggest(L10n.Get("label.station_brand"), "", StationOptions(""), false)
            };
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.fuel_template"),
                PrependTemplateNameField(payloadFields)))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string[] v = editor.Values;
                RecordTemplate item = new RecordTemplate();
                item.Type = RecordTemplates.TypeFuel;
                item.Name = v[0];
                item.Payload = new string[] { v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9] };
                if (!TrySave(delegate { RecordTemplates.Upsert(item); }))
                    return;
                MessageBox.Show(L10n.Get("msg.template_saved"), L10n.Get("label.templates"));
            }
        }

        private void SaveRepairAsTemplate()
        {
            string[] cars = DataStore.LoadCarNames().ToArray();
            string[] cats = DataStore.LoadRepairCategories();
            EntryField[] payloadFields = new EntryField[]
            {
                new EntryField(L10n.Get("label.vehicle"), currentCar, cars, true),
                new EntryField(L10n.Get("label.odometer_km"), LastCarMileage(currentCar), "number", false),
                new EntryField(L10n.Get("label.category"), cats.Length > 0 ? cats[0] : "", cats, true),
                new EntryField(L10n.Get("label.product"), "", "text", false),
                new EntryField(L10n.Get("label.item_name"), "", "text", false),
                new EntryField(L10n.Get("label.qty_short"), "1", "number", false),
                new EntryField(L10n.Get("label.amount"), "", "number", false),
                new EntryField(L10n.Get("label.comment"), "", "text", false)
            };
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.repair_template"),
                PrependTemplateNameField(payloadFields)))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string[] v = editor.Values;
                RecordTemplate item = new RecordTemplate();
                item.Type = RecordTemplates.TypeRepair;
                item.Name = v[0];
                item.Payload = new string[] { v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8] };
                if (!TrySave(delegate { RecordTemplates.Upsert(item); }))
                    return;
                MessageBox.Show(L10n.Get("msg.template_saved"), L10n.Get("label.templates"));
            }
        }

        private void SaveExpenseAsTemplate()
        {
            string[] cars = DataStore.LoadCarNames().ToArray();
            string[] cats = DataStore.LoadExpenseCategories();
            EntryField[] payloadFields = new EntryField[]
            {
                new EntryField(L10n.Get("label.vehicle"), currentCar, cars, true),
                new EntryField(L10n.Get("label.category"), cats.Length > 0 ? cats[0] : "", cats, true),
                new EntryField(L10n.Get("label.name"), "", "text", false),
                new EntryField(L10n.Get("label.amount"), "", "number", false),
                new EntryField(L10n.Get("label.comment"), "", "text", false)
            };
            using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.expense_template"),
                PrependTemplateNameField(payloadFields)))
            {
                if (editor.ShowDialog() != DialogResult.OK)
                    return;
                string[] v = editor.Values;
                RecordTemplate item = new RecordTemplate();
                item.Type = RecordTemplates.TypeExpense;
                item.Name = v[0];
                item.Payload = new string[] { v[1], v[2], v[3], v[4], v[5] };
                if (!TrySave(delegate { RecordTemplates.Upsert(item); }))
                    return;
                MessageBox.Show(L10n.Get("msg.template_saved"), L10n.Get("label.templates"));
            }
        }

        private void ApplyTemplate(RecordTemplate chosen)
        {
            string date = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string[] entity = RecordTemplates.BuildEntityRow(chosen, date, currentCar);
            string[] cars = DataStore.LoadCarNames().ToArray();
            if (chosen.Type == RecordTemplates.TypeFuel)
            {
                EntryField[] fields = BuildFuelFields(
                    date, currentCar, cars,
                    L10n.Get("label.odometer_km"),
                    entity.Length > 2 ? entity[2] : LastCarMileage(currentCar),
                    entity.Length > 3 ? entity[3] : "",
                    entity.Length > 4 ? entity[4] : "",
                    entity.Length > 5 ? entity[5] : LastFuelPricePerLiter(currentCar),
                    entity.Length > 6 ? entity[6] : "",
                    entity.Length > 7 && entity[7].Length > 0 ? entity[7] : "1",
                    entity.Length > 8 ? entity[8] : "",
                    entity.Length > 9 ? entity[9] : "",
                    true, true);
                using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.fuel_from_template"), fields))
                {
                    if (editor.ShowDialog() != DialogResult.OK)
                        return;
                    string[] values = NormalizeFuelValues(editor.Values);
                    if (!TrySave(delegate { DataStore.AddFuel(values); }))
                        return;
                    currentCar = values[1];
                    MessageBox.Show(L10n.Get("msg.fuel_added"), L10n.Get("label.templates"));
                }
            }
            else if (chosen.Type == RecordTemplates.TypeRepair)
            {
                string[] cats = DataStore.LoadRepairCategories();
                EntryField[] fields = BuildRepairFields(
                    date, currentCar, cars,
                    L10n.Get("label.odometer_km"),
                    entity.Length > 2 ? entity[2] : LastCarMileage(currentCar),
                    entity.Length > 3 ? entity[3] : (cats.Length > 0 ? cats[0] : ""),
                    cats,
                    entity.Length > 4 ? entity[4] : "",
                    entity.Length > 5 ? entity[5] : "",
                    entity.Length > 6 ? entity[6] : "1",
                    entity.Length > 7 ? entity[7] : "",
                    entity.Length > 8 ? entity[8] : "",
                    true, true);
                using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.repair_from_template"), fields))
                {
                    if (editor.ShowDialog() != DialogResult.OK)
                        return;
                    string[] values = editor.Values;
                    if (!TrySave(delegate { DataStore.AddRepair(values); }))
                        return;
                    currentCar = values[1];
                    MessageBox.Show(L10n.Get("msg.repair_added"), L10n.Get("label.templates"));
                }
            }
            else
            {
                string[] cats = DataStore.LoadExpenseCategories();
                EntryField[] fields = BuildExpenseFields(
                    date, currentCar, cars,
                    entity.Length > 2 ? entity[2] : (cats.Length > 0 ? cats[0] : ""),
                    cats,
                    entity.Length > 3 ? entity[3] : "",
                    entity.Length > 4 ? entity[4] : "",
                    entity.Length > 5 ? entity[5] : "");
                using (EntryEditorForm editor = new EntryEditorForm(L10n.Get("title.expense_from_template"), fields))
                {
                    if (editor.ShowDialog() != DialogResult.OK)
                        return;
                    string[] values = editor.Values;
                    if (!TrySave(delegate { DataStore.AddExpense(values); }))
                        return;
                    currentCar = values[1];
                    MessageBox.Show(L10n.Get("msg.expense_added"), L10n.Get("label.templates"));
                }
            }
        }
    }
}
