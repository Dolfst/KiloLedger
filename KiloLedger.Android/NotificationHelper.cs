using System;
using Android.App;
using Android.Content;
using Android.OS;

namespace KiloLedger.Android;

internal static class NotificationHelper
{
    internal static void EnsureChannel(Context context, string channelId, string name, string description)
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.O)
            return;
#pragma warning disable CA1416
        NotificationManager manager = (NotificationManager)context.GetSystemService(Context.NotificationService);
        if (manager == null)
            return;
        NotificationChannel channel = new NotificationChannel(channelId, name, NotificationImportance.Default);
        channel.Description = description;
        manager.CreateNotificationChannel(channel);
#pragma warning restore CA1416
    }

    internal static void Notify(
        NotificationManager manager,
        Context context,
        Type activityType,
        string channelId,
        int notificationId,
        string title,
        string text,
        int smallIconResId)
    {
        if (manager == null)
            return;

        Intent intent = new Intent(context, activityType);
        intent.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        PendingIntentFlags flags = PendingIntentFlags.UpdateCurrent;
        if (Build.VERSION.SdkInt >= BuildVersionCodes.M)
            flags |= PendingIntentFlags.Immutable;
        PendingIntent pending = PendingIntent.GetActivity(context, notificationId, intent, flags);

#pragma warning disable CA1416, CA1422
        Notification.Builder builder = Build.VERSION.SdkInt >= BuildVersionCodes.O
            ? new Notification.Builder(context, channelId)
            : new Notification.Builder(context);
        builder.SetContentTitle(title)
            .SetContentText(text)
            .SetStyle(new Notification.BigTextStyle().BigText(text))
            .SetSmallIcon(smallIconResId)
            .SetContentIntent(pending)
            .SetAutoCancel(true)
            .SetOnlyAlertOnce(true);
        manager.Notify(notificationId, builder.Build());
#pragma warning restore CA1416, CA1422
    }
}
