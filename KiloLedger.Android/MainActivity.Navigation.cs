using System;
using System.Collections.Generic;
using KiloLedger.Localization;
using Android.App;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;

namespace KiloLedger.Android;

public sealed partial class MainActivity
{
    private void ShowDataMenu()
    {
        if (syncActive)
        {
            new AlertDialog.Builder(this)
                .SetTitle(L10n.Get("status.data_syncing"))
                .SetMessage(L10n.Get("sync.stop_from_menu_hint"))
                .SetPositiveButton(L10n.Get("button.stop_sync"), delegate { ToggleWiFiSync(); })
                .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
                .Show();
            return;
        }
        ShowDataCategoryHub();
    }

    private void ShowDataCategoryHub()
    {
        bool hasData = IsCompleteData(DataDirectory);
        string[] labels =
        {
            L10n.Get("menu.data_cat_sync"),
            L10n.Get("menu.data_cat_files"),
            L10n.Get("menu.data_cat_journal"),
            L10n.Get("menu.data_cat_preferences")
        };
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("menu.data"))
            .SetItems(labels, delegate(object sender, DialogClickEventArgs e)
            {
                switch (e.Which)
                {
                    case 0: ShowDataSyncMenu(); break;
                    case 1: ShowDataFilesMenu(hasData); break;
                    case 2:
                        if (!hasData)
                        {
                            ShowMessage(L10n.Get("error.import_or_create_first"));
                            return;
                        }
                        ShowDataJournalMenu();
                        break;
                    case 3: ShowDataPreferencesMenu(hasData); break;
                }
            })
            .SetNeutralButton(L10n.Get("title.about"), delegate { ShowAbout(); })
            .SetNegativeButton(L10n.Get("button.close"), delegate { })
            .Show();
    }

    private void ShowDataSyncMenu()
    {
        string[] labels =
        {
            L10n.Get("sync.wifi_title"),
            L10n.Get("button.google_sync"),
            L10n.Get("button.google_settings")
        };
        ShowSubMenu(L10n.Get("menu.data_cat_sync"), labels, delegate(int which)
        {
            if (which == 0) ToggleWiFiSync();
            else if (which == 1) SyncGoogle();
            else if (which == 2) ConfigureGoogleSync();
        });
    }

    private void ShowDataFilesMenu(bool hasData)
    {
        List<string> labels = new List<string>();
        List<Action> actions = new List<Action>();
        if (!hasData)
        {
            labels.Add(L10n.Get("button.start_fresh"));
            actions.Add(delegate { StartFromScratch(); });
        }
        labels.Add(L10n.Get("button.import_backup"));
        actions.Add(delegate { ChooseImportFiles(); });
        if (hasData)
        {
            labels.Add(L10n.Get("button.full_zip_export"));
            actions.Add(delegate { ChooseExportFile(); });
            labels.Add(L10n.Get("backup.on_phone"));
            actions.Add(delegate { CreateLocalBackup(); });
            labels.Add(L10n.Get("title.restore_backup"));
            actions.Add(delegate { RestoreLocalBackup(); });
        }
        ShowSubMenu(L10n.Get("menu.data_cat_files"), labels.ToArray(), delegate(int which)
        {
            if (which >= 0 && which < actions.Count)
                actions[which]();
        });
    }

    private void ShowDataJournalMenu()
    {
        string[] labels =
        {
            L10n.Get("title.search"),
            L10n.Get("button.duplicates"),
            L10n.Get("button.data_integrity"),
            L10n.Get("label.service_intervals"),
            L10n.Get("label.notes"),
            L10n.Get("label.reminders"),
            L10n.Get("label.reminder_term"),
            L10n.Get("title.backup_reminder")
        };
        ShowSubMenu(L10n.Get("menu.data_cat_journal"), labels, delegate(int which)
        {
            switch (which)
            {
                case 0: ShowGlobalSearch(); break;
                case 1: ShowDuplicates(); break;
                case 2: ShowDataIntegrity(); break;
                case 3: EditToIntervals(); break;
                case 4: ManageCarNotes(); break;
                case 5: ManageDateReminders(); break;
                case 6: EditReminderWarnDays(); break;
                case 7: EditBackupReminder(); break;
            }
        });
    }

    private void ShowDataPreferencesMenu(bool hasData)
    {
        if (!hasData)
        {
            string[] labelsNoData =
            {
                L10n.Get("label.language"),
                L10n.Get("label.currency")
            };
            ShowSubMenu(L10n.Get("menu.data_cat_preferences"), labelsNoData, delegate(int which)
            {
                if (which == 0) EditLanguage();
                else if (which == 1) EditCurrency();
            });
            return;
        }
        string[] labels =
        {
            L10n.Get("label.currency"),
            L10n.Get("label.language"),
            L10n.Get("label.monthly_budget"),
            L10n.Get("label.default_car_full")
        };
        ShowSubMenu(L10n.Get("menu.data_cat_preferences"), labels, delegate(int which)
        {
            switch (which)
            {
                case 0: EditCurrency(); break;
                case 1: EditLanguage(); break;
                case 2: EditBudget(); break;
                case 3: EditDefaultCar(); break;
            }
        });
    }

    private void ShowSubMenu(string title, string[] labels, Action<int> onPick)
    {
        new AlertDialog.Builder(this)
            .SetTitle(title)
            .SetItems(labels, delegate(object sender, DialogClickEventArgs e)
            {
                onPick(e.Which);
            })
            .SetNegativeButton(L10n.Get("button.back"), delegate { ShowDataCategoryHub(); })
            .Show();
    }

    /// <summary>Hub with three trip actions as tappable cards (optional; main screen also has direct buttons).</summary>
    private void ShowTripHub()
    {
        LinearLayout root = new LinearLayout(this);
        root.Orientation = Orientation.Vertical;
        int pad = Dp(8);
        root.SetPadding(pad, pad, pad, pad);

        TextView hint = new TextView(this);
        hint.Text = L10n.Get("trips.hub_hint");
        hint.TextSize = 13;
        hint.SetTextColor(UiTheme.MutedText);
        root.AddView(hint, UiTheme.MatchWrap());

        root.AddView(CreateTripHubCard(L10n.Get("trips.manual_entry"), L10n.Get("trips.manual_entry_desc"),
            ButtonIcons.Edit, delegate { ShowTripEntry(); }));
        root.AddView(CreateTripHubCard(L10n.Get("trips.record_gps"), L10n.Get("trips.record_gps_desc"),
            ButtonIcons.Sync, delegate { BeginGpsTripRecording(); }));
        root.AddView(CreateTripHubCard(L10n.Get("trips.import_gpx"), L10n.Get("trips.import_gpx_desc"),
            ButtonIcons.Import, delegate { PickGpxFile(); }));

        Button report = CreateButton(L10n.Get("button.trip_report"), ButtonIcons.Summary,
            delegate { ShowTripReport(); });
        root.AddView(report, UiTheme.MatchWrap());

        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("menu.trips"))
            .SetView(root)
            .SetNegativeButton(L10n.Get("button.close"), delegate { })
            .Show();
    }

    private View CreateTripHubCard(string title, string subtitle, string iconKind, EventHandler click)
    {
        LinearLayout card = new LinearLayout(this);
        card.Orientation = Orientation.Horizontal;
        card.SetGravity(GravityFlags.CenterVertical);
        card.SetPadding(Dp(10), Dp(10), Dp(10), Dp(10));
        card.SetBackgroundColor(UiTheme.TabInactiveBackground);
        LinearLayout.LayoutParams lp = UiTheme.MatchWrap();
        lp.BottomMargin = Dp(6);
        card.LayoutParameters = lp;
        card.Clickable = true;
        card.Focusable = true;
        card.Click += click;

        ImageView icon = new ImageView(this);
        Drawable d = ButtonIcons.Create(this, iconKind, UiTheme.Navy);
        icon.SetImageDrawable(d);
        card.AddView(icon, new LinearLayout.LayoutParams(Dp(28), Dp(28)));

        LinearLayout textCol = new LinearLayout(this);
        textCol.Orientation = Orientation.Vertical;
        textCol.SetPadding(Dp(10), 0, 0, 0);
        TextView titleView = new TextView(this);
        titleView.Text = title;
        titleView.TextSize = 15;
        titleView.SetTypeface(titleView.Typeface, global::Android.Graphics.TypefaceStyle.Bold);
        titleView.SetTextColor(UiTheme.Navy);
        textCol.AddView(titleView);
        TextView sub = new TextView(this);
        sub.Text = subtitle;
        sub.TextSize = 12;
        sub.SetTextColor(UiTheme.MutedText);
        textCol.AddView(sub);
        card.AddView(textCol, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        return card;
    }

    private void RunTripActionIfDataReady(Action action)
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_or_create_first"));
            return;
        }
        action();
    }
}