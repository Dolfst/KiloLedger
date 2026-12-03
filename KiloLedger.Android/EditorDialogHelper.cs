using System;
using System.Collections.Generic;
using System.Globalization;
using Android.App;
using Android.Views;
using Android.Widget;
using KiloLedger.Localization;
using AndroidLayout = global::Android.Resource.Layout;

namespace KiloLedger.Android;

internal sealed class EditorField
{
    internal string Label;
    internal string Kind;
    internal string Value;
    internal bool Required;
    internal bool MultiLine;
    internal string[] Options;
    internal EditText TextInput;
    internal Spinner Spinner;
    internal Button DateButton;
    internal CheckBox DateEnabled;
    internal CheckBox CheckInput;

    private EditorField(string label, string value, string kind, bool required)
    {
        Label = label;
        Value = value ?? "";
        Kind = kind;
        Required = required;
    }

    internal static EditorField Text(string label, string value, bool required, bool multiLine = false)
    {
        EditorField field = new EditorField(label, value, "text", required);
        field.MultiLine = multiLine;
        return field;
    }

    internal static EditorField Number(string label, string value, bool required)
    {
        return new EditorField(label, value, "number", required);
    }

    internal static EditorField Date(string label, string value, bool required)
    {
        return new EditorField(label, value, "date", required);
    }

    internal static EditorField Month(string label, string value, bool required)
    {
        return new EditorField(label, value, "month", required);
    }

    internal static EditorField Option(string label, string value, string[] options, bool required)
    {
        EditorField field = new EditorField(label, value, "option", required);
        field.Options = options;
        return field;
    }

    internal static EditorField Suggest(string label, string value, string[] options, bool required)
    {
        EditorField field = new EditorField(label, value, "suggest", required);
        field.Options = options ?? Array.Empty<string>();
        return field;
    }

    internal static EditorField Check(string label, bool isChecked)
    {
        return new EditorField(label, isChecked ? "1" : "0", "check", false);
    }
}

internal static class EditorDialogHelper
{
    internal static void AddEditorField(Activity activity, LinearLayout form, EditorField field)
    {
        if (field.Kind == "check")
        {
            CheckBox check = new CheckBox(activity);
            check.Text = field.Label;
            check.Checked = field.Value != "0";
            check.SetTextColor(UiTheme.Navy);
            check.SetPadding(0, UiTheme.Dp(activity, 6), 0, 0);
            field.CheckInput = check;
            form.AddView(check, UiTheme.MatchWrap());
            return;
        }

        TextView label = new TextView(activity);
        label.Text = field.Label;
        label.TextSize = 14;
        label.SetTextColor(UiTheme.Navy);
        label.SetPadding(0, UiTheme.Dp(activity, 6), 0, 0);
        form.AddView(label, UiTheme.MatchWrap());

        if (field.Kind == "suggest")
        {
            AutoCompleteTextView input = new AutoCompleteTextView(activity);
            input.Text = field.Value;
            input.SetSingleLine(true);
            input.SetTextColor(UiTheme.Navy);
            if (field.Options != null && field.Options.Length > 0)
            {
                ArrayAdapter<string> adapter = new ArrayAdapter<string>(
                    activity, AndroidLayout.SimpleDropDownItem1Line, field.Options);
                input.Adapter = adapter;
                input.Threshold = 1;
            }
            field.TextInput = input;
            form.AddView(input, UiTheme.MatchWrap());
        }
        else if (field.Options != null)
        {
            Spinner spinner = new Spinner(activity);
            ArrayAdapter<string> adapter = new ArrayAdapter<string>(
                activity, AndroidLayout.SimpleSpinnerItem);
            for (int i = 0; i < field.Options.Length; i++)
                adapter.Add(field.Options[i]);
            adapter.SetDropDownViewResource(AndroidLayout.SimpleSpinnerDropDownItem);
            spinner.Adapter = adapter;
            int selected = Array.IndexOf(field.Options, field.Value);
            spinner.SetSelection(selected >= 0 ? selected : 0);
            field.Spinner = spinner;
            form.AddView(spinner, UiTheme.MatchWrap());
        }
        else if (field.Kind == "date" || field.Kind == "month")
        {
            LinearLayout dateRow = UiTheme.NewRow(activity);
            Button dateButton = UiTheme.CreateButton(activity, DateButtonText(field), null, null);
            field.DateButton = dateButton;
            if (!field.Required)
            {
                CheckBox enabled = new CheckBox(activity);
                enabled.Text = L10n.Get("button.specify");
                enabled.Checked = field.Value.Length > 0;
                dateButton.Enabled = enabled.Checked;
                enabled.Click += delegate { dateButton.Enabled = enabled.Checked; };
                field.DateEnabled = enabled;
                dateRow.AddView(enabled, new LinearLayout.LayoutParams(
                    UiTheme.Dp(activity, 105), ViewGroup.LayoutParams.WrapContent));
            }
            dateButton.Click += delegate { ShowDatePicker(activity, field); };
            dateRow.AddView(dateButton, new LinearLayout.LayoutParams(
                0, ViewGroup.LayoutParams.WrapContent, 1));
            form.AddView(dateRow, UiTheme.MatchWrap());
        }
        else
        {
            EditText input = new EditText(activity);
            input.Text = field.Value;
            input.SetSingleLine(!field.MultiLine);
            input.SetTextColor(UiTheme.Navy);
            if (field.Kind == "number")
                input.InputType = global::Android.Text.InputTypes.ClassNumber |
                    global::Android.Text.InputTypes.NumberFlagDecimal |
                    global::Android.Text.InputTypes.NumberFlagSigned;
            else if (field.MultiLine)
                input.InputType = global::Android.Text.InputTypes.ClassText |
                    global::Android.Text.InputTypes.TextFlagMultiLine;
            field.TextInput = input;
            form.AddView(input, UiTheme.MatchWrap());
        }
    }

    internal static void ShowDatePicker(Activity activity, EditorField field)
    {
        DateTime initial = DateTime.Today;
        string format = field.Kind == "month" ? "yyyy-MM" : "yyyy-MM-dd";
        if (DateTime.TryParseExact(field.Value, format, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out DateTime parsed))
            initial = parsed;
        DatePickerDialog picker = new DatePickerDialog(activity,
            delegate(object sender, DatePickerDialog.DateSetEventArgs e)
            {
                DateTime selected = new DateTime(e.Year, e.Month + 1, e.DayOfMonth);
                field.Value = selected.ToString(format, CultureInfo.InvariantCulture);
                field.DateButton.Text = DateButtonText(field);
                if (field.DateEnabled != null)
                    field.DateEnabled.Checked = true;
            }, initial.Year, initial.Month - 1, initial.Day);
        picker.Show();
    }

    internal static string DateButtonText(EditorField field)
    {
        if (field.Value.Length == 0)
            return field.Kind == "month" ? "Выбрать месяц" : "Выбрать дату";
        return field.Value;
    }

    internal static string[] ReadEditorValues(List<EditorField> fields, out string error)
    {
        string[] values = new string[fields.Count];
        error = null;
        for (int i = 0; i < fields.Count; i++)
        {
            EditorField field = fields[i];
            if (field.CheckInput != null)
                values[i] = field.CheckInput.Checked ? "1" : "0";
            else if (field.Spinner != null)
                values[i] = field.Spinner.SelectedItem == null
                    ? "" : field.Spinner.SelectedItem.ToString();
            else if (field.TextInput != null)
                values[i] = field.TextInput.Text.Trim();
            else if (field.DateEnabled != null && !field.DateEnabled.Checked)
                values[i] = "";
            else
                values[i] = field.Value;

            if (field.Required && values[i].Length == 0)
            {
                error = field.Label + (" " + L10n.Get("error.required_field_suffix"));
                return values;
            }
            if (values[i].Length == 0)
                continue;

            if (field.Kind == "number")
            {
                decimal number;
                if (!NumberFormat.TryNumber(values[i], out number) || number < 0)
                {
                    error = field.Label + (" " + L10n.Get("error.enter_non_negative_suffix"));
                    return values;
                }
                values[i] = number.ToString(CultureInfo.InvariantCulture);
            }
            else if (field.Kind == "date" &&
                !DateTime.TryParseExact(values[i], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime _))
            {
                error = L10n.Get("error.select_valid_date");
                return values;
            }
            else if (field.Kind == "month" &&
                !DateTime.TryParseExact(values[i] + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime _))
            {
                error = L10n.Get("error.select_valid_month");
                return values;
            }
        }
        return values;
    }

    internal static void WireFuelPriceAutoCalc(EditorField litersField, EditorField costField, EditorField priceField)
    {
        if (litersField.TextInput == null || costField.TextInput == null || priceField.TextInput == null)
            return;
        bool priceTouched = (priceField.TextInput.Text ?? "").Trim().Length > 0;
        priceField.TextInput.TextChanged += delegate
        {
            if (priceField.TextInput.HasFocus)
                priceTouched = true;
        };
        void Recalc(object sender, global::Android.Text.TextChangedEventArgs e)
        {
            if (priceTouched && (priceField.TextInput.Text ?? "").Trim().Length > 0)
                return;
            decimal liters;
            decimal cost;
            if (!NumberFormat.TryNumber(litersField.TextInput.Text, out liters) || liters <= 0 ||
                !NumberFormat.TryNumber(costField.TextInput.Text, out cost) || cost <= 0)
                return;
            string next = (cost / liters).ToString("0.##", CultureInfo.InvariantCulture);
            if (priceField.TextInput.Text != next)
                priceField.TextInput.Text = next;
        }
        litersField.TextInput.TextChanged += Recalc;
        costField.TextInput.TextChanged += Recalc;
    }
}
