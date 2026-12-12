using System;
using Android.App;
using Android.Content;
using Android.Locations;
using Android.OS;
using KiloLedger.Localization;

namespace KiloLedger.Android;

[Service(Exported = false, ForegroundServiceType = global::Android.Content.PM.ForegroundService.TypeLocation)]
internal sealed class TripGpsForegroundService : Service, ILocationListener
{
    internal const int NotificationId = 9201;
    internal const string ChannelId = "gps_trip_recording";
    internal const string ActionStop = "com.kiloledger.app.GPS_TRIP_STOP";
    internal const string ExtraDataDir = "dataDir";
    internal const string ExtraSkipSave = "skipSave";

    private LocationManager locationManager;
    private long lastNotificationUpdateElapsedMs;
    private const long NotificationUpdateIntervalMs = 10_000;

    public override IBinder OnBind(Intent intent)
    {
        return null;
    }

    public override void OnCreate()
    {
        base.OnCreate();
        NotificationHelper.EnsureSilentOngoingChannel(this, ChannelId,
            L10n.Get("trips.gps_channel_name"), L10n.Get("trips.gps_channel_desc"));
    }

    public override StartCommandResult OnStartCommand(Intent intent, StartCommandFlags flags, int startId)
    {
        if (intent != null && ActionStop.Equals(intent.Action, StringComparison.Ordinal))
        {
            bool skipSave = intent.GetBooleanExtra(ExtraSkipSave, false);
            if (!skipSave && TripGpsSession.IsActive)
                TripGpsRecordingHelper.CompleteRecording();
            StopLocationUpdates();
            StopForegroundCompat();
            StopSelf();
            return StartCommandResult.NotSticky;
        }

        string dataDirectory = intent != null ? intent.GetStringExtra(ExtraDataDir) : null;
        if (!String.IsNullOrEmpty(dataDirectory))
            TripGpsSession.ReloadFromDisk(dataDirectory);

        StartForeground(NotificationId, BuildNotification());
        StartLocationUpdates();
        return StartCommandResult.Sticky;
    }

    public override void OnDestroy()
    {
        StopLocationUpdates();
        base.OnDestroy();
    }

    public void OnLocationChanged(Location location)
    {
        if (location == null)
            return;
        DateTime? time = null;
        try
        {
            long ms = location.Time;
            if (ms > 0)
                time = DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime;
        }
        catch { }
        float? accuracy = null;
        if (location.HasAccuracy)
            accuracy = location.Accuracy;
        TripGpsSession.AddPoint(location.Latitude, location.Longitude, time, accuracy);
        MaybeUpdateForegroundNotification();
    }

    private void MaybeUpdateForegroundNotification()
    {
        long now = SystemClock.ElapsedRealtime();
        if (lastNotificationUpdateElapsedMs > 0 &&
            now - lastNotificationUpdateElapsedMs < NotificationUpdateIntervalMs)
            return;
        lastNotificationUpdateElapsedMs = now;
        Notification notification = BuildNotification();
#pragma warning disable CA1416, CA1422
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
            StartForeground(NotificationId, notification, global::Android.Content.PM.ForegroundService.TypeLocation);
        else
            StartForeground(NotificationId, notification);
#pragma warning restore CA1416, CA1422
    }

    public void OnProviderDisabled(string provider) { }
    public void OnProviderEnabled(string provider) { }
    public void OnStatusChanged(string provider, Availability status, Bundle extras) { }

    private void StartLocationUpdates()
    {
        locationManager = (LocationManager)GetSystemService(LocationService);
        if (locationManager == null)
            return;
        try
        {
            if (locationManager.IsProviderEnabled(LocationManager.GpsProvider))
            {
                locationManager.RequestLocationUpdates(LocationManager.GpsProvider,
                    5000, 10f, this, Looper.MainLooper);
            }
            if (locationManager.IsProviderEnabled(LocationManager.NetworkProvider))
            {
                locationManager.RequestLocationUpdates(LocationManager.NetworkProvider,
                    5000, 10f, this, Looper.MainLooper);
            }
        }
        catch (Java.Lang.SecurityException)
        {
            TripGpsSession.Cancel();
            StopSelf();
        }
    }

    private void StopLocationUpdates()
    {
        if (locationManager == null)
            return;
        try { locationManager.RemoveUpdates(this); } catch { }
        locationManager = null;
    }

    private void StopForegroundCompat()
    {
#pragma warning disable CA1416
        if (Build.VERSION.SdkInt >= BuildVersionCodes.N)
            StopForeground(StopForegroundFlags.Remove);
        else
#pragma warning restore CA1416
            StopForeground(true);
    }

    private Notification BuildNotification()
    {
        Intent open = new Intent(this, typeof(MainActivity));
        open.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        PendingIntentFlags piFlags = PendingIntentFlags.UpdateCurrent;
        if (Build.VERSION.SdkInt >= BuildVersionCodes.M)
            piFlags |= PendingIntentFlags.Immutable;
        PendingIntent content = PendingIntent.GetActivity(this, 0, open, piFlags);

        Intent stopIntent = new Intent(this, typeof(TripGpsForegroundService));
        stopIntent.SetAction(ActionStop);
        PendingIntent stop = PendingIntent.GetService(this, 1, stopIntent, piFlags);

        string title = L10n.Get("trips.gps_notification_title");
        string text = TripGpsSession.StatusText();
        if (String.IsNullOrEmpty(text))
            text = L10n.Get("trips.gps_notification_text");

#pragma warning disable CA1416, CA1422
        Notification.Builder builder = Build.VERSION.SdkInt >= BuildVersionCodes.O
            ? new Notification.Builder(this, ChannelId)
            : new Notification.Builder(this);
        builder.SetContentTitle(title)
            .SetContentText(text)
            .SetStyle(new Notification.BigTextStyle().BigText(text))
            .SetSmallIcon(Resource.Drawable.icon)
            .SetContentIntent(content)
            .SetOngoing(true)
            .SetOnlyAlertOnce(true);
        if (Build.VERSION.SdkInt < BuildVersionCodes.O)
        {
            builder.SetPriority((int)NotificationPriority.Low);
            builder.SetDefaults(0);
        }
        if (Build.VERSION.SdkInt >= BuildVersionCodes.KitkatWatch)
        {
            Notification.Action stopAction = new Notification.Action.Builder(
                global::Android.Resource.Drawable.IcMenuCloseClearCancel,
                L10n.Get("button.stop_gps"), stop).Build();
            builder.AddAction(stopAction);
        }
#pragma warning restore CA1416, CA1422
        return builder.Build();
    }
}