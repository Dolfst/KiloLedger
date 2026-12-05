using System;
using Android.Content;
using Android.Views;
using Android.Widget;
using AndroidColor = global::Android.Graphics.Color;

namespace KiloLedger.Android;

internal static class UiTheme
{
    internal static readonly AndroidColor CanvasBackground = AndroidColor.Rgb(245, 247, 250);
    internal static readonly AndroidColor Navy = AndroidColor.Rgb(35, 51, 70);
    internal static readonly AndroidColor SectionActiveBackground = AndroidColor.Rgb(49, 77, 102);
    internal static readonly AndroidColor TabInactiveBackground = AndroidColor.Rgb(225, 231, 237);
    internal static readonly AndroidColor FilterActiveBackground = AndroidColor.Rgb(196, 101, 30);
    internal static readonly AndroidColor BrandRed = AndroidColor.Rgb(180, 40, 40);
    internal static readonly AndroidColor ErrorTitleRed = AndroidColor.Rgb(150, 30, 30);
    internal static readonly AndroidColor MutedText = AndroidColor.Rgb(60, 70, 80);

    internal static int Dp(Context context, int value)
    {
        return (int)(value * context.Resources.DisplayMetrics.Density + 0.5f);
    }

    internal static LinearLayout NewRow(Context context)
    {
        LinearLayout row = new LinearLayout(context);
        row.Orientation = Orientation.Horizontal;
        return row;
    }

    internal static LinearLayout.LayoutParams MatchWrap()
    {
        return new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
    }

    internal static LinearLayout.LayoutParams WeightedButton(int margin = 0)
    {
        LinearLayout.LayoutParams parameters = new LinearLayout.LayoutParams(
            0, ViewGroup.LayoutParams.WrapContent, 1);
        if (margin > 0)
            parameters.SetMargins(margin, 0, margin, 0);
        return parameters;
    }

    internal static Button CreateButton(Context context, string text, string iconKind, EventHandler clickHandler)
    {
        Button button = new Button(context);
        button.Text = text;
        button.TextSize = 11;
        button.SetAllCaps(false);
        button.SetMinHeight(Dp(context, 34));
        button.SetMinimumHeight(Dp(context, 34));
        button.SetPadding(Dp(context, 6), Dp(context, 2), Dp(context, 6), Dp(context, 2));
        if (!String.IsNullOrEmpty(iconKind))
        {
            button.Tag = iconKind;
            ApplyButtonIcon(context, button, iconKind, IconColor(false), false);
        }
        if (clickHandler != null)
            button.Click += clickHandler;
        return button;
    }

    internal static Button CreateSectionButton(Context context, string text, string iconKind, EventHandler clickHandler)
    {
        Button button = new Button(context);
        button.Text = text;
        button.TextSize = 11;
        button.SetMinHeight(Dp(context, 42));
        button.SetMinimumHeight(Dp(context, 42));
        button.SetPadding(Dp(context, 4), Dp(context, 3), Dp(context, 4), Dp(context, 3));
        button.SetAllCaps(false);
        if (!String.IsNullOrEmpty(iconKind))
        {
            button.Tag = iconKind;
            ApplyButtonIcon(context, button, iconKind, IconColor(false), true);
        }
        if (clickHandler != null)
            button.Click += clickHandler;
        return button;
    }

    internal static void ApplyButtonIcon(Context context, Button button, string iconKind, AndroidColor color, bool iconOnTop)
    {
        if (button == null || String.IsNullOrEmpty(iconKind))
            return;
        var icon = ButtonIcons.Create(context, iconKind, color);
        if (iconOnTop)
            button.SetCompoundDrawablesWithIntrinsicBounds(null, icon, null, null);
        else
            button.SetCompoundDrawablesWithIntrinsicBounds(icon, null, null, null);
        button.CompoundDrawablePadding = Dp(context, iconOnTop ? 2 : 4);
    }

    internal static AndroidColor IconColor(bool selected)
    {
        return selected ? AndroidColor.White : Navy;
    }

    internal static ScrollView CreateScrollableText(Context context, string text, int horizontalDp = 8, int verticalDp = 4)
    {
        ScrollView scroll = new ScrollView(context);
        TextView body = new TextView(context);
        body.Text = text;
        body.TextSize = 14;
        body.SetTextIsSelectable(true);
        body.SetTextColor(Navy);
        body.SetPadding(Dp(context, horizontalDp), Dp(context, verticalDp), Dp(context, horizontalDp), Dp(context, verticalDp));
        scroll.AddView(body);
        return scroll;
    }
}
