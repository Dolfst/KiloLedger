using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using KiloLedger.Localization;

namespace KiloLedger.Desktop
{
    /// <summary>
    /// Единая палитра, шрифты и фабрики WinForms-элементов для Desktop-клиента.
    /// </summary>
    internal static class DesktopTheme
    {
        internal static readonly Color SurfaceBg = Color.FromArgb(244, 246, 249);
        internal static readonly Color DialogBg = Color.FromArgb(245, 247, 250);
        internal static readonly Color Navy = Color.FromArgb(35, 51, 70);
        internal static readonly Color NavyDark = Color.FromArgb(28, 41, 57);
        internal static readonly Color NavyActive = Color.FromArgb(47, 67, 91);
        internal static readonly Color NavyDivider = Color.FromArgb(62, 82, 106);
        internal static readonly Color AccentRed = Color.FromArgb(200, 43, 43);
        internal static readonly Color AccentRedBorder = Color.FromArgb(170, 32, 32);
        internal static readonly Color AccentRedHover = Color.FromArgb(178, 34, 34);
        internal static readonly Color CardBorder = Color.FromArgb(225, 230, 238);
        internal static readonly Color SubtleBorder = Color.FromArgb(234, 238, 244);
        internal static readonly Color StripBorder = Color.FromArgb(229, 234, 242);
        internal static readonly Color StripBg = Color.FromArgb(249, 250, 252);
        internal static readonly Color ControlBg = Color.FromArgb(241, 245, 249);
        internal static readonly Color ControlBorder = Color.FromArgb(203, 213, 225);
        internal static readonly Color ControlHover = Color.FromArgb(226, 232, 240);
        internal static readonly Color MutedText = Color.FromArgb(71, 85, 105);
        internal static readonly Color SubtitleText = Color.FromArgb(100, 116, 139);
        internal static readonly Color NavMutedText = Color.FromArgb(215, 225, 236);
        internal static readonly Color NavText = Color.FromArgb(210, 220, 232);
        internal static readonly Color BrandVersionText = Color.FromArgb(165, 180, 200);
        internal static readonly Color CellTextColor = Color.FromArgb(30, 41, 59);
        internal static readonly Color RowSelBg = Color.FromArgb(226, 234, 245);
        internal static readonly Color RowSelFg = Color.FromArgb(23, 37, 54);
        internal static readonly Color CellAltBg = Color.FromArgb(250, 251, 253);
        internal static readonly Color RowHeaderBg = Color.FromArgb(248, 250, 252);

        internal static readonly Font UiFont = new Font("Segoe UI", 9F);
        internal static readonly Font UiBoldFont = new Font("Segoe UI", 9F, FontStyle.Bold);
        internal static readonly Font SmallFont = new Font("Segoe UI", 8.5F);
        internal static readonly Font NavFont = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        internal static readonly Font NavBoldFont = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        internal static readonly Font CardHeaderFont = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        internal static readonly Font SectionTitleFont = new Font("Segoe UI", 12F, FontStyle.Bold);
        internal static readonly Font BrandTitleFont = new Font("Segoe UI", 13F, FontStyle.Bold);
        internal static readonly Font MonoFont = new Font("Consolas", 10F);
        internal static readonly Font MonoSmallFont = new Font("Consolas", 9.5F);

        internal static void AttachBorderPaint(Control control, Color borderColor)
        {
            control.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(borderColor))
                    pe.Graphics.DrawRectangle(p, 0, 0, control.Width - 1, control.Height - 1);
            };
        }

        internal static DataGridView CreateGrid()
        {
            DataGridView grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = true,
                AllowUserToDeleteRows = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = true,
                RowHeadersWidth = 26,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = true,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = SubtleBorder,
                EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeight = 34,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single
            };
            grid.RowTemplate.Height = 28;
            grid.ColumnHeadersDefaultCellStyle.BackColor = ControlBg;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Navy;
            grid.ColumnHeadersDefaultCellStyle.Font = UiBoldFont;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = ControlBg;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Navy;
            grid.DefaultCellStyle.BackColor = Color.White;
            grid.DefaultCellStyle.ForeColor = CellTextColor;
            grid.DefaultCellStyle.SelectionBackColor = RowSelBg;
            grid.DefaultCellStyle.SelectionForeColor = RowSelFg;
            grid.DefaultCellStyle.Padding = new Padding(6, 2, 6, 2);
            grid.AlternatingRowsDefaultCellStyle.BackColor = CellAltBg;
            grid.RowHeadersDefaultCellStyle.BackColor = RowHeaderBg;
            grid.RowHeadersDefaultCellStyle.SelectionBackColor = AccentRed;
            grid.RowHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            return grid;
        }

        internal static Panel CreateBorderedCard(Padding padding, Padding margin)
        {
            Panel card = new Panel
            {
                BackColor = Color.White,
                Padding = padding,
                Margin = margin
            };
            AttachBorderPaint(card, CardBorder);
            return card;
        }

        internal static FlowLayoutPanel CreateContextStrip()
        {
            FlowLayoutPanel bar = new FlowLayoutPanel
            {
                WrapContents = true,
                AutoSize = true,
                Margin = new Padding(0),
                Padding = new Padding(6, 3, 6, 3),
                BackColor = StripBg
            };
            bar.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(StripBorder))
                {
                    pe.Graphics.DrawLine(p, 0, 0, bar.Width, 0);
                    pe.Graphics.DrawLine(p, 0, bar.Height - 1, bar.Width, bar.Height - 1);
                }
            };
            return bar;
        }

        internal static Button MakeButton(string locKey, EventHandler click)
        {
            Button button = new Button
            {
                Text = L10n.Get(locKey),
                AutoSize = true,
                Margin = new Padding(4, 4, 4, 4),
                Padding = new Padding(10, 4, 10, 4),
                FlatStyle = FlatStyle.Flat,
                BackColor = ControlBg,
                ForeColor = Navy,
                Cursor = Cursors.Hand,
                Tag = locKey
            };
            button.FlatAppearance.BorderColor = ControlBorder;
            button.FlatAppearance.MouseOverBackColor = ControlHover;
            if (click != null)
                button.Click += click;
            return button;
        }

        internal static Button MakeAccentButton(string locKey, EventHandler click)
        {
            Button button = new Button
            {
                Text = "+ " + L10n.Get(locKey),
                AutoSize = true,
                Margin = new Padding(4, 4, 4, 4),
                Padding = new Padding(12, 4, 12, 4),
                FlatStyle = FlatStyle.Flat,
                BackColor = AccentRed,
                ForeColor = Color.White,
                Font = UiBoldFont,
                Cursor = Cursors.Hand,
                Tag = locKey
            };
            button.FlatAppearance.BorderColor = AccentRedBorder;
            button.FlatAppearance.MouseOverBackColor = AccentRedHover;
            if (click != null)
                button.Click += click;
            return button;
        }

        internal static Button MakeDropdownButton(string locKey, ContextMenuStrip menu)
        {
            Button button = new Button
            {
                Text = L10n.Get(locKey) + " ▾",
                AutoSize = true,
                Margin = new Padding(4, 4, 4, 4),
                Padding = new Padding(10, 4, 10, 4),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = Navy,
                Cursor = Cursors.Hand,
                Tag = locKey
            };
            button.FlatAppearance.BorderColor = ControlBorder;
            button.FlatAppearance.MouseOverBackColor = ControlBg;
            button.Click += delegate
            {
                menu.Show(button, new Point(0, button.Height));
            };
            return button;
        }

        internal static Label FilterLabel(string locKey)
        {
            return new Label
            {
                Text = L10n.Get(locKey),
                AutoSize = true,
                Padding = new Padding(4, 9, 2, 0),
                ForeColor = MutedText,
                Tag = locKey
            };
        }

        internal static Form CreateFixedDialog(string title, int width, int height, bool clientSize = false, Color? bgColor = null)
        {
            Form dialog = new Form
            {
                Text = title,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = bgColor ?? SurfaceBg,
                Font = UiFont
            };
            if (clientSize)
                dialog.ClientSize = new Size(width, height);
            else
            {
                dialog.Width = width;
                dialog.Height = height;
            }
            return dialog;
        }

        internal static Icon LoadAppIcon()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                string[] resNames = new[] { "KiloLedger.ico", asm.GetName().Name + ".KiloLedger.ico" };
                foreach (string resName in resNames)
                {
                    using (Stream s = asm.GetManifestResourceStream(resName))
                    {
                        if (s != null)
                            return new Icon(s);
                    }
                }
            }
            catch { }
            try
            {
                string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "KiloLedger.ico");
                if (!File.Exists(iconPath))
                    iconPath = Path.Combine(Application.StartupPath, "..", "..", "KiloLedger.ico");
                if (File.Exists(iconPath))
                    return new Icon(iconPath);
            }
            catch { }
            try
            {
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                return null;
            }
        }
    }
}
