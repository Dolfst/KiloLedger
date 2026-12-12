using System;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using AndroidColor = global::Android.Graphics.Color;

namespace KiloLedger.Android;

/// <summary>Пиктограммы кнопок: векторы в Resources/drawable, tint по цвету темы.</summary>
internal static class ButtonIcons
{
    public const string Import = "import";
    public const string Export = "export";
    public const string Sync = "sync";
    public const string Add = "add";
    public const string Edit = "edit";
    public const string Delete = "delete";
    public const string Fuel = "fuel";
    public const string QuickFuel = "quick_fuel";
    public const string Repairs = "repairs";
    public const string Utilities = "utilities";
    public const string Summary = "summary";
    public const string Filter = "filter";
    public const string ResetFilter = "reset_filter";
    public const string Categories = "categories";
    public const string Backup = "backup";
    public const string Restore = "restore";
    public const string Menu = "menu";
    public const string Data = "data";
    public const string Trips = "trips";
    public const string Gps = "gps";
    public const string Gpx = "gpx";
    public const string TripReport = "trip_report";
    public const string ManualTrip = "manual_trip";
    public const string Car = "car";
    public const string StopGps = "stop_gps";
    public const string Photo = "photo";
    public const string Save = "save";
    public const string Cancel = "cancel";
    public const string Compare = "compare";
    public const string PeriodReport = "period_report";
    public const string Journal = "journal";
    public const string Settings = "settings";
    public const string Wifi = "wifi";
    public const string Cloud = "cloud";

    public static Drawable Create(Context context, string kind, AndroidColor color)
    {
        int resId = ResolveDrawableId(kind);
        if (resId == 0)
            resId = Resource.Drawable.ic_kl_add;
        Drawable drawable = context.GetDrawable(resId);
        if (drawable == null)
            return new ColorDrawable(color);
        drawable = drawable.Mutate();
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Lollipop)
            drawable.SetTint(color);
        else
            drawable.SetColorFilter(color, PorterDuff.Mode.SrcIn);
        float density = context.Resources.DisplayMetrics.Density;
        int size = (int)(24 * density + 0.5f);
        drawable.SetBounds(0, 0, size, size);
        return drawable;
    }

    private static int ResolveDrawableId(string kind)
    {
        if (String.IsNullOrEmpty(kind))
            return 0;
        switch (kind)
        {
            case Import: return Resource.Drawable.ic_kl_import;
            case Export: return Resource.Drawable.ic_kl_export;
            case Sync: return Resource.Drawable.ic_kl_sync;
            case Add: return Resource.Drawable.ic_kl_add;
            case Edit: return Resource.Drawable.ic_kl_edit;
            case Delete: return Resource.Drawable.ic_kl_delete;
            case Fuel: return Resource.Drawable.ic_kl_fuel;
            case QuickFuel: return Resource.Drawable.ic_kl_quick_fuel;
            case Repairs: return Resource.Drawable.ic_kl_repairs;
            case Utilities: return Resource.Drawable.ic_kl_utilities;
            case Summary: return Resource.Drawable.ic_kl_summary;
            case Filter: return Resource.Drawable.ic_kl_filter;
            case ResetFilter: return Resource.Drawable.ic_kl_filter_reset;
            case Categories: return Resource.Drawable.ic_kl_expenses;
            case Backup: return Resource.Drawable.ic_kl_backup;
            case Restore: return Resource.Drawable.ic_kl_restore;
            case Menu: return Resource.Drawable.ic_kl_menu_data;
            case Data: return Resource.Drawable.ic_kl_data;
            case Trips: return Resource.Drawable.ic_kl_trips;
            case Gps: return Resource.Drawable.ic_kl_gps;
            case Gpx: return Resource.Drawable.ic_kl_gpx;
            case TripReport: return Resource.Drawable.ic_kl_trip_report;
            case ManualTrip: return Resource.Drawable.ic_kl_manual_trip;
            case Car: return Resource.Drawable.ic_kl_car;
            case StopGps: return Resource.Drawable.ic_kl_stop_gps;
            case Photo: return Resource.Drawable.ic_kl_photo;
            case Save: return Resource.Drawable.ic_kl_save;
            case Cancel: return Resource.Drawable.ic_kl_cancel;
            case Compare: return Resource.Drawable.ic_kl_compare;
            case PeriodReport: return Resource.Drawable.ic_kl_period_report;
            case Journal: return Resource.Drawable.ic_kl_journal;
            case Settings: return Resource.Drawable.ic_kl_settings;
            case Wifi: return Resource.Drawable.ic_kl_wifi;
            case Cloud: return Resource.Drawable.ic_kl_cloud;
            default: return 0;
        }
    }
}