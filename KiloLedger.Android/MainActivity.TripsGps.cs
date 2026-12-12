using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using KiloLedger.Localization;
using Android.App;
using Android.Content;
using Android.Locations;
using Android.OS;
using Android.Views;
using Android.Widget;
using Uri = global::Android.Net.Uri;

namespace KiloLedger.Android;

public sealed partial class MainActivity
{
    private const int TripGpxImportRequest = 1006;
    private const int LocationPermissionRequest = 120;
    private static bool pendingGpsStartAfterPermission;

    private void ShowTripMenu()
    {
        new AlertDialog.Builder(this)
            .SetTitle(L10n.Get("button.trip"))
            .SetItems(new string[]
            {
                L10n.Get("trips.manual_entry"),
                L10n.Get("trips.record_gps"),
                L10n.Get("trips.import_gpx")
            }, delegate(object sender, DialogClickEventArgs e)
            {
                if (e.Which == 0)
                    ShowTripEntry();
                else if (e.Which == 1)
                    BeginGpsTripRecording();
                else if (e.Which == 2)
                    PickGpxFile();
            })
            .SetNegativeButton(L10n.Get("button.cancel"), delegate { })
            .Show();
    }

    private void BeginGpsTripRecording()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_or_create_first"));
            return;
        }
        if (TripGpsSession.IsActive)
        {
            new AlertDialog.Builder(this)
                .SetTitle(L10n.Get("trips.gps_active_title"))
                .SetMessage(TripGpsSession.StatusText())
                .SetPositiveButton(L10n.Get("button.stop_gps"), delegate { FinishGpsTripRecording(); })
                .SetNegativeButton(L10n.Get("button.ok"), delegate { })
                .Show();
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
            EditorField.Option(L10n.Get("label.vehicle"), car, cars.ToArray(), true),
            EditorField.Number(L10n.Get("label.odometer_start_km"), LastCarMileage(car), true),
            EditorField.Option(L10n.Get("label.purpose_alt"), L10n.Get("purpose.personal"),
                new string[] { L10n.Get("purpose.personal"), L10n.Get("purpose.work") }, false),
            EditorField.Text(L10n.Get("label.driver"), "", false)
        };
        RenderEditor(L10n.Get("trips.record_gps"), fields,
            delegate(string[] values)
            {
                if (values == null || values.Length < 4)
                    throw new InvalidOperationException(L10n.Get("error.fill_trip_required"));
                decimal startKm;
                if (!TryNumber(values[1], out startKm) || startKm < 0)
                    throw new InvalidOperationException(L10n.Get("error.trip_odometer_range"));
                if (!EnsureLocationReadyForGps())
                    return;
                if (!EnsureLocationPermissionForGps())
                {
                    pendingGpsStartAfterPermission = true;
                    SaveSetting("gps_pending_car", values[0]);
                    SaveSetting("gps_pending_start_km", values[1]);
                    SaveSetting("gps_pending_purpose", values[2]);
                    SaveSetting("gps_pending_driver", values[3]);
                    return;
                }
                StartGpsService(values[0], startKm, values[2], values[3]);
            }, false);
    }

    private bool EnsureLocationReadyForGps()
    {
        LocationManager manager = (LocationManager)GetSystemService(LocationService);
        if (manager == null)
        {
            ShowMessage(L10n.Get("error.gps_location_off"));
            return false;
        }
        bool enabled = manager.IsProviderEnabled(LocationManager.GpsProvider) ||
            manager.IsProviderEnabled(LocationManager.NetworkProvider);
        if (enabled)
            return true;
        ShowMessage(L10n.Get("error.gps_location_off"));
        return false;
    }

    private bool EnsureLocationPermissionForGps()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.M)
            return true;
#pragma warning disable CA1416
        bool fine = CheckSelfPermission(global::Android.Manifest.Permission.AccessFineLocation) ==
            global::Android.Content.PM.Permission.Granted;
        if (fine)
            return true;
        var permissions = new List<string> { global::Android.Manifest.Permission.AccessFineLocation };
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
            permissions.Add(global::Android.Manifest.Permission.AccessCoarseLocation);
        RequestPermissions(permissions.ToArray(), LocationPermissionRequest);
        Toast.MakeText(this, L10n.Get("error.allow_location_retry"), ToastLength.Long).Show();
#pragma warning restore CA1416
        return false;
    }

    private void StartGpsService(string car, decimal startKm, string purpose, string driver)
    {
        Directory.CreateDirectory(DataDirectory);
        TripGpsSession.Start(DataDirectory, car, startKm, purpose, driver);
        SetCurrentCar(car);
        Intent intent = new Intent(this, typeof(TripGpsForegroundService));
        intent.PutExtra(TripGpsForegroundService.ExtraDataDir, DataDirectory);
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
            StartForegroundService(intent);
        else
            StartService(intent);
        RefreshGpsRecordingBanner();
        ShowMessage(L10n.Get("trips.gps_started"));
    }

    private void FinishGpsTripRecording()
    {
        try
        {
            decimal? distanceKm = TripGpsRecordingHelper.CompleteRecording(markPendingUiRefresh: false);
            if (!distanceKm.HasValue)
            {
                ShowMessage(L10n.Get("error.gpx_too_few_points"));
                StopGpsServiceOnly();
                RefreshGpsRecordingBanner();
                return;
            }
            RefreshRecords();
            RefreshGpsRecordingBanner();
            ShowMessage((L10n.Get("msg.trip_saved") + " ") + Money(distanceKm.Value) + (" " + L10n.Get("unit.km")));
        }
        catch (Exception ex)
        {
            ShowMessage(ex.Message);
        }
        StopGpsServiceOnly();
    }

    private void StopGpsServiceOnly()
    {
        Intent stop = new Intent(this, typeof(TripGpsForegroundService));
        stop.SetAction(TripGpsForegroundService.ActionStop);
        stop.PutExtra(TripGpsForegroundService.ExtraSkipSave, true);
        StartService(stop);
    }

    private void PickGpxFile()
    {
        if (!IsCompleteData(DataDirectory))
        {
            ShowMessage(L10n.Get("error.import_or_create_first"));
            return;
        }
        Intent intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        string[] extraTypes = { "application/gpx+xml", "application/xml", "text/xml" };
        intent.PutExtra(Intent.ExtraMimeTypes, extraTypes);
        StartActivityForResult(intent, TripGpxImportRequest);
    }

    private void ImportGpxFromUri(Uri uri)
    {
        if (uri == null)
            return;
        List<GpxPoint> points;
        using (Stream input = ContentResolver.OpenInputStream(uri))
        {
            if (input == null)
                throw new IOException(L10n.Get("error.open_file_failed"));
            points = GpxCodec.Parse(input);
        }
        decimal distanceKm = GpxCodec.DistanceKm(points);
        DateTime? firstUtc = GpxCodec.FirstPointDateUtc(points);
        string date = firstUtc.HasValue
            ? firstUtc.Value.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        List<string> cars = ExpenseDataStore.LoadCarNames(DataDirectory);
        string car = ToSettings.ResolvePreferredCar(DataDirectory, cars, currentCar);
        string startText = LastCarMileage(car);
        decimal startKm;
        if (!TryNumber(startText, out startKm) || startKm < 0)
            startKm = 0;
        decimal endKm = startKm + distanceKm;
        List<EditorField> fields = new List<EditorField>
        {
            EditorField.Date(L10n.Get("label.date"), date, true),
            EditorField.Option(L10n.Get("label.vehicle"), car, cars.ToArray(), true),
            EditorField.Number(L10n.Get("label.odometer_start_km"), startText, true),
            EditorField.Number(L10n.Get("label.odometer_end_km"),
                endKm.ToString(CultureInfo.InvariantCulture), true),
            EditorField.Option(L10n.Get("label.purpose_alt"), L10n.Get("purpose.personal"),
                new string[] { L10n.Get("purpose.personal"), L10n.Get("purpose.work") }, false),
            EditorField.Text(L10n.Get("label.driver"), "", false),
            EditorField.Text(L10n.Get("label.comment"), L10n.Get("trips.gpx_import_comment"), false)
        };
        RenderEditor(L10n.Get("trips.import_gpx"), fields,
            delegate(string[] values)
            {
                if (values == null || values.Length < 7)
                    throw new InvalidOperationException(L10n.Get("error.fill_trip_required"));
                decimal sKm, eKm;
                if (!TryNumber(values[2], out sKm) || sKm < 0 ||
                    !TryNumber(values[3], out eKm) || eKm < sKm)
                    throw new InvalidOperationException(L10n.Get("error.trip_odometer_range"));
                string tripId = RecordIds.NewId("g_");
                string[] trip = { values[0], values[1], values[2], values[3], values[4], values[5], values[6] };
                string[] tripWithId = RecordIds.WithId(trip, tripId);
                ExpenseDataStore.AddRecord(DataDirectory, ExpenseDataCodec.TripsFile, tripWithId);
                TripGpsTrackStore.Save(DataDirectory, tripId, points, L10n.Get("app.title"));
                SetCurrentCar(trip[1]);
                RefreshRecords();
                ShowMessage((L10n.Get("msg.trip_saved") + " ") + Money(eKm - sKm) + (" " + L10n.Get("unit.km")));
            }, false);
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions,
        global::Android.Content.PM.Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode != LocationPermissionRequest)
            return;
        bool granted = grantResults != null && grantResults.Length > 0 &&
            grantResults[0] == global::Android.Content.PM.Permission.Granted;
        if (!granted || !pendingGpsStartAfterPermission)
            return;
        pendingGpsStartAfterPermission = false;
        if (!EnsureLocationReadyForGps())
            return;
        string car = LoadSetting("gps_pending_car", currentCar);
        decimal startKm;
        if (!Decimal.TryParse(LoadSetting("gps_pending_start_km", "0"), NumberStyles.Number,
            CultureInfo.InvariantCulture, out startKm))
            startKm = 0;
        string purpose = LoadSetting("gps_pending_purpose", L10n.Get("purpose.personal"));
        string driver = LoadSetting("gps_pending_driver", "");
        StartGpsService(car, startKm, purpose, driver);
    }

    private void EnsureGpsSessionOnResume()
    {
        TripGpsSession.ReloadFromDisk(DataDirectory);
    }

    private void ApplyPendingGpsTripUiRefresh()
    {
        string car;
        if (!TripGpsRecordingHelper.TryConsumePendingUiRefresh(DataDirectory, out car))
            return;
        SetCurrentCar(car);
        RefreshRecords();
        ShowMessage(L10n.Get("msg.trip_saved"));
    }

    private void RefreshGpsRecordingBanner()
    {
        if (gpsRecordingRow == null)
            return;
        TripGpsSession.ReloadFromDisk(DataDirectory);
        if (!TripGpsSession.IsActive)
        {
            gpsRecordingRow.Visibility = ViewStates.Gone;
            return;
        }
        gpsRecordingRow.Visibility = ViewStates.Visible;
        gpsRecordingLabel.Text = TripGpsSession.StatusText();
    }
}