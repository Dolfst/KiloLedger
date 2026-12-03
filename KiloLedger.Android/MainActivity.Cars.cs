using System;
using System.Collections.Generic;
using Android.App;
using Android.Content;
using Android.Widget;
using KiloLedger.Localization;

namespace KiloLedger.Android;

public sealed partial class MainActivity
{
    private void ManageCars()
    {
        if (syncActive)
        {
            ShowMessage(L10n.Get("error.wait_sync_finish"));
            return;
        }
        if (!IsCompleteData(DataDirectory))
        {
            StartFromScratch();
            return;
        }
        List<string> cars = ExpenseDataStore.LoadCarNames(DataDirectory);
        AlertDialog.Builder builder = new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("tab.vehicles"))
            .SetPositiveButton(L10n.Get("button.close"), delegate { })
            .SetNeutralButton(L10n.Get("button.add"), delegate { AddCar(); });
        if (cars.Count > 0)
        {
            string[] names = cars.ToArray();
            builder.SetItems(names, delegate(object sender, DialogClickEventArgs e)
            {
                ShowCarActions(names[e.Which]);
            });
        }
        builder.Show();
    }

    private void ShowCarActions(string name)
    {
        new AlertDialog.Builder(this)
            .SetTitle(name)
            .SetItems(new string[]
            {
                L10n.Get("button.choose"),
                L10n.Get("title.properties"),
                L10n.Get("label.favorite"),
                L10n.Get("label.timeline"),
                L10n.Get("button.rename"),
                L10n.Get("button.delete")
            },
            delegate(object sender, DialogClickEventArgs e)
            {
                if (e.Which == 0)
                {
                    SetCurrentCar(name);
                    RefreshRecords();
                }
                else if (e.Which == 1)
                    EditCarPassport(name);
                else if (e.Which == 2)
                {
                    ToSettings.SetDefaultCar(DataDirectory, name);
                    SetCurrentCar(name);
                    ShowMessage((L10n.Get("label.favorite_car_colon") + " ") + name);
                    RefreshRecords();
                }
                else if (e.Which == 3)
                    ShowCarTimeline(name);
                else if (e.Which == 4)
                    RenameCar(name);
                else
                    DeleteCar(name);
            })
            .Show();
    }

    private void EditCarPassport(string carName)
    {
        CarPassport meta = CarsMeta.Get(DataDirectory, carName);
        RenderEditor((L10n.Get("title.properties_dot") + " ") + carName, new List<EditorField>
        {
            EditorField.Text(L10n.Get("label.year"), meta.Year, false),
            EditorField.Text(L10n.Get("label.plate"), meta.Plate, false),
            EditorField.Text("VIN", meta.Vin, false),
            EditorField.Number(L10n.Get("label.tank_capacity_l"), meta.TankLiters, false),
            EditorField.Text(L10n.Get("label.note"), meta.Note, false, true)
        }, delegate(string[] values)
        {
            meta.CarName = carName;
            meta.Year = values[0];
            meta.Plate = values[1];
            meta.Vin = values[2];
            meta.TankLiters = values[3];
            meta.Note = values[4];
            CarsMeta.Upsert(DataDirectory, meta);
            RefreshRecords();
        });
    }

    private void ShowCarTimeline(string carName)
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_or_create_first"));
            return;
        }
        try
        {
            ScrollView scroll = UiTheme.CreateScrollableText(
                this, CarTimeline.FormatList(DataDirectory, carName), 12, 8);
            new AlertDialog.Builder(this)
                .SetTitle((L10n.Get("title.timeline_dot") + " ") + carName)
                .SetView(scroll)
                .SetPositiveButton(L10n.Get("button.close"), delegate { })
                .Show();
        }
        catch (Exception ex)
        {
            ShowMessage((L10n.Get("error.build_timeline_failed") + " ") + ex.Message);
        }
    }

    private void AddCar()
    {
        if (syncActive)
        {
            ShowMessage(L10n.Get("error.wait_sync_finish"));
            return;
        }
        if (!IsCompleteData(DataDirectory))
        {
            StartFromScratch();
            return;
        }
        List<EditorField> fields = new List<EditorField>
        {
            EditorField.Text(L10n.Get("label.car_name"), "", true)
        };
        RenderEditor(L10n.Get("title.add_car"), fields,
            delegate(string[] values)
            {
                ExpenseDataStore.AddCar(DataDirectory, values[0]);
                SetCurrentCar(values[0].Trim());
                RefreshRecords();
            });
    }

    private void RenameCar(string oldName)
    {
        RenderEditor(L10n.Get("title.rename_car"), new List<EditorField>
        {
            EditorField.Text(L10n.Get("label.new_name"), oldName, true)
        }, delegate(string[] values)
        {
            string newName = values[0].Trim();
            ExpenseDataStore.RenameCar(DataDirectory, oldName, newName);
            if (String.Equals(currentCar, oldName, StringComparison.OrdinalIgnoreCase))
                SetCurrentCar(newName);
            RefreshRecords();
        });
    }

    private void DeleteCar(string name)
    {
        try
        {
            ExpenseDataStore.DeleteCar(DataDirectory, name);
            if (String.Equals(currentCar, name, StringComparison.OrdinalIgnoreCase))
                SetCurrentCar(ExpenseDataStore.LoadCarNames(DataDirectory)[0]);
            RefreshRecords();
        }
        catch (Exception ex)
        {
            ShowMessage((L10n.Get("error.delete_car_failed") + " ") + ex.Message);
        }
    }

    private void StartFromScratch()
    {
        if (syncActive)
        {
            ShowMessage(L10n.Get("error.wait_sync_finish"));
            return;
        }
        if (IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("msg.data_exists_use_add"));
            return;
        }
        List<EditorField> fields = new List<EditorField>
        {
            EditorField.Text(L10n.Get("label.first_car_name"), "", true)
        };
        RenderEditor(L10n.Get("button.start_fresh"), fields,
            delegate(string[] values)
            {
                string name = values[0].Trim();
                ExpenseDataStore.CreateNewWorkspace(DataDirectory, name);
                SetCurrentCar(name);
                SaveSelectedSection(Fuel);
                RefreshRecords();
                Toast.MakeText(this,
                    L10n.Get("msg.ready_add_fuel_repairs"),
                    ToastLength.Long).Show();
            });
    }
}
