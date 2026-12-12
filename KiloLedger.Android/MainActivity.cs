using KiloLedger.Localization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Provider;
using Android.Views;
using Android.Widget;
using AndroidBitmap = global::Android.Graphics.Bitmap;
using AndroidBitmapFactory = global::Android.Graphics.BitmapFactory;
using AndroidColor = global::Android.Graphics.Color;
using AndroidTypefaceStyle = global::Android.Graphics.TypefaceStyle;
using AndroidLayout = global::Android.Resource.Layout;
using Uri = global::Android.Net.Uri;

[assembly: Android.App.UsesPermission(Android.Manifest.Permission.Internet)]
[assembly: Android.App.UsesPermission("android.permission.POST_NOTIFICATIONS")]
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.Camera)]
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.AccessFineLocation)]
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.AccessCoarseLocation)]
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.ForegroundService)]
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.ForegroundServiceLocation)]

namespace KiloLedger.Android;

[Activity(
    Label = "KiloLedger",
    Icon = "@mipmap/ic_launcher",
    MainLauncher = true,
    Exported = true,
    Theme = "@android:style/Theme.Material.Light.NoActionBar")]
public sealed partial class MainActivity : Activity
{
    private const int ImportRequest = 1001;
    private const int ExportRequest = 1002;
    private const int PhotoCameraRequest = 1003;
    private const int PhotoGalleryRequest = 1004;
    private const int SummaryExportRequest = 1005;
    private const int NotificationPermissionRequest = 2001;
    private const int CameraPermissionRequest = 110;
    private const string Fuel = RecordPresenter.Fuel;
    private const string Repairs = RecordPresenter.Repairs;
    private const string Expenses = RecordPresenter.Expenses;
    private const string Utilities = RecordPresenter.Utilities;
    private const string AllCategories = RecordPresenter.AllCategories;
    private const string ToReminderChannelId = "to_reminders";
    private const string BudgetChannelId = "budget";
    private const string DateReminderChannelId = "date_reminders";
    private const int BudgetNotificationId = 9001;
    private const int DateReminderNotificationId = 9100;
    private const string BoostySupportUrl = "https://boosty.to/kiloledger";
    private static readonly string[] DataFiles = ExpenseDataCodec.DataFiles;

    private TextView status;
    private ListView recordList;
    private Spinner carSpinner;
    private Button fuelButton;
    private Button repairsButton;
    private Button expensesButton;
    private Button utilitiesButton;
    private Button summaryButton;
    private Button addButton;
    private Button editButton;
    private Button deleteButton;
    private Button filterButton;
    private Button resetFilterButton;
    private Button categoriesButton;
    private Button dataMenuButton;
    private Button addCarButton;
    private LinearLayout filterRow;
    private LinearLayout gpsRecordingRow;
    private TextView gpsRecordingLabel;
    private Button gpsRecordingStopButton;
    private TcpListener syncListener;
    private TcpClient syncClient;
    private volatile bool syncActive;
    private string selectedSection = Fuel;
    private string currentCar = "";
    private string filterCategory = AllCategories;
    private string filterDateFrom = "";
    private string filterDateTo = "";
    private string filterText = "";
    private string fuelFilterDateFrom = "";
    private string fuelFilterDateTo = "";
    private string fuelFilterText = "";
    private string fuelFilterPurpose = "";
    private string fuelFilterStation = "";
    private bool updatingCarSpinner;
    private int selectedRecordPosition = -1;
    private List<string[]> allRows = new List<string[]>();
    private List<string[]> visibleRows = new List<string[]>();
    private List<int> visibleIndexes = new List<int>();
    private string editorReceiptId;
    private ImageView editorReceiptThumb;
    private Java.IO.File cameraCaptureFile;
    private string pendingSummaryText;

    private string DataDirectory
    {
        get { return Path.Combine(FilesDir.AbsolutePath, "KiloLedger"); }
    }

    protected override void OnCreate(Bundle savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        try
        {
            Title = "KiloLedger";
            currentCar = LoadSetting("currentCar", "");
            string savedSection = LoadSetting("selectedSection", Fuel);
            if (savedSection == Fuel || savedSection == Repairs ||
                savedSection == Expenses || savedSection == Utilities)
                selectedSection = savedSection;

            InitializeLanguage();
            CreateLayout();
            EnsureNotificationChannels();
            RefreshRecords();
            RefreshServiceNotifications();
            RefreshBudgetNotification();
            MaybeShowOnboardingTip();
        }
        catch (Exception ex)
        {
            ShowStartupError(ex);
        }
    }

    protected override void OnResume()
    {
        base.OnResume();
        try
        {
            RefreshServiceNotifications();
            RefreshBudgetNotification();
            RefreshDateReminderNotifications();
            EnsureGpsSessionOnResume();
            ApplyPendingGpsTripUiRefresh();
            RefreshGpsRecordingBanner();
            MaybeShowBackupReminder();
        }
        catch
        {
            // уведомления не должны ломать основной UI
        }
    }

    protected override void OnDestroy()
    {
        StopWiFiSync();
        base.OnDestroy();
    }

    private void MaybeShowOnboardingTip()
    {
        try
        {
            Directory.CreateDirectory(DataDirectory);
            if (ToSettings.IsOnboardingSeen(DataDirectory))
                return;
            if (IsCompleteData(DataDirectory))
            {
                ToSettings.SetOnboardingSeen(DataDirectory, true);
                return;
            }
            ToSettings.SetOnboardingSeen(DataDirectory, true);
            new AlertDialog.Builder(this)
                .SetTitle(L10n.Get("title.welcome"))
                .SetMessage(
                    (L10n.Get("label.brief_colon") + "\n") +
                    (L10n.Get("about.bullet_wifi_pda_pc") + "\n") +
                    (L10n.Get("about.bullet_full_zip") + "\n") +
                    (L10n.Get("about.bullet_summary_chart_reminders") + "\n\n") +
                    L10n.Get("hint.start_with_data_menu"))
                .SetPositiveButton(L10n.Get("button.ok"), delegate { })
                .Show();
        }
        catch
        {
            // подсказка не должна мешать запуску
        }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (resultCode != Result.Ok)
            return;

        try
        {
            if (requestCode == ImportRequest)
            {
                if (data == null)
                    return;
                ImportSelection(data);
            }
            else if (requestCode == ExportRequest)
            {
                if (data == null)
                    return;
                ExportTo(data.Data);
                ShowMessage(L10n.Get("msg.full_zip_saved_desc"));
            }
            else if (requestCode == SummaryExportRequest)
            {
                if (data == null || data.Data == null || String.IsNullOrEmpty(pendingSummaryText))
                    return;
                using (Stream output = ContentResolver.OpenOutputStream(data.Data))
                {
                    if (output == null)
                        throw new IOException(L10n.Get("error.open_file_write_failed"));
                    byte[] bytes = Encoding.UTF8.GetBytes(pendingSummaryText);
                    output.Write(bytes, 0, bytes.Length);
                }
                pendingSummaryText = null;
                ShowMessage(L10n.Get("msg.summary_saved_txt"));
            }
            else if (requestCode == PhotoGalleryRequest)
            {
                if (data == null || data.Data == null)
                    return;
                SaveReceiptFromUri(data.Data);
            }
            else if (requestCode == PhotoCameraRequest)
            {
                SaveReceiptFromCamera(data);
            }
            else if (requestCode == TripGpxImportRequest)
            {
                if (data == null || data.Data == null)
                    return;
                ImportGpxFromUri(data.Data);
            }
        }
        catch (Exception ex)
        {
            ShowMessage((L10n.Get("error.operation_failed_colon") + " ") + ex.Message);
        }
    }

    private void CreateLayout()
    {
        float density = Resources.DisplayMetrics != null ? Resources.DisplayMetrics.Density : 1f;
        int screenHeightDp = density > 0 && Resources.DisplayMetrics != null
            ? (int)(Resources.DisplayMetrics.HeightPixels / density)
            : 800;
        bool compactHeight = screenHeightDp < 540;

        LinearLayout root = new LinearLayout(this);
        root.Orientation = Orientation.Vertical;
        root.SetPadding(Dp(12), Dp(4), Dp(12), Dp(4));
        root.SetBackgroundColor(UiTheme.CanvasBackground);
        root.LayoutParameters = new ViewGroup.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            compactHeight ? ViewGroup.LayoutParams.WrapContent : ViewGroup.LayoutParams.MatchParent);

        LinearLayout titleRow = UiTheme.NewRow(this);
        titleRow.SetGravity(GravityFlags.CenterVertical);
        ImageView logo = new ImageView(this);
        logo.SetImageResource(Resource.Drawable.brand_logo);
        logo.SetScaleType(ImageView.ScaleType.FitCenter);
        titleRow.AddView(logo, new LinearLayout.LayoutParams(Dp(32), Dp(32)));
        TextView title = new TextView(this);
        title.Text = "  KiloLedger";
        title.TextSize = 20;
        title.SetTypeface(title.Typeface, AndroidTypefaceStyle.Bold);
        title.SetTextColor(UiTheme.BrandRed);
        titleRow.AddView(title, new LinearLayout.LayoutParams(0,
            ViewGroup.LayoutParams.WrapContent, 1));
        dataMenuButton = CreateButton(L10n.Get("menu.data"), ButtonIcons.Menu, delegate { ShowDataMenu(); });
        dataMenuButton.TextSize = 12;
        titleRow.AddView(dataMenuButton, new LinearLayout.LayoutParams(
            Dp(126), ViewGroup.LayoutParams.WrapContent));
        root.AddView(titleRow, UiTheme.MatchWrap());

        LinearLayout carRow = UiTheme.NewRow(this);
        carRow.SetGravity(GravityFlags.CenterVertical);
        carRow.SetPadding(0, Dp(1), 0, Dp(1));
        TextView carLabel = new TextView(this);
        carLabel.Text = L10n.Get("label.car_short");
        carLabel.TextSize = 14;
        carLabel.SetTextColor(UiTheme.Navy);
        carRow.AddView(carLabel, new LinearLayout.LayoutParams(Dp(42), ViewGroup.LayoutParams.WrapContent));
        carSpinner = new Spinner(this);
        carSpinner.ItemSelected += CarSelected;
        carRow.AddView(carSpinner, new LinearLayout.LayoutParams(0,
            ViewGroup.LayoutParams.WrapContent, 1));
        addCarButton = CreateButton(L10n.Get("label.car_short"), ButtonIcons.Menu, delegate { ManageCars(); });
        carRow.AddView(addCarButton, new LinearLayout.LayoutParams(Dp(88), ViewGroup.LayoutParams.WrapContent));
        root.AddView(carRow);

        LinearLayout sectionRow1 = UiTheme.NewRow(this);
        sectionRow1.SetPadding(0, Dp(1), 0, Dp(1));
        fuelButton = CreateSectionButton(L10n.Get("tab.fuel"), ButtonIcons.Fuel, delegate { SelectSection(Fuel); });
        repairsButton = CreateSectionButton(L10n.Get("section.repairs_and_service"), ButtonIcons.Repairs, delegate { SelectSection(Repairs); });
        sectionRow1.AddView(fuelButton, UiTheme.WeightedButton(Dp(3)));
        sectionRow1.AddView(repairsButton, UiTheme.WeightedButton(Dp(3)));
        root.AddView(sectionRow1);

        LinearLayout sectionRow2 = UiTheme.NewRow(this);
        sectionRow2.SetPadding(0, 0, 0, Dp(1));
        expensesButton = CreateSectionButton(L10n.Get("tab.expenses"), ButtonIcons.Categories, delegate { SelectSection(Expenses); });
        utilitiesButton = CreateSectionButton(L10n.Get("label.utilities_full"), ButtonIcons.Utilities, delegate { SelectSection(Utilities); });
        sectionRow2.AddView(expensesButton, UiTheme.WeightedButton(Dp(3)));
        sectionRow2.AddView(utilitiesButton, UiTheme.WeightedButton(Dp(3)));
        root.AddView(sectionRow2);

        LinearLayout sectionRow3 = UiTheme.NewRow(this);
        sectionRow3.SetPadding(0, 0, 0, Dp(1));
        summaryButton = CreateSectionButton(L10n.Get("button.summary_and_to"), ButtonIcons.Summary, delegate { ShowSummary(); });
        Button quickFuelButton = CreateSectionButton(L10n.Get("button.quick_fuel"), ButtonIcons.Fuel,
            delegate { ShowQuickFuelEntry(); });
        sectionRow3.AddView(summaryButton, UiTheme.WeightedButton(Dp(3)));
        sectionRow3.AddView(quickFuelButton, UiTheme.WeightedButton(Dp(3)));
        root.AddView(sectionRow3);

        LinearLayout recordActions = UiTheme.NewRow(this);
        recordActions.SetPadding(0, Dp(1), 0, Dp(1));
        addButton = CreateButton(L10n.Get("button.add"), ButtonIcons.Add, delegate { AddRecord(); });
        editButton = CreateButton(L10n.Get("button.edit"), ButtonIcons.Edit, delegate { EditSelectedRecord(); });
        deleteButton = CreateButton(L10n.Get("button.delete"), ButtonIcons.Delete, delegate { DeleteSelectedRecord(); });
        recordActions.AddView(addButton, UiTheme.WeightedButton(Dp(2)));
        recordActions.AddView(editButton, UiTheme.WeightedButton(Dp(2)));
        recordActions.AddView(deleteButton, UiTheme.WeightedButton(Dp(2)));
        root.AddView(recordActions);

        filterRow = UiTheme.NewRow(this);
        filterButton = CreateButton(L10n.Get("label.filter"), ButtonIcons.Filter, delegate { EditSectionFilter(); });
        resetFilterButton = CreateButton(L10n.Get("button.reset"), ButtonIcons.ResetFilter, delegate { ResetSectionFilter(); });
        categoriesButton = CreateButton(L10n.Get("tab.categories"), ButtonIcons.Categories, delegate
        {
            if (selectedSection == Expenses)
                ManageExpenseCategories();
            else
                ManageRepairCategories();
        });
        filterRow.AddView(filterButton, UiTheme.WeightedButton(Dp(2)));
        filterRow.AddView(resetFilterButton, UiTheme.WeightedButton(Dp(2)));
        filterRow.AddView(categoriesButton, UiTheme.WeightedButton(Dp(2)));
        root.AddView(filterRow);

        gpsRecordingRow = UiTheme.NewRow(this);
        gpsRecordingRow.SetPadding(0, Dp(1), 0, Dp(1));
        gpsRecordingRow.Visibility = ViewStates.Gone;
        gpsRecordingLabel = new TextView(this);
        gpsRecordingLabel.TextSize = 13;
        gpsRecordingLabel.SetTextColor(UiTheme.Navy);
        gpsRecordingLabel.SetPadding(0, 0, Dp(4), 0);
        gpsRecordingStopButton = CreateButton(L10n.Get("button.stop_gps"), ButtonIcons.Delete,
            delegate { FinishGpsTripRecording(); });
        gpsRecordingRow.AddView(gpsRecordingLabel, UiTheme.WeightedButton(Dp(2)));
        gpsRecordingRow.AddView(gpsRecordingStopButton, UiTheme.WeightedButton(Dp(2)));
        root.AddView(gpsRecordingRow);

        status = new TextView(this);
        status.TextSize = 12;
        status.SetTextColor(UiTheme.MutedText);
        status.SetPadding(0, Dp(3), 0, Dp(3));
        root.AddView(status, UiTheme.MatchWrap());

        recordList = new ListView(this);
        recordList.ChoiceMode = ChoiceMode.Single;
        recordList.ScrollbarFadingEnabled = false;
        recordList.SmoothScrollbarEnabled = true;
        recordList.NestedScrollingEnabled = compactHeight;
        recordList.Focusable = true;
        recordList.FocusableInTouchMode = true;
        recordList.Clickable = true;
        recordList.ItemClick += RecordSelected;
        recordList.Touch += delegate(object sender, View.TouchEventArgs e)
        {
            if (e.Event != null)
            {
                var parent = recordList.Parent;
                if (parent != null)
                {
                    if (e.Event.ActionMasked == MotionEventActions.Down ||
                        e.Event.ActionMasked == MotionEventActions.Move)
                        parent.RequestDisallowInterceptTouchEvent(true);
                    else if (e.Event.ActionMasked == MotionEventActions.Up ||
                             e.Event.ActionMasked == MotionEventActions.Cancel)
                        parent.RequestDisallowInterceptTouchEvent(false);
                }
            }
            e.Handled = false;
        };

        if (compactHeight)
        {
            int heightPx = Resources.DisplayMetrics != null ? Resources.DisplayMetrics.HeightPixels : Dp(480);
            int listHeight = Math.Max(Dp(260), (int)(heightPx * 0.65f));
            root.AddView(recordList, new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent, listHeight));

            ScrollView mainScroll = new ScrollView(this);
            mainScroll.SetBackgroundColor(UiTheme.CanvasBackground);
            mainScroll.SetClipToPadding(false);
            mainScroll.LayoutParameters = new ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.MatchParent);
            mainScroll.SetOnApplyWindowInsetsListener(new SystemBarsInsetsListener(0, 0, 0, 0));
            mainScroll.AddView(root);
            SetContentView(mainScroll);
        }
        else
        {
            root.AddView(recordList, new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent, 0, 1f));
            root.SetOnApplyWindowInsetsListener(
                new SystemBarsInsetsListener(Dp(12), Dp(4), Dp(12), Dp(4)));
            SetContentView(root);
        }
    }

    private sealed class SystemBarsInsetsListener : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        private readonly int baseLeft;
        private readonly int baseTop;
        private readonly int baseRight;
        private readonly int baseBottom;
        private int lastLeft = -1;
        private int lastTop = -1;
        private int lastRight = -1;
        private int lastBottom = -1;

        public SystemBarsInsetsListener(int left, int top, int right, int bottom)
        {
            baseLeft = left;
            baseTop = top;
            baseRight = right;
            baseBottom = bottom;
        }

        public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets)
        {
            int left = 0;
            int top = 0;
            int right = 0;
            int bottom = 0;
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                var barInsets = insets.GetInsets(WindowInsets.Type.SystemBars());
                left = barInsets.Left;
                top = barInsets.Top;
                right = barInsets.Right;
                bottom = barInsets.Bottom;
            }
            else
            {
#pragma warning disable CA1422
                left = insets.SystemWindowInsetLeft;
                top = insets.SystemWindowInsetTop;
                right = insets.SystemWindowInsetRight;
                bottom = insets.SystemWindowInsetBottom;
#pragma warning restore CA1422
            }
            int targetLeft = baseLeft + left;
            int targetTop = baseTop + top;
            int targetRight = baseRight + right;
            int targetBottom = baseBottom + bottom;
            if (targetLeft != lastLeft || targetTop != lastTop ||
                targetRight != lastRight || targetBottom != lastBottom)
            {
                lastLeft = targetLeft;
                lastTop = targetTop;
                lastRight = targetRight;
                lastBottom = targetBottom;
                v.SetPadding(targetLeft, targetTop, targetRight, targetBottom);
                v.RequestLayout();
            }
            return insets;
        }
    }

    private void ShowDataMenu()
    {
        bool hasData = IsCompleteData(DataDirectory);
        List<string> labels = new List<string>();
        List<Action> actions = new List<Action>();

        if (syncActive)
        {
            labels.Add(L10n.Get("button.stop_sync"));
            actions.Add(delegate { ToggleWiFiSync(); });
        }
        else
        {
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
            }
            labels.Add(L10n.Get("sync.wifi_title"));
            actions.Add(delegate { ToggleWiFiSync(); });
            labels.Add(L10n.Get("button.google_sync"));
            actions.Add(delegate { SyncGoogle(); });
            labels.Add(L10n.Get("button.google_settings"));
            actions.Add(delegate { ConfigureGoogleSync(); });
            if (hasData)
            {
                AddDataWorkspaceMenuItems(labels, actions);
            }
        }
        labels.Add(L10n.Get("title.about"));
        actions.Add(delegate { ShowAbout(); });

        new AlertDialog.Builder(this)
            .SetTitle(syncActive ? L10n.Get("status.data_syncing") : L10n.Get("menu.data"))
            .SetItems(labels.ToArray(), (sender, args) =>
            {
                if (args.Which >= 0 && args.Which < actions.Count)
                    actions[args.Which]();
            })
            .SetNegativeButton(L10n.Get("button.close"), delegate { })
            .Show();
    }

    private void AddDataWorkspaceMenuItems(List<string> labels, List<Action> actions)
    {
        labels.Add(L10n.Get("title.search"));
        actions.Add(delegate { ShowGlobalSearch(); });
        labels.Add(L10n.Get("button.duplicates"));
        actions.Add(delegate { ShowDuplicates(); });
        labels.Add(L10n.Get("button.data_integrity"));
        actions.Add(delegate { ShowDataIntegrity(); });
        labels.Add(L10n.Get("label.service_intervals"));
        actions.Add(delegate { EditToIntervals(); });
        labels.Add(L10n.Get("label.currency"));
        actions.Add(delegate { EditCurrency(); });
        labels.Add(L10n.Get("label.language"));
        actions.Add(delegate { EditLanguage(); });
        labels.Add(L10n.Get("label.monthly_budget"));
        actions.Add(delegate { EditBudget(); });
        labels.Add(L10n.Get("label.default_car_full"));
        actions.Add(delegate { EditDefaultCar(); });
        labels.Add(L10n.Get("button.quick_fuel"));
        actions.Add(delegate { ShowQuickFuelEntry(); });
        labels.Add(L10n.Get("button.trip"));
        actions.Add(delegate { ShowTripMenu(); });
        labels.Add(L10n.Get("button.trip_report"));
        actions.Add(delegate { ShowTripReport(); });
        labels.Add(L10n.Get("title.backup_reminder"));
        actions.Add(delegate { EditBackupReminder(); });
        labels.Add(L10n.Get("label.reminders"));
        actions.Add(delegate { ManageDateReminders(); });
        labels.Add(L10n.Get("label.reminder_term"));
        actions.Add(delegate { EditReminderWarnDays(); });
        labels.Add(L10n.Get("label.notes"));
        actions.Add(delegate { ManageCarNotes(); });
        labels.Add(L10n.Get("backup.on_phone"));
        actions.Add(delegate { CreateLocalBackup(); });
        labels.Add(L10n.Get("title.restore_backup"));
        actions.Add(delegate { RestoreLocalBackup(); });
    }

    private string LoadSetting(string key, string fallback)
    {
        return GetSharedPreferences("settings", FileCreationMode.Private).GetString(key, fallback);
    }

    private void SaveSetting(string key, string value)
    {
        GetSharedPreferences("settings", FileCreationMode.Private)
            .Edit().PutString(key, value).Apply();
    }

    private void SetCurrentCar(string name)
    {
        currentCar = name;
        SaveSetting("currentCar", currentCar);
    }

    private void SaveSelectedSection(string section)
    {
        selectedSection = section;
        SaveSetting("selectedSection", selectedSection);
    }

    private Button CreateButton(string text, string iconKind, EventHandler clickHandler)
    {
        return UiTheme.CreateButton(this, text, iconKind, clickHandler);
    }

    private Button CreateSectionButton(string text, string iconKind, EventHandler clickHandler)
    {
        return UiTheme.CreateSectionButton(this, text, iconKind, clickHandler);
    }

    private int Dp(int value)
    {
        return UiTheme.Dp(this, value);
    }

    private void CarSelected(object sender, AdapterView.ItemSelectedEventArgs e)
    {
        if (updatingCarSpinner || e.Position < 0 || !IsCompleteData(DataDirectory))
            return;
        ArrayAdapter<string> adapter = carSpinner.Adapter as ArrayAdapter<string>;
        if (adapter == null || e.Position >= adapter.Count)
            return;
        string selectedCar = adapter.GetItem(e.Position);
        if (String.Equals(selectedCar, currentCar, StringComparison.Ordinal))
            return;
        SetCurrentCar(selectedCar);
        RefreshRecords();
    }

    private void SelectSection(string section)
    {
        SaveSelectedSection(section);
        UpdateSectionButtons();
        RefreshRecords();
    }

    private void UpdateSectionButtons()
    {
        SetSectionButton(fuelButton, selectedSection == Fuel, true);
        SetSectionButton(repairsButton, selectedSection == Repairs, true);
        SetSectionButton(expensesButton, selectedSection == Expenses, true);
        SetSectionButton(utilitiesButton, selectedSection == Utilities, true);
        SetSectionButton(summaryButton, false, true);
    }

    private void SetSectionButton(Button button, bool selected, bool iconOnTop)
    {
        if (button == null)
            return;
        button.SetBackgroundColor(selected
            ? UiTheme.SectionActiveBackground
            : UiTheme.TabInactiveBackground);
        button.SetTextColor(selected ? AndroidColor.White : UiTheme.Navy);
        string iconKind = button.Tag != null ? button.Tag.ToString() : null;
        if (!String.IsNullOrEmpty(iconKind))
            UiTheme.ApplyButtonIcon(this, button, iconKind, UiTheme.IconColor(selected), iconOnTop);
    }

    private void RefreshRecords()
    {
        bool hasData = IsCompleteData(DataDirectory);
        if (hasData)
        {
            try { ExpenseDataStore.EnsureCompanionFiles(DataDirectory); }
            catch { }
        }
        SetDataActionsEnabled(hasData);
        if (!hasData)
        {
            status.Text = L10n.Get("hint.data_start_or_import");
            allRows = new List<string[]>();
            visibleRows = new List<string[]>();
            visibleIndexes = new List<int>();
            selectedRecordPosition = -1;
            recordList.Adapter = CreateAdapter(new List<string>
            {
                L10n.Get("msg.no_data_start_or_import")
            });
            SetCarOptions(new List<string>());
            UpdateSectionButtons();
            UpdateFilterRowVisibility();
            UpdateRecordActions();
            return;
        }

        ExpenseDataStore.EnsureRepairCategories(DataDirectory);
        List<string> cars = ExpenseDataStore.LoadCarNames(DataDirectory);
        SetCurrentCar(ToSettings.ResolvePreferredCar(DataDirectory, cars, currentCar));
        SetCarOptions(cars);

        List<string[]> fuelRows = ExpenseDataStore.Load(DataDirectory, "fuel.dat");
        List<string[]> repairRows = ExpenseDataStore.Load(DataDirectory, "repairs.dat");
        List<string[]> utilityRows = ExpenseDataStore.Load(DataDirectory, "utilities.dat");
        allRows = ExpenseDataStore.Load(DataDirectory, GetSelectedFile());
        visibleRows = new List<string[]>();
        visibleIndexes = new List<int>();
        selectedRecordPosition = -1;
        List<string> displayRows = new List<string>();
        string currency = Cur();
        for (int i = allRows.Count - 1; i >= 0; i--)
        {
            string[] row = allRows[i];
            if (selectedSection != Utilities && row[1] != currentCar)
                continue;
            if (selectedSection == Repairs && !MatchesRepairFilter(row))
                continue;
            if (selectedSection == Fuel && !MatchesFuelFilter(row))
                continue;
            visibleRows.Add(row);
            visibleIndexes.Add(i);
            displayRows.Add(RecordPresenter.FormatRow(selectedSection, row, allRows, currency));
        }

        string sectionTitle = selectedSection == Fuel ? L10n.Get("tab.fuel")
            : selectedSection == Repairs ? L10n.Get("section.repairs_and_service")
            : selectedSection == Expenses ? L10n.Get("label.other_expenses")
            : L10n.Get("label.utilities_full");
        string scope = selectedSection == Utilities ? L10n.Get("label.all_months") : currentCar;
        string filterNote = HasCurrentFilter() ? (" " + L10n.Get("status.filter")) : "";
        if (displayRows.Count == 0)
        {
            status.Text = sectionTitle + " · " + scope + (" " + L10n.Get("status.no_records")) + filterNote;
            displayRows.Add(HasCurrentFilter()
                ? L10n.Get("msg.no_records_filter_reset")
                : L10n.Get("msg.no_records_tap_add"));
        }
        else if (selectedSection == Utilities)
        {
            status.Text = sectionTitle + (" " + L10n.Get("status.shown") + " ") + displayRows.Count +
                (" " + L10n.Get("common.of_preposition") + " ") + utilityRows.Count + filterNote;
        }
        else
        {
            status.Text = sectionTitle + " · " + currentCar + (" " + L10n.Get("status.in_list") + " ") +
                displayRows.Count + filterNote +
                (" " + L10n.Get("status.in_db_fuel") + " ") + fuelRows.Count +
                (L10n.Get("summary.comma_repairs") + " ") + repairRows.Count +
                (L10n.Get("summary.comma_util_short") + " ") + utilityRows.Count;
        }
        recordList.Adapter = CreateAdapter(displayRows);
        UpdateRecordActions();
        UpdateSectionButtons();
        UpdateFilterRowVisibility();
    }

    private void UpdateFilterRowVisibility()
    {
        if (filterRow == null)
            return;
        bool showFilters = selectedSection == Fuel || selectedSection == Repairs;
        filterRow.Visibility = showFilters ? ViewStates.Visible : ViewStates.Gone;
        categoriesButton.Visibility = (selectedSection == Repairs || selectedSection == Expenses)
            ? ViewStates.Visible : ViewStates.Gone;
    }

    private void SetDataActionsEnabled(bool enabled)
    {
        addButton.Enabled = enabled && !syncActive;
        if (dataMenuButton != null)
            dataMenuButton.Enabled = true;
        if (addCarButton != null)
            addCarButton.Enabled = !syncActive;
        fuelButton.Enabled = !syncActive;
        repairsButton.Enabled = !syncActive;
        utilitiesButton.Enabled = !syncActive;
        summaryButton.Enabled = !syncActive;
        recordList.Enabled = !syncActive;
        bool supportsFilter = selectedSection == Repairs || selectedSection == Fuel;
        UpdateFilterButtonAppearance(enabled && !syncActive && supportsFilter);
        resetFilterButton.Enabled = enabled && !syncActive && supportsFilter && HasCurrentFilter();
        categoriesButton.Enabled = enabled && !syncActive && (selectedSection == Repairs || selectedSection == Expenses);
        carSpinner.Enabled = enabled && !syncActive;
        UpdateFilterRowVisibility();
    }

    private void UpdateRecordActions()
    {
        bool selected = selectedRecordPosition >= 0 && selectedRecordPosition < visibleRows.Count;
        bool hasData = IsCompleteData(DataDirectory);
        editButton.Enabled = selected && !syncActive && hasData;
        deleteButton.Enabled = selected && !syncActive && hasData;
        bool supportsFilter = selectedSection == Repairs || selectedSection == Fuel;
        UpdateFilterButtonAppearance(!syncActive && supportsFilter && hasData);
        resetFilterButton.Enabled = supportsFilter && !syncActive && hasData && HasCurrentFilter();
        categoriesButton.Enabled = !syncActive && (selectedSection == Repairs || selectedSection == Expenses) && hasData;
        if (addCarButton != null)
            addCarButton.Enabled = !syncActive;
        addButton.Enabled = hasData && !syncActive;
    }

    private void UpdateFilterButtonAppearance(bool enabled)
    {
        if (filterButton == null)
            return;
        bool active = HasCurrentFilter();
        filterButton.Text = (selectedSection == Fuel ? L10n.Get("title.fuel_filter") : L10n.Get("label.filter")) +
            (active ? " ●" : "");
        filterButton.Enabled = enabled;
        filterButton.SetBackgroundColor(active
            ? UiTheme.FilterActiveBackground
            : UiTheme.TabInactiveBackground);
        filterButton.SetTextColor(active ? AndroidColor.White : UiTheme.Navy);
        string iconKind = filterButton.Tag != null ? filterButton.Tag.ToString() : ButtonIcons.Filter;
        UiTheme.ApplyButtonIcon(this, filterButton, iconKind, UiTheme.IconColor(active), false);
    }

    private void UpdateSyncButtonState()
    {
        if (dataMenuButton != null)
            dataMenuButton.Text = syncActive ? L10n.Get("status.data_dirty") : L10n.Get("menu.data");
        SetDataActionsEnabled(IsCompleteData(DataDirectory));
        UpdateRecordActions();
    }

    private void SetCarOptions(List<string> cars)
    {
        updatingCarSpinner = true;
        ArrayAdapter<string> adapter = new ArrayAdapter<string>(this, AndroidLayout.SimpleSpinnerItem);
        for (int i = 0; i < cars.Count; i++)
            adapter.Add(cars[i]);
        adapter.SetDropDownViewResource(AndroidLayout.SimpleSpinnerDropDownItem);
        carSpinner.Adapter = adapter;
        int selected = cars.IndexOf(currentCar);
        if (selected >= 0)
            carSpinner.SetSelection(selected);
        carSpinner.Post(() => updatingCarSpinner = false);
    }

    private ArrayAdapter<string> CreateAdapter(List<string> rows)
    {
        ArrayAdapter<string> adapter = new ArrayAdapter<string>(
            this, AndroidLayout.SimpleListItem1, global::Android.Resource.Id.Text1);
        for (int i = 0; i < rows.Count; i++)
            adapter.Add(rows[i]);
        return adapter;
    }

    private void ShowStartupError(Exception exception)
    {
        LinearLayout root = new LinearLayout(this);
        root.Orientation = Orientation.Vertical;
        root.SetPadding(Dp(16), Dp(16), Dp(16), Dp(16));
        root.SetBackgroundColor(UiTheme.CanvasBackground);

        TextView title = new TextView(this);
        title.Text = L10n.Get("error.open_app_failed");
        title.TextSize = 20;
        title.SetTextColor(UiTheme.ErrorTitleRed);
        root.AddView(title, UiTheme.MatchWrap());

        ScrollView scroll = UiTheme.CreateScrollableText(this, exception.ToString(), 0, 8);
        root.AddView(scroll, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1));
        SetContentView(root);
    }

    private void ToggleWiFiSync()
    {
        if (syncActive)
        {
            StopWiFiSync();
            return;
        }

        try
        {
            string[] addresses = ExpenseSyncService.GetLocalIpv4Addresses().ToArray();
            string addressText = addresses.Length == 0
                ? L10n.Get("sync.ip_not_found_hint")
                : String.Join("\n", addresses);
            bool hasHotspot = false;
            for (int i = 0; i < addresses.Length; i++)
                if (addresses[i].IndexOf("точка доступа", StringComparison.OrdinalIgnoreCase) >= 0)
                    hasHotspot = true;
            if (!hasHotspot && addresses.Length > 0)
                addressText += ("\n\n" + L10n.Get("sync.hotspot_missing_hint1") + " ") +
                    L10n.Get("sync.pda_try_192_168_43_1");
            string pairingCode = System.Security.Cryptography.RandomNumberGenerator
                .GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);

            TcpListener listener = new TcpListener(IPAddress.Any, ExpenseSyncService.Port);
            listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            listener.Start(8);
            syncListener = listener;
            syncActive = true;
            UpdateSyncButtonState();

            new AlertDialog.Builder(this)
                .SetTitle(L10n.Get("title.sync_with_pda"))
                .SetMessage((L10n.Get("sync.option_a_hotspot") + " ") +
                    (L10n.Get("sync.no_mobile_net_needed") + "\n") +
                    (L10n.Get("sync.option_b_same_wifi") + "\n\n") +
                    (L10n.Get("sync.phone_ip_colon") + "\n") + addressText +
                    ("\n\n" + L10n.Get("sync.code_colon") + " ") + pairingCode +
                    ("\n\n" + L10n.Get("sync.on_pda_wifi_steps")))
                .SetPositiveButton(L10n.Get("button.hide"), delegate { })
                .SetNegativeButton(L10n.Get("button.stop"), delegate { StopWiFiSync(); })
                .Show();

            TcpClient acceptedClient = null;
            Task.Run(delegate
            {
                try
                {
                    string error = ExpenseSyncService.Serve(
                        listener,
                        pairingCode,
                        DataDirectory,
                        CacheDir.AbsolutePath,
                        delegate(string summary) { return ResolveSyncPlan(summary, L10n.Get("platform.pda"), true); },
                        delegate(string title, string localRow, string incomingRow)
                        {
                            return ResolveSyncConflict(title, localRow, incomingRow, L10n.Get("platform.pda"), true);
                        },
                        delegate(TcpClient client)
                        {
                            acceptedClient = client;
                            syncClient = client;
                        });
                    RunOnUiThread(delegate
                    {
                        if (IsFinishing) return;
                        if (error == null)
                        {
                            RefreshRecords();
                            SyncJournal journal = ExpenseSyncService.LastJournal;
                            if (journal != null)
                                ShowMessage((L10n.Get("msg.pda_sync_complete") + "\n\n") + journal.FormatSummary());
                            else
                                ShowMessage(L10n.Get("msg.pda_sync_complete"));
                        }
                        else
                            ShowMessage((L10n.Get("error.sync_failed_colon") + " ") + error);
                    });
                }
                catch (Exception ex)
                {
                    if (syncActive)
                        RunOnUiThread(delegate
                        {
                            if (!IsFinishing)
                                ShowMessage((L10n.Get("error.sync_failed_colon") + " ") + ex.Message);
                        });
                }
                finally
                {
                    if (Object.ReferenceEquals(syncClient, acceptedClient))
                        syncClient = null;
                    if (Object.ReferenceEquals(syncListener, listener))
                    {
                        syncListener = null;
                        syncActive = false;
                        RunOnUiThread(delegate
                        {
                            if (!IsFinishing)
                                UpdateSyncButtonState();
                        });
                    }
                }
            });
        }
        catch (Exception ex)
        {
            StopWiFiSync();
            ShowMessage((L10n.Get("error.start_sync_failed") + " ") + ex.Message);
        }
    }

    private SyncPlan ResolveSyncPlan(string summary, string remoteName, bool requireSyncActive)
    {
        SyncPlan plan = new SyncPlan { Cancelled = true };
        using (ManualResetEventSlim completed = new ManualResetEventSlim(false))
        {
            try
            {
                RunOnUiThread(delegate
                {
                    if (IsFinishing)
                    {
                        completed.Set();
                        return;
                    }

                    LinearLayout root = new LinearLayout(this);
                    root.Orientation = Orientation.Vertical;
                    root.SetPadding(40, 24, 40, 8);

                    TextView summaryView = new TextView(this);
                    summaryView.Text = summary;
                    summaryView.SetTextIsSelectable(true);
                    ScrollView scroll = new ScrollView(this);
                    scroll.AddView(summaryView);
                    root.AddView(scroll, new LinearLayout.LayoutParams(
                        ViewGroup.LayoutParams.MatchParent,
                        (int)(280 * Resources.DisplayMetrics.Density)));

                    CheckBox addBox = new CheckBox(this);
                    addBox.Text = (L10n.Get("sync.add_only_on") + " ") + remoteName;
                    addBox.Checked = true;
                    root.AddView(addBox);

                    CheckBox removeBox = new CheckBox(this);
                    removeBox.Text = (L10n.Get("sync.delete_local_missing_on") + " ") + remoteName;
                    removeBox.Checked = false;
                    root.AddView(removeBox);

                    TextView conflictLabel = new TextView(this);
                    conflictLabel.Text = L10n.Get("sync.if_same_differs");
                    conflictLabel.SetPadding(0, 16, 0, 0);
                    root.AddView(conflictLabel);

                    RadioGroup conflictGroup = new RadioGroup(this);
                    RadioButton preferLocal = new RadioButton(this) { Id = View.GenerateViewId(), Text = L10n.Get("sync.keep_android_version") };
                    RadioButton preferRemote = new RadioButton(this) { Id = View.GenerateViewId(), Text = (L10n.Get("sync.take_version_from") + " ") + remoteName };
                    RadioButton askEach = new RadioButton(this) { Id = View.GenerateViewId(), Text = L10n.Get("sync.ask_per_record") };
                    conflictGroup.AddView(preferLocal);
                    conflictGroup.AddView(preferRemote);
                    conflictGroup.AddView(askEach);
                    preferLocal.Checked = true;
                    root.AddView(conflictGroup);

                    new AlertDialog.Builder(this)
                        .SetTitle((L10n.Get("label.preview_colon") + " ") + remoteName)
                        .SetView(root)
                        .SetCancelable(false)
                        .SetPositiveButton(L10n.Get("button.apply"), delegate
                        {
                            plan.Cancelled = false;
                            plan.AddIncoming = addBox.Checked;
                            plan.RemoveLocalOnly = removeBox.Checked;
                            if (preferRemote.Checked)
                                plan.ConflictPolicy = SyncConflictPolicy.PreferIncoming;
                            else if (askEach.Checked)
                                plan.ConflictPolicy = SyncConflictPolicy.AskEach;
                            else
                                plan.ConflictPolicy = SyncConflictPolicy.PreferLocal;
                            completed.Set();
                        })
                        .SetNegativeButton(L10n.Get("button.cancel"), delegate
                        {
                            plan.Cancelled = true;
                            completed.Set();
                        })
                        .Show();
                });
            }
            catch
            {
                completed.Set();
                throw;
            }

            while (!completed.Wait(1000))
            {
                if (requireSyncActive && !syncActive)
                {
                    plan.Cancelled = true;
                    return plan;
                }
            }
        }
        return plan;
    }

    private string GetSelectedFile()
    {
        return RecordPresenter.GetSelectedFile(selectedSection);
    }

    private string FormatDetails(string[] row)
    {
        return RecordPresenter.FormatDetails(selectedSection, row, allRows, Cur());
    }

    private void RecordSelected(object sender, AdapterView.ItemClickEventArgs e)
    {
        if (e.Position < 0 || e.Position >= visibleRows.Count)
            return;
        selectedRecordPosition = e.Position;
        UpdateRecordActions();
        string[] row = visibleRows[e.Position];
        int sourceIndex = visibleIndexes[e.Position];
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("label.record"))
            .SetMessage(FormatDetails(row))
            .SetPositiveButton(L10n.Get("button.close"), delegate { })
            .SetNeutralButton(L10n.Get("button.edit"), delegate { ShowRecordEditor(true, row, sourceIndex); })
            .SetNegativeButton(L10n.Get("button.delete"), delegate { ConfirmDelete(row, sourceIndex); })
            .Show();
    }

    private void AddRecord()
    {
        if (selectedSection == Fuel || selectedSection == Repairs || selectedSection == Expenses)
        {
            string type = selectedSection == Fuel ? RecordTemplates.TypeFuel
                : selectedSection == Repairs ? RecordTemplates.TypeRepair
                : RecordTemplates.TypeExpense;
            List<RecordTemplate> templates = RecordTemplates.ListByType(DataDirectory, type);
            if (templates.Count > 0)
            {
                string[] labels = { L10n.Get("button.blank_form"), L10n.Get("button.from_template_ellipsis") };
                new AlertDialog.Builder(this)
                    .SetTitle(L10n.Get("button.add"))
                    .SetItems(labels, delegate(object sender, DialogClickEventArgs e)
                    {
                        if (e.Which == 1)
                            AddRecordFromTemplate(type);
                        else
                            AddRecordBlank();
                    })
                    .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
                    .Show();
                return;
            }
        }
        AddRecordBlank();
    }

    private void AddRecordBlank()
    {
        if (selectedSection == Fuel)
        {
            ShowRecordEditor(false, new string[]
            {
                DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                currentCar, LastCarMileage(currentCar), "", "", LastFuelPricePerLiter(currentCar), "", "1"
            }, -1);
        }
        else if (selectedSection == Repairs)
        {
            List<string> categories = ExpenseDataStore.LoadRepairCategories(DataDirectory);
            if (categories.Count == 0)
            {
                ShowMessage(L10n.Get("error.add_repair_category_first"));
                ManageRepairCategories();
                return;
            }
            ShowRecordEditor(false, new string[]
            {
                DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                currentCar, LastCarMileage(currentCar), categories[0], "", "", "1", "", ""
            }, -1);
        }
        else if (selectedSection == Expenses)
        {
            List<string> categories = ExpenseDataStore.LoadExpenseCategories(DataDirectory);
            if (categories.Count == 0)
            {
                ShowMessage(L10n.Get("error.add_expense_category_first"));
                ManageExpenseCategories();
                return;
            }
            ShowRecordEditor(false, new string[]
            {
                DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                currentCar, categories[0], "", "", ""
            }, -1);
        }
        else
        {
            ShowRecordEditor(false, new string[]
            {
                DateTime.Today.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                "", "", "", "", "", "", ""
            }, -1);
        }
    }

    private void AddRecordFromTemplate(string type)
    {
        List<RecordTemplate> templates = RecordTemplates.ListByType(DataDirectory, type);
        if (templates.Count == 0)
        {
            ShowMessage(L10n.Get("msg.no_templates_save_from_form"));
            AddRecordBlank();
            return;
        }
        string[] labels = new string[templates.Count];
        for (int i = 0; i < templates.Count; i++)
            labels[i] = templates[i].Name;
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("button.apply_template"))
            .SetItems(labels, delegate(object sender, DialogClickEventArgs e)
            {
                if (e.Which < 0 || e.Which >= templates.Count)
                    return;
                RecordTemplate tpl = templates[e.Which];
                string date = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                string[] entity = RecordTemplates.BuildEntityRow(tpl, date, currentCar);
                if (type == RecordTemplates.TypeFuel)
                {
                    List<string> fields = new List<string>(entity);
                    while (fields.Count < 8)
                        fields.Add("");
                    if (fields[7].Length == 0)
                        fields[7] = "1";
                    if (fields[5].Length == 0)
                        fields[5] = LastFuelPricePerLiter(currentCar);
                    if (fields[2].Length == 0)
                        fields[2] = LastCarMileage(currentCar);
                    entity = fields.ToArray();
                }
                else if (type == RecordTemplates.TypeRepair)
                {
                    List<string> fields = new List<string>(entity);
                    while (fields.Count < 9)
                        fields.Add("");
                    if (fields[2].Length == 0)
                        fields[2] = LastCarMileage(currentCar);
                    entity = fields.ToArray();
                }
                ShowRecordEditor(false, entity, -1);
            })
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .Show();
    }

    private void SaveTemplateFromValues(string type, string[] values)
    {
        EditText nameBox = new EditText(this) { Hint = L10n.Get("label.template_name") };
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("button.save_template"))
            .SetView(nameBox)
            .SetPositiveButton(L10n.Get("button.save"), delegate
            {
                try
                {
                    RecordTemplate item = new RecordTemplate();
                    item.Type = type;
                    item.Name = (nameBox.Text ?? "").Trim();
                    item.Payload = RecordTemplates.PayloadFromEntity(type, values);
                    RecordTemplates.Upsert(DataDirectory, item);
                    ShowMessage((L10n.Get("msg.template_saved_colon") + " ") + item.Name);
                }
                catch (Exception ex)
                {
                    ShowMessage(ex.Message);
                }
            })
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .Show();
    }

    private void ShowTripReport()
    {
        List<string[]> trips = ExpenseDataStore.LoadOptional(DataDirectory, ExpenseDataCodec.TripsFile);
        decimal personal = 0;
        decimal work = 0;
        int count = 0;
        for (int i = 0; i < trips.Count; i++)
        {
            string[] content = RecordIds.StripId(trips[i]);
            if (content.Length < 7 ||
                !String.Equals(content[1] ?? "", currentCar, StringComparison.OrdinalIgnoreCase))
                continue;
            decimal startKm, endKm;
            if (!TryNumber(content[2], out startKm) || !TryNumber(content[3], out endKm) || endKm < startKm)
                continue;
            decimal distance = endKm - startKm;
            if (TripPurpose.IsWork(content[4]))
                work += distance;
            else
                personal += distance;
            count++;
        }
        ShowMessage((L10n.Get("trips.report_title_dot") + " ") + currentCar +
            ("\n" + L10n.Get("label.quantity_colon") + " ") + count +
            ("\n" + L10n.Get("report.personal_colon") + " ") + Money(personal) + (" " + L10n.Get("unit.km")) +
            ("\n" + L10n.Get("report.work_colon") + " ") + Money(work) + (" " + L10n.Get("unit.km")) +
            ("\n" + L10n.Get("report.total_colon") + " ") + Money(personal + work) + (" " + L10n.Get("unit.km")));
    }

    private void ShowTripEntry()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_or_create_first"));
            return;
        }
        List<string> cars = ExpenseDataStore.LoadCarNames(DataDirectory);
        if (cars.Count == 0)
        {
            ShowMessage(L10n.Get("error.no_cars"));
            return;
        }
        string car = ToSettings.ResolvePreferredCar(DataDirectory, cars, currentCar);
        List<EditorField> fields = new List<EditorField>
        {
            EditorField.Date(L10n.Get("label.date"), DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), true),
            EditorField.Option(L10n.Get("label.vehicle"), car, cars.ToArray(), true),
            EditorField.Number(L10n.Get("label.odometer_start_km"), "", true),
            EditorField.Number(L10n.Get("label.odometer_end_km"), "", true),
            EditorField.Option(L10n.Get("label.purpose_alt"), "Личный", new string[] { "Личный", "Работа" }, false),
            EditorField.Text(L10n.Get("label.driver"), "", false),
            EditorField.Text(L10n.Get("label.comment"), "", false)
        };

        RenderEditor(L10n.Get("title.new_trip"), fields,
            delegate(string[] values)
            {
                if (values == null || values.Length < 7)
                    throw new InvalidOperationException(L10n.Get("error.fill_trip_required"));
                decimal startKm, endKm;
                if (!TryNumber(values[2], out startKm) || startKm < 0 ||
                    !TryNumber(values[3], out endKm) || endKm < startKm)
                    throw new InvalidOperationException(L10n.Get("error.trip_odometer_range"));
                string[] trip = { values[0], values[1], values[2], values[3], values[4], values[5], values[6] };
                ExpenseDataStore.AddRecord(DataDirectory, ExpenseDataCodec.TripsFile, trip);
                SetCurrentCar(trip[1]);
                RefreshRecords();
                ShowMessage((L10n.Get("msg.trip_saved") + " ") + Money(endKm - startKm) + (" " + L10n.Get("unit.km")));
            }, false);
    }

    private void ShowQuickFuelEntry()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_or_create_first"));
            return;
        }
        List<string> cars = ExpenseDataStore.LoadCarNames(DataDirectory);
        if (cars.Count == 0)
        {
            ShowMessage(L10n.Get("error.no_cars_add"));
            return;
        }
        string car = ToSettings.ResolvePreferredCar(DataDirectory, cars, currentCar);
        string lastKm = LastCarMileage(car);
        string lastPrice = LastFuelPricePerLiter(car);
        bool lastFull = LastFuelFullTank(car);
        List<EditorField> fields = new List<EditorField>
        {
            EditorField.Option(L10n.Get("label.vehicle"), car, cars.ToArray(), true),
            EditorField.Number(
                lastKm.Length > 0 ? L10n.Get("label.odometer_last_record") : L10n.Get("label.odometer_km"),
                lastKm, true),
            EditorField.Number(L10n.Get("label.liters"), "", true),
            EditorField.Number((L10n.Get("label.cost_comma") + " ") + Cur(), "", true),
            EditorField.Number((L10n.Get("label.price_per_liter_comma") + " ") + Cur(), lastPrice, false),
            EditorField.Check(L10n.Get("label.full_tank"), lastFull)
        };

        Func<string[], string> mileageConfirm = delegate(string[] values)
        {
            string[] fuelLike =
            {
                DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                values[0], values[1], values[2], values[3]
            };
            return MileageWarningForSave(fuelLike, "fuel.dat", -1);
        };

        RenderEditor(L10n.Get("button.quick_fuel"), fields,
            delegate(string[] values)
            {
                if (values == null || values.Length < 6)
                    throw new InvalidOperationException(L10n.Get("error.fill_all_required"));
                decimal km, liters, cost, price;
                if (!TryNumber(values[1], out km) || km < 0 ||
                    !TryNumber(values[2], out liters) || liters <= 0 ||
                    !TryNumber(values[3], out cost) || cost <= 0 ||
                    ((!String.IsNullOrEmpty(values[4])) &&
                        (!TryNumber(values[4], out price) || price <= 0)))
                    throw new InvalidOperationException(L10n.Get("error.check_fuel_values"));
                string[] fuel = RecordPresenter.NormalizeFuelValues(BuildQuickFuelRow(values));
                ExpenseDataStore.AddRecord(DataDirectory, "fuel.dat", fuel);
                SetCurrentCar(fuel[1]);
                SaveSelectedSection(Fuel);
                UpdateSectionButtons();
                RefreshRecords();
                RefreshServiceNotifications();
                string tankHint = CarsMeta.TankNearHint(DataDirectory, fuel[1], fuel[3]);
                if (tankHint != null)
                    ShowMessage(tankHint);
            }, false, null, mileageConfirm, null);
        WireQuickFuelPrice(fields);
    }

    private static string[] BuildQuickFuelRow(string[] values)
    {
        return RecordPresenter.BuildQuickFuelRow(values);
    }

    private void WireQuickFuelPrice(List<EditorField> fields)
    {
        if (fields == null || fields.Count < 5)
            return;
        EditorDialogHelper.WireFuelPriceAutoCalc(fields[2], fields[3], fields[4]);
    }

    private bool LastFuelFullTank(string car)
    {
        return RecordPresenter.LastFuelFullTank(DataDirectory, car);
    }

    private void EditDefaultCar()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_or_create_first"));
            return;
        }
        List<string> cars = ExpenseDataStore.LoadCarNames(DataDirectory);
        if (cars.Count == 0)
        {
            ShowMessage(L10n.Get("error.no_cars"));
            return;
        }
        string current = ToSettings.GetDefaultCar(DataDirectory);
        List<string> labels = new List<string> { L10n.Get("common.not_set") };
        labels.AddRange(cars);
        int selected = 0;
        for (int i = 0; i < cars.Count; i++)
            if (String.Equals(cars[i], current, StringComparison.OrdinalIgnoreCase))
                selected = i + 1;
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("label.default_car_full"))
            .SetSingleChoiceItems(labels.ToArray(), selected, delegate(object sender, DialogClickEventArgs e)
            {
                selected = e.Which;
            })
            .SetPositiveButton(L10n.Get("button.save"), delegate
            {
                string name = selected <= 0 ? "" : cars[selected - 1];
                ToSettings.SetDefaultCar(DataDirectory, name);
                if (name.Length > 0)
                {
                    SetCurrentCar(name);
                    RefreshRecords();
                }
                ShowMessage(name.Length == 0
                    ? L10n.Get("msg.default_car_cleared")
                    : (L10n.Get("msg.default_car_set") + " ") + name);
            })
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .Show();
    }

    private void EditSelectedRecord()
    {
        int index = selectedRecordPosition;
        if (index < 0 || index >= visibleRows.Count)
        {
            ShowMessage(L10n.Get("hint.tap_record_to_select"));
            return;
        }
        ShowRecordEditor(true, visibleRows[index], visibleIndexes[index]);
    }

    private void DeleteSelectedRecord()
    {
        int index = selectedRecordPosition;
        if (index < 0 || index >= visibleRows.Count)
        {
            ShowMessage(L10n.Get("hint.tap_record_to_select"));
            return;
        }
        ConfirmDelete(visibleRows[index], visibleIndexes[index]);
    }

    private void ShowRecordEditor(bool editing, string[] row, int sourceIndex)
    {
        string fileName = GetSelectedFile();
        bool supportReceipt = selectedSection == Fuel || selectedSection == Repairs || selectedSection == Expenses;
        string receiptId = null;
        if (supportReceipt)
        {
            row = RecordIds.EnsureId(row, RecordIds.PrefixForFile(fileName));
            receiptId = RecordIds.GetId(row);
        }
        List<EditorField> fields = BuildRecordEditorFields(editing, row);

        Func<string[], string> mileageConfirm = null;
        if (selectedSection == Fuel || selectedSection == Repairs)
        {
            mileageConfirm = delegate(string[] values)
            {
                return MileageWarningForSave(values, fileName, editing ? sourceIndex : -1);
            };
        }

        string templateType = selectedSection == Fuel ? RecordTemplates.TypeFuel
            : selectedSection == Repairs ? RecordTemplates.TypeRepair
            : selectedSection == Expenses ? RecordTemplates.TypeExpense
            : null;
        RenderEditor(editing ? L10n.Get("title.edit_record") : L10n.Get("title.new_record"), fields,
            delegate(string[] values)
            {
                if (selectedSection == Utilities && !RecordPresenter.HasUtilityAmount(values))
                    throw new InvalidOperationException(L10n.Get("error.enter_at_least_one_amount"));
                if (selectedSection == Fuel)
                    values = RecordPresenter.NormalizeFuelValues(values);
                if (supportReceipt && !String.IsNullOrEmpty(receiptId))
                    values = RecordIds.WithId(RecordIds.StripId(values), receiptId);
                if (editing)
                    ExpenseDataStore.UpdateRecord(DataDirectory, fileName, sourceIndex, values);
                else
                    ExpenseDataStore.AddRecord(DataDirectory, fileName, values);

                if (selectedSection != Utilities)
                    SetCurrentCar(values[1]);
                RefreshRecords();
                RefreshServiceNotifications();
                if (selectedSection == Fuel && values.Length > 3)
                {
                    string tankHint = CarsMeta.TankNearHint(DataDirectory, values[1], values[3]);
                    if (tankHint != null)
                        ShowMessage(tankHint);
                }
            }, selectedSection == Fuel, receiptId, mileageConfirm, templateType);
    }

    private List<EditorField> BuildRecordEditorFields(bool editing, string[] row)
    {
        List<EditorField> fields = new List<EditorField>();
        if (selectedSection == Fuel)
        {
            fields.Add(EditorField.Date(L10n.Get("label.date"), row[0], true));
            fields.Add(EditorField.Option(L10n.Get("label.vehicle"), row[1],
                ExpenseDataStore.LoadCarNames(DataDirectory).ToArray(), true));
            fields.Add(EditorField.Number(
                !editing && row[2].Length > 0 ? L10n.Get("label.odometer_last_record") : L10n.Get("label.odometer_km"),
                row[2], true));
            fields.Add(EditorField.Number(L10n.Get("label.liters"), row[3], true));
            fields.Add(EditorField.Number((L10n.Get("label.cost_comma") + " ") + Cur(), row[4], true));
            fields.Add(EditorField.Number((L10n.Get("label.price_per_liter_comma") + " ") + Cur(), FieldAt(row, 5), false));
            fields.Add(EditorField.Text(L10n.Get("label.comment"), FieldAt(row, 6), false));
            string fullTank = FieldAt(row, 7);
            if (fullTank.Length == 0) fullTank = "1";
            fields.Add(EditorField.Check(L10n.Get("label.full_tank"), fullTank != "0"));
            string purpose = ExpenseDataCodec.GetPurpose(row);
            fields.Add(EditorField.Option(L10n.Get("label.purpose_hint"), purpose, PurposeFieldOptions(purpose), false));
            string station = ExpenseDataCodec.GetStation(row);
            fields.Add(EditorField.Suggest(L10n.Get("label.station_brand"), station, StationFieldOptions(station), false));
        }
        else if (selectedSection == Repairs)
        {
            fields.Add(EditorField.Date(L10n.Get("label.date"), row[0], true));
            fields.Add(EditorField.Option(L10n.Get("label.vehicle"), row[1],
                ExpenseDataStore.LoadCarNames(DataDirectory).ToArray(), true));
            fields.Add(EditorField.Number(
                !editing && row[2].Length > 0 ? L10n.Get("label.odometer_last_record") : L10n.Get("label.odometer_km"),
                row[2], false));
            fields.Add(EditorField.Option(L10n.Get("label.category"), row[3],
                ExpenseDataStore.LoadRepairCategories(DataDirectory).ToArray(), true));
            fields.Add(EditorField.Text(L10n.Get("label.product_part"), row[4], true));
            fields.Add(EditorField.Text(L10n.Get("label.item_name"), row[5], false));
            fields.Add(EditorField.Number(L10n.Get("label.quantity"), row[6], true));
            fields.Add(EditorField.Number((L10n.Get("label.amount_comma") + " ") + Cur(), row[7], true));
            fields.Add(EditorField.Text(L10n.Get("label.comment"), row[8], false, true));
        }
        else if (selectedSection == Expenses)
        {
            string[] content = RecordIds.StripId(row);
            fields.Add(EditorField.Date(L10n.Get("label.date"), FieldAt(content, 0), true));
            fields.Add(EditorField.Option(L10n.Get("label.vehicle"), FieldAt(content, 1),
                ExpenseDataStore.LoadCarNames(DataDirectory).ToArray(), true));
            fields.Add(EditorField.Option(L10n.Get("label.category"), FieldAt(content, 2),
                ExpenseDataStore.LoadExpenseCategories(DataDirectory).ToArray(), true));
            fields.Add(EditorField.Text(L10n.Get("label.name"), FieldAt(content, 3), true));
            fields.Add(EditorField.Number((L10n.Get("label.amount_comma") + " ") + Cur(), FieldAt(content, 4), true));
            fields.Add(EditorField.Text(L10n.Get("label.comment"), FieldAt(content, 5), false, true));
        }
        else
        {
            fields.Add(EditorField.Month(L10n.Get("label.month"), row[0], true));
            for (int i = 0; i < ExpenseDataStore.UtilityLabels.Length; i++)
                fields.Add(EditorField.Number(ExpenseDataStore.GetUtilityLabel(i) + ", " + Cur(), row[i + 1], false));
        }
        return fields;
    }

    private static string FieldAt(string[] row, int index)
    {
        return RecordPresenter.FieldAt(row, index);
    }

    private static string[] PurposeFieldOptions(string current)
    {
        return RecordPresenter.PurposeFieldOptions(current);
    }

    private string[] StationFieldOptions(string current)
    {
        return RecordPresenter.StationFieldOptions(DataDirectory, current);
    }

    private string LastCarMileage(string car)
    {
        return MileageAdvisor.LastCarMileage(DataDirectory, car);
    }

    private string LastFuelPricePerLiter(string car)
    {
        return RecordPresenter.LastFuelPricePerLiter(DataDirectory, car);
    }

    private string MileageWarningForSave(string[] values, string fileName, int excludeIndex)
    {
        return MileageAdvisor.MileageWarningForSave(DataDirectory, values, fileName, excludeIndex);
    }

    private void ShowGlobalSearch()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.load_or_create_first"));
            return;
        }
        EditText queryBox = new EditText(this) { Hint = L10n.Get("hint.search_query") };
        queryBox.SetSingleLine(true);
        LinearLayout layout = new LinearLayout(this) { Orientation = Orientation.Vertical };
        layout.SetPadding(Dp(12), Dp(8), Dp(12), Dp(4));
        layout.AddView(queryBox, UiTheme.MatchWrap());
        ListView resultsList = new ListView(this);
        layout.AddView(resultsList, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, Dp(280)));

        List<SearchHit> hits = new List<SearchHit>();
        ArrayAdapter<string> adapter = new ArrayAdapter<string>(this,
            AndroidLayout.SimpleListItem1, new List<string>());
        resultsList.Adapter = adapter;

        AlertDialog dialog = new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("title.search"))
            .SetView(layout)
            .SetNegativeButton(L10n.Get("button.close"), delegate { })
            .Create();

        Action runSearch = delegate
        {
            string q = (queryBox.Text ?? "").Trim();
            hits.Clear();
            adapter.Clear();
            if (q.Length == 0)
            {
                adapter.NotifyDataSetChanged();
                return;
            }
            hits.AddRange(GlobalSearchService.FindHits(DataDirectory, q));
            for (int i = 0; i < hits.Count; i++)
                adapter.Add(hits[i].Label);
            adapter.NotifyDataSetChanged();
        };
        queryBox.TextChanged += delegate { runSearch(); };
        resultsList.ItemClick += delegate(object sender, AdapterView.ItemClickEventArgs e)
        {
            if (e.Position < 0 || e.Position >= hits.Count)
                return;
            SearchHit hit = hits[e.Position];
            dialog.Dismiss();
            OpenSearchHit(hit);
        };
        dialog.Show();
    }

    private void OpenSearchHit(SearchHit hit)
    {
        if (!String.IsNullOrEmpty(hit.Car))
            SetCurrentCar(hit.Car);
        SelectSection(hit.Section);
        for (int i = 0; i < visibleIndexes.Count; i++)
        {
            if (visibleIndexes[i] != hit.SourceIndex)
                continue;
            int visiblePos = i;
            int sourceIdx = visibleIndexes[i];
            string[] visibleRow = visibleRows[i];
            selectedRecordPosition = visiblePos;
            recordList.SetSelection(visiblePos);
            UpdateRecordActions();
            new AlertDialog.Builder(this)
                .SetTitle(L10n.Get("label.record"))
                .SetMessage(FormatDetails(visibleRow))
                .SetPositiveButton(L10n.Get("button.close"), delegate { })
                .SetNeutralButton(L10n.Get("button.edit"), delegate
                {
                    ShowRecordEditor(true, visibleRow, sourceIdx);
                })
                .Show();
            return;
        }
        ShowMessage(L10n.Get("msg.record_hidden_by_filter"));
    }

    private void RenderEditor(string title, List<EditorField> fields, Action<string[]> save,
        bool wireFuelPrice = false, string receiptRecordId = null,
        Func<string[], string> confirmMessage = null, string templateType = null)
    {
        ScrollView scroll = new ScrollView(this);
        LinearLayout form = new LinearLayout(this) { Orientation = Orientation.Vertical };
        form.SetPadding(Dp(8), Dp(4), Dp(8), Dp(4));

        for (int i = 0; i < fields.Count; i++)
            EditorDialogHelper.AddEditorField(this, form, fields[i]);

        if (wireFuelPrice && fields.Count >= 7)
            EditorDialogHelper.WireFuelPriceAutoCalc(fields[3], fields[4], fields[5]);

        if (!String.IsNullOrEmpty(receiptRecordId))
            AddReceiptControls(form, receiptRecordId);

        LinearLayout buttons = UiTheme.NewRow(this);
        Button saveButton = CreateButton(L10n.Get("button.save"), null, null);
        Button cancelButton = CreateButton(L10n.Get("button.cancel"), null, null);
        buttons.AddView(saveButton, UiTheme.WeightedButton());
        buttons.AddView(cancelButton, UiTheme.WeightedButton());
        form.AddView(buttons, UiTheme.MatchWrap());
        if (!String.IsNullOrEmpty(templateType))
        {
            Button templateButton = CreateButton(L10n.Get("button.save_template"), null, null);
            templateButton.Click += delegate
            {
                string validationError;
                string[] values = EditorDialogHelper.ReadEditorValues(fields, out validationError);
                if (validationError != null)
                {
                    ShowMessage(validationError);
                    return;
                }
                if (templateType == RecordTemplates.TypeFuel)
                    values = RecordPresenter.NormalizeFuelValues(values);
                SaveTemplateFromValues(templateType, values);
            };
            form.AddView(templateButton, UiTheme.MatchWrap());
        }
        scroll.AddView(form);

        AlertDialog dialog = new AlertDialog.Builder(this)
            .SetTitle(title)
            .SetView(scroll)
            .Create();
        saveButton.Click += delegate
        {
            string validationError;
            string[] values = EditorDialogHelper.ReadEditorValues(fields, out validationError);
            if (validationError != null)
            {
                ShowMessage(validationError);
                return;
            }
            Action commit = delegate
            {
                try
                {
                    save(values);
                    editorReceiptId = null;
                    editorReceiptThumb = null;
                    dialog.Dismiss();
                }
                catch (Exception ex)
                {
                    ShowMessage((L10n.Get("error.save_failed") + " ") + ex.Message);
                }
            };
            string confirm = confirmMessage != null ? confirmMessage(values) : null;
            if (!String.IsNullOrEmpty(confirm))
            {
                new AlertDialog.Builder(this)
                    .SetTitle(L10n.Get("label.odometer"))
                    .SetMessage(confirm)
                    .SetPositiveButton(L10n.Get("button.yes"), delegate { commit(); })
                    .SetNegativeButton(L10n.Get("button.no"), delegate { })
                    .Show();
                return;
            }
            commit();
        };
        cancelButton.Click += delegate
        {
            editorReceiptId = null;
            editorReceiptThumb = null;
            dialog.Dismiss();
        };
        dialog.Show();
    }

    private void AddReceiptControls(LinearLayout form, string recordId)
    {
        editorReceiptId = recordId;
        TextView label = new TextView(this) { Text = L10n.Get("button.attach_receipt") };
        label.SetTextColor(UiTheme.Navy);
        label.SetPadding(0, Dp(8), 0, Dp(4));
        form.AddView(label, UiTheme.MatchWrap());

        LinearLayout row = UiTheme.NewRow(this);
        editorReceiptThumb = new ImageView(this);
        editorReceiptThumb.SetScaleType(ImageView.ScaleType.CenterCrop);
        LinearLayout.LayoutParams thumbParams = new LinearLayout.LayoutParams(Dp(72), Dp(72));
        thumbParams.RightMargin = Dp(8);
        row.AddView(editorReceiptThumb, thumbParams);
        Button photoButton = CreateButton(L10n.Get("button.photo"), null, delegate { ChooseReceiptSource(); });
        row.AddView(photoButton, UiTheme.WeightedButton());
        form.AddView(row, UiTheme.MatchWrap());
        RefreshReceiptThumbnail();
    }

    private void ChooseReceiptSource()
    {
        if (String.IsNullOrEmpty(editorReceiptId))
        {
            ShowMessage(L10n.Get("error.open_record_for_photo_first"));
            return;
        }
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("button.attach_receipt"))
            .SetItems(new string[] { L10n.Get("button.camera"), L10n.Get("button.gallery"), L10n.Get("button.delete_receipt") },
                delegate(object sender, DialogClickEventArgs e)
                {
                    if (e.Which == 0)
                        CaptureReceiptPhoto();
                    else if (e.Which == 1)
                        PickReceiptFromGallery();
                    else if (e.Which == 2)
                    {
                        ReceiptStore.Delete(DataDirectory, editorReceiptId);
                        RefreshReceiptThumbnail();
                    }
                })
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .Show();
    }

    private void CaptureReceiptPhoto()
    {
        try
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.M)
            {
#pragma warning disable CA1416
                if (CheckSelfPermission(global::Android.Manifest.Permission.Camera) !=
                    global::Android.Content.PM.Permission.Granted)
                {
                    RequestPermissions(new string[] { global::Android.Manifest.Permission.Camera }, CameraPermissionRequest);
                    Toast.MakeText(this, L10n.Get("error.allow_camera_retry"), ToastLength.Long).Show();
                    return;
                }
#pragma warning restore CA1416
            }
            cameraCaptureFile = null;
            Intent intent = new Intent(MediaStore.ActionImageCapture);
            StartActivityForResult(intent, PhotoCameraRequest);
        }
        catch (Exception ex)
        {
            ShowMessage((L10n.Get("error.camera_unavailable") + " ") + ex.Message);
        }
    }

    private void PickReceiptFromGallery()
    {
        Intent intent = new Intent(Intent.ActionGetContent);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("image/*");
        StartActivityForResult(Intent.CreateChooser(intent, L10n.Get("button.attach_receipt")), PhotoGalleryRequest);
    }

    private void SaveReceiptFromUri(Uri uri)
    {
        if (String.IsNullOrEmpty(editorReceiptId) || uri == null)
            return;
        Stream input = ContentResolver.OpenInputStream(uri);
        if (input == null)
            throw new IOException(L10n.Get("error.open_image_failed"));
        using (input)
            ReceiptStore.SaveJpegFromStream(DataDirectory, editorReceiptId, input);
        RefreshReceiptThumbnail();
        Toast.MakeText(this, L10n.Get("msg.receipt_saved"), ToastLength.Short).Show();
    }

    private void SaveReceiptFromCamera(Intent data)
    {
        if (String.IsNullOrEmpty(editorReceiptId))
            return;
        if (cameraCaptureFile != null && cameraCaptureFile.Exists())
        {
            using (FileStream input = File.OpenRead(cameraCaptureFile.AbsolutePath))
                ReceiptStore.SaveJpegFromStream(DataDirectory, editorReceiptId, input);
            try { cameraCaptureFile.Delete(); } catch { }
            cameraCaptureFile = null;
            RefreshReceiptThumbnail();
            Toast.MakeText(this, L10n.Get("msg.receipt_saved"), ToastLength.Short).Show();
            return;
        }
        if (data != null && data.Extras != null)
        {
            Java.Lang.Object raw = data.Extras.Get("data");
            AndroidBitmap bitmap = raw as AndroidBitmap;
            if (bitmap != null)
            {
                ReceiptStore.SaveJpegFromBitmap(DataDirectory, editorReceiptId, bitmap);
                RefreshReceiptThumbnail();
                Toast.MakeText(this, L10n.Get("msg.receipt_saved"), ToastLength.Short).Show();
            }
        }
    }

    private void RefreshReceiptThumbnail()
    {
        if (editorReceiptThumb == null || String.IsNullOrEmpty(editorReceiptId))
            return;
        if (!ReceiptStore.Exists(DataDirectory, editorReceiptId))
        {
            editorReceiptThumb.SetImageDrawable(null);
            editorReceiptThumb.SetBackgroundColor(UiTheme.TabInactiveBackground);
            return;
        }
        string path = ReceiptStore.PathForId(DataDirectory, editorReceiptId);
        AndroidBitmap thumb = AndroidBitmapFactory.DecodeFile(path);
        if (thumb != null)
            editorReceiptThumb.SetImageBitmap(thumb);
        else
            editorReceiptThumb.SetBackgroundColor(UiTheme.TabInactiveBackground);
    }

    private void ConfirmDelete(string[] row, int sourceIndex)
    {
        string description = RecordPresenter.ConfirmDeleteDescription(selectedSection, row, Cur());
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("confirm.delete_record"))
            .SetMessage(description)
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .SetPositiveButton(L10n.Get("button.delete"), delegate
            {
                try
                {
                    ExpenseDataStore.DeleteRecord(DataDirectory, GetSelectedFile(), sourceIndex);
                    RefreshRecords();
                }
                catch (Exception ex)
                {
                    ShowMessage((L10n.Get("error.delete_record_failed") + " ") + ex.Message);
                }
            })
            .Show();
    }

    private void ManageRepairCategories()
    {
        ManageCategories(false);
    }

    private void ManageExpenseCategories()
    {
        ManageCategories(true);
    }

    private void ManageCategories(bool isExpense)
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_kpk_first"));
            return;
        }
        List<string> categories = isExpense
            ? ExpenseDataStore.LoadExpenseCategories(DataDirectory)
            : ExpenseDataStore.LoadRepairCategories(DataDirectory);
        AlertDialog.Builder builder = new AlertDialog.Builder(this)
            .SetTitle(isExpense ? L10n.Get("title.expense_categories") : L10n.Get("title.repair_categories"))
            .SetPositiveButton(L10n.Get("button.close"), delegate { })
            .SetNeutralButton(L10n.Get("button.add"), delegate { AddCategory(isExpense); });
        if (categories.Count > 0)
        {
            string[] names = categories.ToArray();
            builder.SetItems(names, delegate(object sender, DialogClickEventArgs e)
            {
                ShowCategoryActions(names[e.Which], isExpense);
            });
        }
        builder.Show();
    }

    private void ShowCategoryActions(string name, bool isExpense)
    {
        new AlertDialog.Builder(this)
            .SetTitle(name)
            .SetItems(new string[] { L10n.Get("button.rename"), L10n.Get("button.delete") },
                delegate(object sender, DialogClickEventArgs e)
                {
                    if (e.Which == 0)
                        RenameCategory(name, isExpense);
                    else
                        ConfirmDeleteCategory(name, isExpense);
                })
            .Show();
    }

    private void AddCategory(bool isExpense)
    {
        RenderEditor(L10n.Get("title.new_category"), new List<EditorField>
        {
            EditorField.Text(L10n.Get("label.name"), "", true)
        }, delegate(string[] values)
        {
            if (isExpense)
                ExpenseDataStore.AddExpenseCategory(DataDirectory, values[0]);
            else
                ExpenseDataStore.AddRepairCategory(DataDirectory, values[0]);
            RefreshRecords();
        });
    }

    private void RenameCategory(string oldName, bool isExpense)
    {
        RenderEditor(L10n.Get("title.rename_category"), new List<EditorField>
        {
            EditorField.Text(L10n.Get("label.new_name"), oldName, true)
        }, delegate(string[] values)
        {
            if (isExpense)
                ExpenseDataStore.RenameExpenseCategory(DataDirectory, oldName, values[0]);
            else
                ExpenseDataStore.RenameRepairCategory(DataDirectory, oldName, values[0]);
            if (filterCategory == oldName)
                filterCategory = values[0].Trim();
            RefreshRecords();
        });
    }

    private void ConfirmDeleteCategory(string name, bool isExpense)
    {
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("confirm.delete_category"))
            .SetMessage(L10n.Get("error.move_records_no_delete"))
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .SetPositiveButton(L10n.Get("button.delete"), delegate
            {
                try
                {
                    if (isExpense)
                        ExpenseDataStore.DeleteExpenseCategory(DataDirectory, name);
                    else
                        ExpenseDataStore.DeleteRepairCategory(DataDirectory, name);
                    if (filterCategory == name)
                        filterCategory = AllCategories;
                    RefreshRecords();
                }
                catch (Exception ex)
                {
                    ShowMessage((L10n.Get("error.delete_category_failed") + " ") + ex.Message);
                }
            })
            .Show();
    }

    private void ShowSummary()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_kpk_first"));
            return;
        }
        try
        {
            ScrollView scroll = new ScrollView(this);
            LinearLayout content = new LinearLayout(this) { Orientation = Orientation.Vertical };
            content.SetPadding(Dp(8), Dp(4), Dp(8), Dp(4));

            TextView chartTitle = new TextView(this)
            {
                Text = L10n.Get("title.expense_chart_12m"),
                TextSize = 15
            };
            chartTitle.SetTextColor(UiTheme.BrandRed);
            chartTitle.SetTypeface(null, AndroidTypefaceStyle.Bold);
            content.AddView(chartTitle, UiTheme.MatchWrap());

            MonthlyExpenseChartView chart = new MonthlyExpenseChartView(this);
            List<string> months;
            List<decimal[]> totals;
            SummaryService.BuildMonthlyChartData(DataDirectory, out months, out totals);
            chart.SetData(months, totals);
            LinearLayout.LayoutParams chartParams = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent, Dp(260));
            chartParams.TopMargin = Dp(4);
            chartParams.BottomMargin = Dp(8);
            content.AddView(chart, chartParams);

            Button compareButton = CreateButton(L10n.Get("button.compare_periods"), null, null);
            LinearLayout.LayoutParams compareParams = UiTheme.MatchWrap();
            compareParams.BottomMargin = Dp(8);
            content.AddView(compareButton, compareParams);

            Button reportButton = CreateButton(L10n.Get("title.period_report"), null, null);
            LinearLayout.LayoutParams reportParams = UiTheme.MatchWrap();
            reportParams.BottomMargin = Dp(8);
            content.AddView(reportButton, reportParams);

            TextView body = new TextView(this) { Text = BuildSummary(), TextSize = 14 };
            body.SetTextIsSelectable(true);
            body.SetTextColor(UiTheme.Navy);
            content.AddView(body, UiTheme.MatchWrap());
            scroll.AddView(content);
            string summaryText = body.Text;
            compareButton.Click += delegate { ShowPeriodCompare(); };
            reportButton.Click += delegate { ShowPeriodReport(); };
            new AlertDialog.Builder(this)
                .SetTitle((L10n.Get("title.summary_to_dot") + " ") + currentCar + CarsMeta.HeaderSuffix(DataDirectory, currentCar))
                .SetView(scroll)
                .SetPositiveButton(L10n.Get("button.share"), (sender, args) => { ShareSummaryText(summaryText); })
                .SetNeutralButton(L10n.Get("label.timeline"), delegate { ShowCarTimeline(currentCar); })
                .SetNegativeButton(L10n.Get("button.export"), (sender, args) => { ExportSummaryText(summaryText); })
                .Show();
        }
        catch (Exception ex)
        {
            ShowMessage((L10n.Get("error.build_summary_failed") + " ") + ex.Message);
        }
    }

    private void ShowPeriodCompare()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_kpk_first"));
            return;
        }
        string aFrom, aTo, bFrom, bTo;
        PeriodCompare.ThisVsPreviousMonth(out aFrom, out aTo, out bFrom, out bTo);
        new AlertDialog.Builder(this)
            .SetTitle((L10n.Get("compare.periods_dot") + " ") + currentCar)
            .SetItems(new string[]
            {
                L10n.Get("preset.this_month_last_month"),
                L10n.Get("preset.custom_dates")
            }, (sender, args) =>
            {
                if (args.Which == 0)
                    ShowPeriodCompareResult(aFrom, aTo, bFrom, bTo);
                else if (args.Which == 1)
                    PromptCustomPeriodCompare(aFrom, aTo, bFrom, bTo);
            })
            .SetNegativeButton(L10n.Get("button.close"), delegate { })
            .Show();
    }

    private void PromptCustomPeriodCompare(string aFrom, string aTo, string bFrom, string bTo)
    {
        RenderEditor(L10n.Get("title.periods_a_b"), new List<EditorField>
        {
            EditorField.Date(L10n.Get("compare.a_from"), aFrom, true),
            EditorField.Date(L10n.Get("compare.a_to"), aTo, true),
            EditorField.Date(L10n.Get("compare.b_from"), bFrom, true),
            EditorField.Date(L10n.Get("compare.b_to"), bTo, true)
        }, delegate(string[] raw)
        {
            if (String.CompareOrdinal(raw[0], raw[1]) > 0 ||
                String.CompareOrdinal(raw[2], raw[3]) > 0)
                throw new InvalidOperationException(L10n.Get("error.period_from_after_to"));
            ShowPeriodCompareResult(raw[0], raw[1], raw[2], raw[3]);
        }, false);
    }

    private void ShowPeriodCompareResult(string aFrom, string aTo, string bFrom, string bTo)
    {
        try
        {
            List<string[]> fuels = ExpenseDataStore.Load(DataDirectory, "fuel.dat");
            List<string[]> repairs = ExpenseDataStore.Load(DataDirectory, "repairs.dat");
            List<string[]> expenses = ExpenseDataStore.LoadOptional(DataDirectory, ExpenseDataCodec.ExpensesFile);
            List<string[]> utilities = ExpenseDataStore.Load(DataDirectory, "utilities.dat");
            PeriodCompare.Totals a = PeriodCompare.Build(currentCar, fuels, repairs, expenses, utilities, aFrom, aTo);
            PeriodCompare.Totals b = PeriodCompare.Build(currentCar, fuels, repairs, expenses, utilities, bFrom, bTo);
            string text = PeriodCompare.FormatComparison(
                a, b,
                PeriodCompare.FormatRangeLabel(aFrom, aTo),
                PeriodCompare.FormatRangeLabel(bFrom, bTo),
                Cur(), Money, "\n");
            ScrollView scroll = UiTheme.CreateScrollableText(this, text);
            new AlertDialog.Builder(this)
                .SetTitle((L10n.Get("compare.short_dot") + " ") + currentCar)
                .SetView(scroll)
                .SetPositiveButton(L10n.Get("button.ok"), delegate { })
                .Show();
        }
        catch (Exception ex)
        {
            ShowMessage((L10n.Get("error.compare_periods_failed") + " ") + ex.Message);
        }
    }

    private void ShareSummaryText(string text)
    {
        ShareSummaryText(text, (L10n.Get("summary.file_prefix_dot") + " ") + currentCar, L10n.Get("title.share_summary"));
    }

    private void ShareSummaryText(string text, string subject, string chooserTitle)
    {
        if (String.IsNullOrEmpty(text))
            return;
        Intent share = new Intent(Intent.ActionSend);
        share.SetType("text/plain");
        share.PutExtra(Intent.ExtraSubject, subject);
        share.PutExtra(Intent.ExtraText, text);
        StartActivity(Intent.CreateChooser(share, chooserTitle));
    }

    private void ShareSummaryHtml(string html, string subject)
    {
        if (String.IsNullOrEmpty(html))
            return;
        Intent share = new Intent(Intent.ActionSend);
        share.SetType("text/html");
        share.PutExtra(Intent.ExtraSubject, subject);
        share.PutExtra(Intent.ExtraText, html);
        share.PutExtra(Intent.ExtraHtmlText, html);
        StartActivity(Intent.CreateChooser(share, L10n.Get("button.share_html")));
    }

    private void ExportSummaryText(string text)
    {
        ExportSummaryText(text,
            "Summary_" + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".txt",
            "text/plain");
    }

    private void ExportSummaryText(string text, string fileName, string mime)
    {
        if (String.IsNullOrEmpty(text))
            return;
        pendingSummaryText = text;
        Intent intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType(String.IsNullOrEmpty(mime) ? "text/plain" : mime);
        intent.PutExtra(Intent.ExtraTitle, fileName);
        StartActivityForResult(intent, SummaryExportRequest);
    }

    private void ShowPeriodReport()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_kpk_first"));
            return;
        }
        string from, to, prevFrom, prevTo;
        PeriodCompare.ThisVsPreviousMonth(out from, out to, out prevFrom, out prevTo);
        new AlertDialog.Builder(this)
            .SetTitle((L10n.Get("report.title_dot") + " ") + currentCar)
            .SetItems(new string[]
            {
                L10n.Get("preset.this_month"),
                L10n.Get("preset.last_month"),
                L10n.Get("preset.custom_dates")
            }, (sender, args) =>
            {
                if (args.Which == 0)
                    ShowPeriodReportResult(from, to);
                else if (args.Which == 1)
                    ShowPeriodReportResult(prevFrom, prevTo);
                else if (args.Which == 2)
                    PromptCustomPeriodReport(from, to);
            })
            .SetNegativeButton(L10n.Get("button.close"), delegate { })
            .Show();
    }

    private void PromptCustomPeriodReport(string from, string to)
    {
        RenderEditor(L10n.Get("title.report_period"), new List<EditorField>
        {
            EditorField.Date(L10n.Get("label.from"), from, true),
            EditorField.Date(L10n.Get("label.to"), to, true)
        }, delegate(string[] raw)
        {
            if (String.CompareOrdinal(raw[0], raw[1]) > 0)
                throw new InvalidOperationException(L10n.Get("error.date_from_after_to"));
            ShowPeriodReportResult(raw[0], raw[1]);
        }, false);
    }

    private void ShowPeriodReportResult(string from, string to)
    {
        try
        {
            List<string[]> fuels = ExpenseDataStore.Load(DataDirectory, "fuel.dat");
            List<string[]> repairs = ExpenseDataStore.Load(DataDirectory, "repairs.dat");
            List<string[]> expenses = ExpenseDataStore.LoadOptional(DataDirectory, ExpenseDataCodec.ExpensesFile);
            List<string[]> utilities = ExpenseDataStore.Load(DataDirectory, "utilities.dat");
            PeriodCompare.Totals totals = PeriodCompare.Build(currentCar, fuels, repairs, expenses, utilities, from, to);
            List<string[]> trips = ExpenseDataStore.LoadOptional(DataDirectory, ExpenseDataCodec.TripsFile);
            PeriodCompare.AddTripKm(totals, currentCar, trips, from, to);
            PeriodCompare.ApplyBudget(totals, ToSettings.GetBudgetMonth(DataDirectory), from, to);
            string text = PeriodReport.FormatText(currentCar, from, to, totals, Cur(), Money, "\n");
            string html = PeriodReport.FormatHtml(currentCar, from, to, totals, Cur(), Money);
            string range = PeriodCompare.FormatRangeLabel(from, to);
            string subject = (L10n.Get("report.file_prefix_dot") + " ") + currentCar + " · " + range;

            ScrollView scroll = UiTheme.CreateScrollableText(this, text);
            new AlertDialog.Builder(this)
                .SetTitle((L10n.Get("report.short_dot") + " ") + currentCar)
                .SetView(scroll)
                .SetPositiveButton(L10n.Get("button.share"), (sender, args) =>
                {
                    ShareSummaryText(text, subject, L10n.Get("title.share_report"));
                })
                .SetNeutralButton("HTML", (sender, args) =>
                {
                    new AlertDialog.Builder(this)
                        .SetTitle(L10n.Get("report.html_title"))
                        .SetItems(new string[]
                        {
                            L10n.Get("button.share_html"),
                            L10n.Get("button.save_html")
                        }, (s2, a2) =>
                        {
                            if (a2.Which == 0)
                                ShareSummaryHtml(html, subject);
                            else if (a2.Which == 1)
                                ExportSummaryText(html, "Report_" + from + "_" + to + ".html", "text/html");
                        })
                        .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
                        .Show();
                })
                .SetNegativeButton(L10n.Get("button.save"), (sender, args) =>
                {
                    ExportSummaryText(text, "Report_" + from + "_" + to + ".txt", "text/plain");
                })
                .Show();
        }
        catch (Exception ex)
        {
            ShowMessage((L10n.Get("error.build_report_failed") + " ") + ex.Message);
        }
    }

    private string BuildSummary()
    {
        List<string[]> fuels = ExpenseDataStore.Load(DataDirectory, "fuel.dat");
        List<string[]> repairs = ExpenseDataStore.Load(DataDirectory, "repairs.dat");
        List<string[]> expenses = ExpenseDataStore.LoadOptional(DataDirectory, ExpenseDataCodec.ExpensesFile);
        List<string[]> utilities = ExpenseDataStore.Load(DataDirectory, "utilities.dat");
        List<string> cars = ExpenseDataStore.LoadCarNames(DataDirectory);
        string currency = Cur();
        string yearPrefix = DateTime.Now.ToString("yyyy", CultureInfo.InvariantCulture);

        StringBuilder result = new StringBuilder();
        Dictionary<string, decimal[]> monthlyTotals;
        decimal yearFuel, yearRepair, yearExpense, yearUtility;
        decimal currentMileage, lastOilMileage, lastTimingMileage;
        string lastOilDate, lastTimingDate, monthKey;
        decimal monthCarSpend, monthUtilitySpend;

        SummaryService.AppendOverviewBeforeBudget(
            result, DataDirectory, currentCar, currency,
            fuels, repairs, expenses, utilities,
            out monthlyTotals,
            out yearFuel, out yearRepair, out yearExpense, out yearUtility,
            out currentMileage, out lastOilMileage, out lastTimingMileage,
            out lastOilDate, out lastTimingDate,
            out monthKey, out monthCarSpend, out monthUtilitySpend);

        AppendBudgetBlock(result, "\n", monthKey, monthCarSpend, monthUtilitySpend);
        SummaryService.AppendYearAndMonthlyBreakdown(
            result, currency, yearPrefix, yearFuel, yearRepair, yearExpense, yearUtility, monthlyTotals);

        result.Append("\n\n").Append(CarCompare.FormatBlock(
            CarCompare.Build(cars, fuels, repairs, expenses), currency, Money));

        ToIntervals toIntervals = ToSettings.Load(DataDirectory);
        result
            .Append(("\n\n" + L10n.Get("forecast.current_odometer_colon") + " ")).Append(Money(currentMileage)).Append((" " + L10n.Get("unit.km")))
            .Append("\n").Append(MileageAdvisor.ServiceStatus(L10n.Get("service.oil_change"), currentMileage,
                lastOilMileage, lastOilDate, toIntervals.OilInterval, toIntervals.OilWarn))
            .Append("\n").Append(MileageAdvisor.ServiceStatus(L10n.Get("service.timing_belt"), currentMileage,
                lastTimingMileage, lastTimingDate, toIntervals.BeltInterval, toIntervals.BeltWarn));
        result.Append(ForecastInsights.FormatBlock(
            currentCar, fuels, repairs, currentMileage,
            lastOilMileage, lastTimingMileage,
            toIntervals.OilInterval, toIntervals.BeltInterval,
            DateTime.Today, "\n"));
        int warnDays = ToSettings.GetReminderWarnDays(DataDirectory);
        result.Append(DateReminders.FormatUpcomingBlock(DataDirectory, warnDays, DateTime.Today, "\n"));
        result.Append(CarNotes.FormatRecentBlock(DataDirectory, currentCar, 3, "\n"));
        return result.ToString();
    }

    private void ChooseImportFiles()
    {
        Intent intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        intent.PutExtra(Intent.ExtraAllowMultiple, true);
        StartActivityForResult(intent, ImportRequest);
    }

    private void ChooseExportFile()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_kpk_first"));
            return;
        }
        Intent intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/zip");
        intent.PutExtra(Intent.ExtraTitle,
            "KiloLedger_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".zip");
        StartActivityForResult(intent, ExportRequest);
    }

    private void ImportSelection(Intent selection)
    {
        List<Uri> uris = new List<Uri>();
        if (selection.ClipData != null)
            for (int i = 0; i < selection.ClipData.ItemCount; i++)
                uris.Add(selection.ClipData.GetItemAt(i).Uri);
        else if (selection.Data != null)
            uris.Add(selection.Data);
        if (uris.Count == 0)
            throw new InvalidDataException(L10n.Get("error.no_backup_files_selected"));

        string staging = Path.Combine(CacheDir.AbsolutePath, "import_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        bool awaitingConfirmation = false;
        try
        {
            for (int i = 0; i < uris.Count; i++)
            {
                string displayName = BackupTransferService.GetDisplayName(ContentResolver, uris[i]);
                if (displayName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    BackupTransferService.ImportZipStream(ContentResolver.OpenInputStream(uris[i]), staging, ValidateSnapshotJson);
                else if (displayName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || displayName.EndsWith(".xls", StringComparison.OrdinalIgnoreCase))
                    BackupTransferService.ImportXlsx(ContentResolver, uris[i], CacheDir.AbsolutePath, staging);
                else if (ExpenseDataCodec.IsDataFile(displayName))
                    BackupTransferService.CopyUriToFile(ContentResolver, uris[i], Path.Combine(staging, Path.GetFileName(displayName)));
            }

            ExpenseDataCodec.ValidateDirectory(staging);
            ExpenseDataStore.EnsureRepairCategories(staging);
            ConfirmImportedData(staging);
            awaitingConfirmation = true;
        }
        finally
        {
            if (!awaitingConfirmation)
                BackupTransferService.DeleteStaging(staging);
        }
    }

    private void ConfirmImportedData(string source)
    {
        List<string[]> cars = ExpenseDataCodec.ReadRows(Path.Combine(source, "cars.dat"));
        List<string[]> fuel = ExpenseDataCodec.ReadRows(Path.Combine(source, "fuel.dat"));
        List<string[]> repairs = ExpenseDataCodec.ReadRows(Path.Combine(source, "repairs.dat"));
        List<string[]> utilities = ExpenseDataCodec.ReadRows(Path.Combine(source, "utilities.dat"));
        List<string[]> expenses = ExpenseDataStore.LoadOptional(source, ExpenseDataCodec.ExpensesFile);
        List<string[]> templates = ExpenseDataStore.LoadOptional(source, ExpenseDataCodec.TemplatesFile);
        List<string[]> reminders = ExpenseDataStore.LoadOptional(source, ExpenseDataCodec.RemindersFile);
        List<string[]> notes = ExpenseDataStore.LoadOptional(source, ExpenseDataCodec.NotesFile);
        int receiptCount = 0;
        string receiptsDir = Path.Combine(source, "Receipts");
        if (Directory.Exists(receiptsDir))
            receiptCount = Directory.GetFiles(receiptsDir).Length;

        StringBuilder summary = new StringBuilder();
        summary.Append(L10n.Get("import.preview_header_cars")).Append(cars.Count).Append("): ");
        if (cars.Count == 0)
            summary.Append("—");
        else
        {
            for (int i = 0; i < cars.Count; i++)
            {
                if (i > 0) summary.Append(", ");
                summary.Append(cars[i][0]);
            }
        }
        summary.Append(("\n\n" + L10n.Get("summary.fuel_section_colon") + " ")).Append(fuel.Count)
            .Append(("\n" + L10n.Get("summary.repairs_section_colon") + " ")).Append(repairs.Count)
            .Append(("\n" + L10n.Get("summary.expenses_section_colon") + " ")).Append(expenses.Count)
            .Append(("\n" + L10n.Get("label.utilities_colon") + " ")).Append(utilities.Count)
            .Append(("\n" + L10n.Get("label.repair_cat_colon") + " "))
            .Append(ExpenseDataStore.LoadRepairCategories(source).Count);
        if (templates.Count > 0)
            summary.Append(("\n" + L10n.Get("label.templates_colon") + " ")).Append(templates.Count);
        if (reminders.Count > 0)
            summary.Append(("\n" + L10n.Get("summary.reminders_colon") + " ")).Append(reminders.Count);
        if (notes.Count > 0)
            summary.Append(("\n" + L10n.Get("summary.notes_colon") + " ")).Append(notes.Count);
        if (receiptCount > 0)
            summary.Append(("\n" + L10n.Get("label.receipt_photos_colon") + " ")).Append(receiptCount);
        summary.Append(IsCompleteData(DataDirectory)
            ? ("\n\n" + L10n.Get("hint.safety_backup_before_replace"))
            : ("\n\n" + L10n.Get("import.will_write_to_phone")));

        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("button.import_backup"))
            .SetMessage(summary.ToString())
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { BackupTransferService.DeleteStaging(source); })
            .SetPositiveButton(L10n.Get("button.replace_data"), delegate
            {
                try
                {
                    BackupTransferService.InstallImportedData(DataDirectory, source, DataFiles);
                    RefreshRecords();
                    ShowMessage(L10n.Get("msg.import_complete_phone"));
                }
                catch (Exception ex)
                {
                    ShowMessage((L10n.Get("error.import_failed_colon") + " ") + ex.Message);
                }
                finally
                {
                    BackupTransferService.DeleteStaging(source);
                }
            })
            .SetCancelable(false)
            .Show();
    }

    private static void ValidateSnapshotJson(string json)
    {
        if (String.IsNullOrEmpty(json))
            throw new InvalidDataException(L10n.Get("error.empty_snapshot"));
        if (json.IndexOf("\"schema\":\"kiloledger.snapshot\"", StringComparison.Ordinal) < 0 &&
            json.IndexOf("\"schema\": \"kiloledger.snapshot\"", StringComparison.Ordinal) < 0)
            throw new InvalidDataException(L10n.Get("error.unsupported_snapshot_schema"));
        if (json.IndexOf("\"schemaVersion\":1", StringComparison.Ordinal) < 0 &&
            json.IndexOf("\"schemaVersion\": 1", StringComparison.Ordinal) < 0)
            throw new InvalidDataException(L10n.Get("error.unsupported_snapshot_version"));
        if (json.IndexOf("\"createdUtc\"", StringComparison.Ordinal) < 0 ||
            json.IndexOf("\"deviceToken\"", StringComparison.Ordinal) < 0)
            throw new InvalidDataException(L10n.Get("error.snapshot_missing_meta"));
    }

    private void ExportTo(Uri destination)
    {
        if (destination == null)
            throw new InvalidDataException(L10n.Get("error.no_zip_save_location"));
        ExpenseDataStore.EnsureRepairCategories(DataDirectory);
        ToSettings.EnsureFile(DataDirectory);
        CarsMeta.EnsureFile(DataDirectory);
        RecordTemplates.EnsureFile(DataDirectory);
        DateReminders.EnsureFile(DataDirectory);
        CarNotes.EnsureFile(DataDirectory);
        RecordIds.EnsureDeletedFile(DataDirectory);
        ExpenseDataCodec.ValidateDirectory(DataDirectory);
        Stream output = ContentResolver.OpenOutputStream(destination);
        if (output == null)
            throw new IOException(L10n.Get("error.create_zip_failed"));
        using (output)
        using (ZipArchive archive = new ZipArchive(output, ZipArchiveMode.Create))
        {
            for (int i = 0; i < DataFiles.Length; i++)
            {
                string path = Path.Combine(DataDirectory, DataFiles[i]);
                if (!File.Exists(path))
                    continue;
                ZipArchiveEntry entry = archive.CreateEntry(DataFiles[i], CompressionLevel.Optimal);
                using (Stream entryStream = entry.Open())
                using (FileStream input = File.OpenRead(path))
                    input.CopyTo(entryStream);
            }
            ReceiptStore.AddFolderToZip(archive, DataDirectory);
            TripGpsTrackStore.AddFolderToZip(archive, DataDirectory);
            ZipArchiveEntry snapshotEntry = archive.CreateEntry("snapshot.json", CompressionLevel.Optimal);
            using (StreamWriter writer = new StreamWriter(snapshotEntry.Open(), new UTF8Encoding(false)))
                writer.Write(BuildSnapshotJson());
        }
        try { ToSettings.MarkBackupDone(DataDirectory); }
        catch { /* reminder stamp must not fail ZIP export */ }
    }

    private static bool IsCompleteData(string directory)
    {
        return ExpenseDataStore.HasCompleteCoreFiles(directory);
    }

    private static bool TryNumber(string value, out decimal number)
    {
        return NumberFormat.TryNumber(value, out number);
    }

    private static string Money(decimal value)
    {
        return NumberFormat.Money(value);
    }

    private void EnsureNotificationChannels()
    {
        NotificationHelper.EnsureChannel(this, ToReminderChannelId,
            L10n.Get("title.service_reminders"), L10n.Get("title.oil_and_belt"));
        NotificationHelper.EnsureChannel(this, BudgetChannelId,
            L10n.Get("label.monthly_budget"), L10n.Get("notif.budget_exceeded_body"));
        NotificationHelper.EnsureChannel(this, DateReminderChannelId,
            L10n.Get("title.date_reminders"), L10n.Get("hint.insurance_inspection_other"));
    }

    private void RefreshDateReminderNotifications()
    {
        if (!ExpenseDataStore.HasCompleteCoreFiles(DataDirectory))
            return;
        EnsureNotificationChannels();
        MaybeRequestNotificationPermission();
        NotificationManager manager = (NotificationManager)GetSystemService(NotificationService);
        if (manager == null)
            return;

        int warnDays = ToSettings.GetReminderWarnDays(DataDirectory);
        List<DateReminder> due = DateReminders.ListDueWithin(DataDirectory, warnDays, DateTime.Today);
        if (due.Count == 0)
        {
            manager.Cancel(DateReminderNotificationId);
            return;
        }

        StringBuilder text = new StringBuilder();
        int limit = Math.Min(due.Count, 5);
        for (int i = 0; i < limit; i++)
        {
            if (i > 0) text.Append("; ");
            text.Append(DateReminders.FormatLine(due[i], DateTime.Today));
        }
        if (due.Count > limit)
            text.Append((" " + L10n.Get("summary.and_more") + " ")).Append(due.Count - limit);

        NotificationHelper.Notify(manager, this, typeof(MainActivity), DateReminderChannelId,
            DateReminderNotificationId, L10n.Get("notif.reminders_title_open") + due.Count + ")",
            text.ToString(), Resource.Drawable.icon);
    }

    private void AppendBudgetBlock(StringBuilder result, string nl, string monthKey,
        decimal spent, decimal utilitiesMonth)
    {
        SummaryService.AppendBudgetBlock(result, DataDirectory, Cur(), nl, monthKey, spent, utilitiesMonth);
    }

    private void RefreshBudgetNotification()
    {
        if (!ExpenseDataStore.HasCompleteCoreFiles(DataDirectory))
            return;
        EnsureNotificationChannels();
        MaybeRequestNotificationPermission();
        NotificationManager manager = (NotificationManager)GetSystemService(NotificationService);
        if (manager == null)
            return;

        decimal budget = ToSettings.GetBudgetMonth(DataDirectory);
        if (budget <= 0)
        {
            manager.Cancel(BudgetNotificationId);
            return;
        }

        decimal spent, utilitiesMonth;
        SummaryService.ComputeMonthSpend(DataDirectory, out spent, out utilitiesMonth);
        if (spent < budget)
        {
            manager.Cancel(BudgetNotificationId);
            return;
        }

        string monthKey = DateTime.Now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        string text = (L10n.Get("label.spent") + " ") + Money(spent) + " / " + Money(budget) + " " + Cur() +
            (" " + L10n.Get("common.for_preposition") + " ") + monthKey +
            (" " + L10n.Get("summary.utilities_paren_open") + " ") + Money(utilitiesMonth) + " " + Cur() +
            (" " + L10n.Get("summary.separately_close"));

        NotificationHelper.Notify(manager, this, typeof(MainActivity), BudgetChannelId,
            BudgetNotificationId, L10n.Get("notif.budget_exceeded_title"), text, Resource.Drawable.icon);
    }

    private void RefreshServiceNotifications()
    {
        ToIntervals intervals = ToSettings.Load(DataDirectory);
        if (!ExpenseDataStore.HasCompleteCoreFiles(DataDirectory))
            return;
        EnsureNotificationChannels();
        MaybeRequestNotificationPermission();

        List<string> cars = ExpenseDataStore.LoadCarNames(DataDirectory);
        List<string[]> fuels = ExpenseDataStore.Load(DataDirectory, "fuel.dat");
        List<string[]> repairs = ExpenseDataStore.Load(DataDirectory, "repairs.dat");
        NotificationManager manager = (NotificationManager)GetSystemService(NotificationService);
        if (manager == null)
            return;
        for (int i = 0; i < cars.Count; i++)
        {
            string car = cars[i];
            decimal currentMileage, lastOilMileage, lastTimingMileage;
            string lastOilDate, lastTimingDate;
            MileageAdvisor.ComputeServiceMileage(car, fuels, repairs,
                out currentMileage, out lastOilMileage, out lastTimingMileage,
                out lastOilDate, out lastTimingDate);

            PostServiceNotification(manager, car, L10n.Get("service.oil_short"), L10n.Get("service.oil"),
                currentMileage, lastOilMileage, intervals.OilInterval, intervals.OilWarn, 1000 + i * 10);
            PostServiceNotification(manager, car, L10n.Get("service.belt_short"), L10n.Get("service.timing_belt"),
                currentMileage, lastTimingMileage, intervals.BeltInterval, intervals.BeltWarn, 1001 + i * 10);
        }
    }

    private void MaybeRequestNotificationPermission()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            return;
        if (CheckSelfPermission(global::Android.Manifest.Permission.PostNotifications) ==
            global::Android.Content.PM.Permission.Granted)
            return;
        RequestPermissions(new string[] { global::Android.Manifest.Permission.PostNotifications }, NotificationPermissionRequest);
    }

    private void PostServiceNotification(
        NotificationManager manager,
        string car,
        string categoryLabel,
        string shortName,
        decimal currentMileage,
        decimal lastMileage,
        decimal interval,
        decimal warningDistance,
        int notificationId)
    {
        if (lastMileage <= 0)
        {
            manager.Cancel(notificationId);
            return;
        }
        decimal since = currentMileage - lastMileage;
        string text;
        if (since >= interval)
            text = (L10n.Get("notif.due_now_title") + " ") + shortName + " — " + car;
        else if (since >= interval - warningDistance)
            text = (L10n.Get("notif.due_soon_title") + " ") + shortName + (" " + L10n.Get("forecast.dash_remaining") + " ") +
                Money(interval - since) + (" " + L10n.Get("unit.km_dot") + " ") + car;
        else
        {
            manager.Cancel(notificationId);
            return;
        }

        NotificationHelper.Notify(manager, this, typeof(MainActivity), ToReminderChannelId,
            notificationId, "KiloLedger · " + categoryLabel, text, Resource.Drawable.icon);
    }

    private string Cur()
    {
        return ToSettings.GetCurrency(DataDirectory);
    }

    private void OpenExternalUrl(string url)
    {
        try
        {
            StartActivity(new Intent(Intent.ActionView, Uri.Parse(url)));
        }
        catch (Exception ex)
        {
            ShowMessage(url + "\n\n" + ex.Message);
        }
    }

    private string ResolveAppVersion()
    {
        string version = "1.39.4";
        try
        {
            var info = PackageManager.GetPackageInfo(PackageName, 0);
            if (info != null && !String.IsNullOrEmpty(info.VersionName))
                version = info.VersionName;
        }
        catch { }
        return version;
    }

    private void ShowAbout()
    {
        string version = ResolveAppVersion();
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("title.about"))
            .SetMessage((L10n.Get("about.android_version_prefix") + " ") + version +
                ("\n\n" + L10n.Get("about.tagline")) +
                ("\n" + L10n.Get("about.platforms_line")) +
                ("\n\n" + L10n.Get("onboarding.forecast_feature")) +
                ("\n" + L10n.Get("onboarding.passport_templates_feature")) +
                ("\n" + L10n.Get("onboarding.reminders_feature")) +
                ("\n" + L10n.Get("onboarding.notes_feature")) +
                ("\n" + L10n.Get("onboarding.station_feature")) +
                ("\n" + L10n.Get("onboarding.chart_feature")) +
                ("\n" + L10n.Get("onboarding.receipts_feature")) +
                ("\n" + L10n.Get("onboarding.full_tank_feature")) +
                ("\n\n" + L10n.Get("about.website_label") + "\nhttps://github.com/Dolfst/KiloLedger") +
                ("\n\n" + L10n.Get("about.support_hint")) +
                ("\n" + L10n.Get("button.support_boosty") + "\n" + BoostySupportUrl))
            .SetNeutralButton(L10n.Get("button.support_boosty"), delegate
            {
                OpenExternalUrl(BoostySupportUrl);
            })
            .SetPositiveButton(L10n.Get("button.ok"), delegate { })
            .Show();
    }

    private void ManageDateReminders()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_data_first"));
            return;
        }
        DateReminders.EnsureFile(DataDirectory);
        List<DateReminder> list = DateReminders.ListAll(DataDirectory);
        string message = DateReminders.FormatAllBlock(DataDirectory, DateTime.Today, "\n");
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("label.reminders"))
            .SetMessage(message)
            .SetPositiveButton(L10n.Get("button.add"), (sender, args) => { AddDateReminder(); })
            .SetNeutralButton(list.Count > 0 ? L10n.Get("button.delete_ellipsis") : L10n.Get("button.close"), (sender, args) =>
            {
                if (list.Count > 0)
                    DeleteDateReminder(list);
            })
            .SetNegativeButton(L10n.Get("button.ok"), delegate { })
            .Show();
    }

    private void ManageCarNotes()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_data_first"));
            return;
        }
        CarNotes.EnsureFile(DataDirectory);
        string car = String.IsNullOrEmpty(currentCar) ? "" : currentCar;
        List<CarNote> list = CarNotes.ListForCar(DataDirectory, car);
        string message = CarNotes.FormatAllBlock(DataDirectory, car, "\n");
        new AlertDialog.Builder(this)
            .SetTitle(String.IsNullOrEmpty(car) ? L10n.Get("label.notes") : (L10n.Get("title.notes_dot") + " ") + car)
            .SetMessage(message)
            .SetPositiveButton(L10n.Get("button.add"), (sender, args) => { AddCarNote(); })
            .SetNeutralButton(list.Count > 0 ? L10n.Get("button.edit_ellipsis") : L10n.Get("button.close"), (sender, args) =>
            {
                if (list.Count > 0)
                    EditOrDeleteCarNote(list);
            })
            .SetNegativeButton(L10n.Get("button.ok"), delegate { })
            .Show();
    }

    private void AddCarNote()
    {
        string car = String.IsNullOrEmpty(currentCar) ? "" : currentCar;
        string defaultDate = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        RenderEditor(L10n.Get("title.new_note"), new List<EditorField>
        {
            EditorField.Date(L10n.Get("label.date"), defaultDate, true),
            EditorField.Text(L10n.Get("label.vehicle"), car, true),
            EditorField.Text(L10n.Get("label.text"), "", true, true)
        }, delegate(string[] raw)
        {
            CarNote item = new CarNote { Date = raw[0], Car = raw[1], Text = raw[2] };
            CarNotes.Upsert(DataDirectory, item);
            ShowMessage(L10n.Get("msg.note_saved"));
        }, false);
    }

    private void EditOrDeleteCarNote(List<CarNote> list)
    {
        if (list == null || list.Count == 0)
            return;
        string[] labels = new string[list.Count];
        for (int i = 0; i < list.Count; i++)
            labels[i] = CarNotes.FormatLine(list[i]);
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("prompt.select_note"))
            .SetItems(labels, (sender, args) =>
            {
                if (args.Which < 0 || args.Which >= list.Count)
                    return;
                CarNote item = list[args.Which];
                new AlertDialog.Builder(this)
                    .SetTitle(CarNotes.FormatLine(item))
                    .SetMessage(item.Text ?? "")
                    .SetPositiveButton(L10n.Get("button.edit"), (s2, a2) => { EditCarNote(item); })
                    .SetNeutralButton(L10n.Get("button.delete"), (s2, a2) =>
                    {
                        if (!String.IsNullOrEmpty(item.Id))
                            CarNotes.DeleteById(DataDirectory, item.Id);
                        ShowMessage(L10n.Get("msg.deleted"));
                    })
                    .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
                    .Show();
            })
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .Show();
    }

    private void EditCarNote(CarNote item)
    {
        if (item == null)
            return;
        RenderEditor(L10n.Get("button.edit_note"), new List<EditorField>
        {
            EditorField.Date(L10n.Get("label.date"), item.Date ?? "", true),
            EditorField.Text(L10n.Get("label.vehicle"), item.Car ?? "", true),
            EditorField.Text(L10n.Get("label.text"), item.Text ?? "", true, true)
        }, delegate(string[] raw)
        {
            item.Date = raw[0];
            item.Car = raw[1];
            item.Text = raw[2];
            CarNotes.Upsert(DataDirectory, item);
            ShowMessage(L10n.Get("msg.note_saved"));
        }, false);
    }

    private void AddDateReminder()
    {
        string car = String.IsNullOrEmpty(currentCar) ? "" : currentCar;
        string defaultDate = DateTime.Today.AddDays(30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        RenderEditor(L10n.Get("title.new_reminder"), new List<EditorField>
        {
            EditorField.Date(L10n.Get("label.date"), defaultDate, true),
            EditorField.Text(L10n.Get("label.vehicle"), car, true),
            EditorField.Text(L10n.Get("label.name"), "", true),
            EditorField.Option(L10n.Get("label.type"), DateReminders.TypeLabelRu(DateReminders.TypeInsurance),
                new string[] { L10n.Get("reminder.insurance"), L10n.Get("reminder.inspection"), L10n.Get("reminder.custom") }, true)
        }, delegate(string[] raw)
        {
            DateReminder item = new DateReminder
            {
                Date = raw[0],
                Car = raw[1],
                Title = raw[2],
                Type = DateReminders.NormalizeType(raw[3])
            };
            DateReminders.Upsert(DataDirectory, item);
            RefreshDateReminderNotifications();
            ShowMessage(L10n.Get("msg.reminder_saved"));
        }, false);
    }

    private void DeleteDateReminder(List<DateReminder> list)
    {
        if (list == null || list.Count == 0)
            return;
        string[] labels = new string[list.Count];
        for (int i = 0; i < list.Count; i++)
            labels[i] = DateReminders.FormatLine(list[i], DateTime.Today);
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("button.delete_reminder"))
            .SetItems(labels, (sender, args) =>
            {
                if (args.Which < 0 || args.Which >= list.Count)
                    return;
                DateReminder item = list[args.Which];
                if (!String.IsNullOrEmpty(item.Id))
                    DateReminders.DeleteById(DataDirectory, item.Id);
                RefreshDateReminderNotifications();
                ShowMessage(L10n.Get("msg.deleted"));
            })
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .Show();
    }

    private void EditReminderWarnDays()
    {
        int days = ToSettings.GetReminderWarnDays(DataDirectory);
        RenderEditor(L10n.Get("label.reminder_term"), new List<EditorField>
        {
            EditorField.Number(L10n.Get("label.days_until_due_default14"),
                days.ToString(CultureInfo.InvariantCulture), true)
        }, delegate(string[] raw)
        {
            decimal value;
            if (!TryNumber(raw[0], out value) || value < 0 || value > 3650 || value != Math.Floor(value))
                throw new InvalidOperationException(L10n.Get("error.term_0_3650"));
            ToSettings.SetReminderWarnDays(DataDirectory, (int)value);
            RefreshDateReminderNotifications();
            ShowMessage((L10n.Get("label.warn_before") + " ") + ((int)value) + (" " + L10n.Get("msg.days_before_date")));
        }, false);
    }

    private void ShowMessage(string message)
    {
        bool looksLikeError = message != null && (
            message.IndexOf("не удалось", StringComparison.OrdinalIgnoreCase) >= 0 ||
            message.IndexOf("не выполнен", StringComparison.OrdinalIgnoreCase) >= 0 ||
            message.IndexOf("Ошибка", StringComparison.OrdinalIgnoreCase) >= 0 ||
            message.IndexOf("Сначала", StringComparison.OrdinalIgnoreCase) >= 0 ||
            message.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
            message.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 ||
            message.IndexOf("first", StringComparison.OrdinalIgnoreCase) >= 0 ||
            message.IndexOf("échec", StringComparison.OrdinalIgnoreCase) >= 0 ||
            message.IndexOf("fehler", StringComparison.OrdinalIgnoreCase) >= 0 ||
            message.IndexOf('\n') >= 0 ||
            message.Length > 120);
        if (!looksLikeError)
        {
            Toast.MakeText(this, message, ToastLength.Long).Show();
            return;
        }
        new AlertDialog.Builder(this)
            .SetTitle("KiloLedger")
            .SetMessage(message)
            .SetPositiveButton(L10n.Get("button.ok"), delegate { })
            .Show();
    }

    private void EditToIntervals()
    {
        ToIntervals values = ToSettings.Load(DataDirectory);
        RenderEditor(L10n.Get("label.service_intervals"), new List<EditorField>
        {
            EditorField.Number(L10n.Get("label.oil_interval_km"),
                values.OilInterval.ToString(CultureInfo.InvariantCulture), true),
            EditorField.Number(L10n.Get("label.oil_warn_km"),
                values.OilWarn.ToString(CultureInfo.InvariantCulture), true),
            EditorField.Number(L10n.Get("label.belt_interval_km"),
                values.BeltInterval.ToString(CultureInfo.InvariantCulture), true),
            EditorField.Number(L10n.Get("label.belt_warn_km"),
                values.BeltWarn.ToString(CultureInfo.InvariantCulture), true)
        }, delegate(string[] raw)
        {
            decimal oilInterval, oilWarn, beltInterval, beltWarn;
            if (!TryNumber(raw[0], out oilInterval) || oilInterval <= 0 ||
                !TryNumber(raw[1], out oilWarn) || oilWarn <= 0 ||
                !TryNumber(raw[2], out beltInterval) || beltInterval <= 0 ||
                !TryNumber(raw[3], out beltWarn) || beltWarn <= 0)
                throw new InvalidOperationException(L10n.Get("error.enter_positive_numbers"));
            values.OilInterval = oilInterval;
            values.OilWarn = oilWarn;
            values.BeltInterval = beltInterval;
            values.BeltWarn = beltWarn;
            ToSettings.Save(DataDirectory, values);
            RefreshServiceNotifications();
            ShowMessage(L10n.Get("msg.intervals_saved"));
        }, false);
    }

    private void EditCurrency()
    {
        string current = ToSettings.GetCurrency(DataDirectory);
        RenderEditor(L10n.Get("label.currency"), new List<EditorField>
        {
            EditorField.Text(L10n.Get("label.currency_examples"), current, true)
        }, delegate(string[] raw)
        {
            ToSettings.SetCurrency(DataDirectory, raw[0]);
            RefreshRecords();
            RefreshServiceNotifications();
            ShowMessage((L10n.Get("msg.currency_colon") + " ") + ToSettings.GetCurrency(DataDirectory) +
                L10n.Get("msg.currency_no_recalc"));
        }, false);
    }

    private void EditLanguage()
    {
        string current = ToSettings.GetLanguage(DataDirectory);
        List<string> languages = new List<string>(L10n.GetAvailableLanguages());
        int currentIndex = languages.IndexOf(current);
        if (currentIndex < 0) currentIndex = 0;

        string[] displayNames = new string[languages.Count];
        for (int i = 0; i < languages.Count; i++)
            displayNames[i] = L10n.GetLanguageDisplayName(languages[i]) + " (" + languages[i] + ")";
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("dialog.language"))
            .SetSingleChoiceItems(displayNames, currentIndex, (sender, args) =>
            {
                string selected = languages[args.Which];
                ToSettings.SetLanguage(DataDirectory, selected);
                LocalizationManager.SetLanguage(selected);
                ((AlertDialog)sender).Dismiss();
                Recreate();
            })
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .Show();
    }

    private void EditBudget()
    {
        decimal budget = ToSettings.GetBudgetMonth(DataDirectory);
        decimal warnPct = ToSettings.GetBudgetWarnPct(DataDirectory);
        RenderEditor(L10n.Get("label.monthly_budget"), new List<EditorField>
        {
            EditorField.Number(L10n.Get("label.limit_0_off"),
                budget.ToString(CultureInfo.InvariantCulture), true),
            EditorField.Number(L10n.Get("label.warn_pct"),
                warnPct.ToString(CultureInfo.InvariantCulture), true)
        }, delegate(string[] raw)
        {
            decimal monthLimit, pct;
            if (!TryNumber(raw[0], out monthLimit) || monthLimit < 0)
                throw new InvalidOperationException(L10n.Get("error.limit_invalid"));
            if (!TryNumber(raw[1], out pct) || pct <= 0 || pct > 100)
                throw new InvalidOperationException(L10n.Get("error.warn_pct_range"));
            ToSettings.SetBudget(DataDirectory, monthLimit, pct);
            RefreshBudgetNotification();
            if (monthLimit <= 0)
                ShowMessage(L10n.Get("msg.budget_disabled"));
            else
                ShowMessage((L10n.Get("summary.monthly_budget_colon") + " ") + Money(monthLimit) + " " + Cur() +
                    (L10n.Get("summary.warn_from") + " ") + Money(pct) + "%.");
        }, false);
    }

    private void EditBackupReminder()
    {
        int days = ToSettings.GetBackupRemindDays(DataDirectory);
        RenderEditor(L10n.Get("title.backup_reminder"), new List<EditorField>
        {
            EditorField.Number(L10n.Get("label.days_off_default7"),
                days.ToString(CultureInfo.InvariantCulture), true)
        }, delegate(string[] raw)
        {
            decimal value;
            if (!TryNumber(raw[0], out value) || value < 0 || value > 3650 || value != Math.Floor(value))
                throw new InvalidOperationException(L10n.Get("error.interval_0_3650"));
            ToSettings.SetBackupRemindDays(DataDirectory, (int)value);
            if (value <= 0)
                ShowMessage(L10n.Get("msg.backup_reminder_off"));
            else
                ShowMessage((L10n.Get("label.backup_remind_if_none") + " ") + ((int)value) +
                    (" " + L10n.Get("reminder.days_and_longer_dot")));
        }, false);
    }

    private string BuildSnapshotJson()
    {
        string token = ToSettings.GetOrCreateSnapshotDeviceToken(DataDirectory);
        string created = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",
            CultureInfo.InvariantCulture);
        string version = ResolveAppVersion();
        return "{\"schema\":\"kiloledger.snapshot\",\"schemaVersion\":1,\"appVersion\":" +
            QuoteSnapshotJson(version) + ",\"createdUtc\":" + QuoteSnapshotJson(created) +
            ",\"deviceToken\":" + QuoteSnapshotJson(token) + "}";
    }

    private static string QuoteSnapshotJson(string value)
    {
        if (value == null) value = "";
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"")
            .Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
    }

    private void MaybeShowBackupReminder()
    {
        try
        {
            if (!IsCompleteData(DataDirectory))
                return;
            if (!ToSettings.ShouldShowBackupReminder(DataDirectory))
                return;
            ToSettings.MarkBackupNagShown(DataDirectory);
            int days = ToSettings.DaysSinceLastBackup(DataDirectory);
            string age = days < 0 ? L10n.Get("summary.no_backup_yet")
                : ((L10n.Get("forecast.elapsed") + " ") + days + (" " + L10n.Get("unit.days_short")));
            new AlertDialog.Builder(this)
                .SetTitle(L10n.Get("title.backup"))
                .SetMessage(L10n.Get("reminder.backup_overdue_open") + age + ").\n" +
                    L10n.Get("hint.recommend_full_zip_or_phone"))
                .SetPositiveButton(L10n.Get("button.export_zip_short"), (sender, args) => { ChooseExportFile(); })
                .SetNeutralButton(L10n.Get("button.later"), delegate { })
                .Show();
        }
        catch
        {
            // soft reminder must not break resume
        }
    }

    private void InitializeLanguage()
    {
        try
        {
            string language = ToSettings.GetLanguage(DataDirectory);
            LocalizationManager.SetLanguage(language);
        }
        catch
        {
            LocalizationManager.SetLanguage("ru");
        }
    }
}
