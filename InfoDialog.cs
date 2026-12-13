using System;
using System.Drawing;
using System.Windows.Forms;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>What an <see cref="InfoDialog"/> shows, top to bottom.</summary>
    internal sealed record DialogContent(
        string Title,
        string Subtitle,
        string[] Paragraphs,
        (string Keys, string Action)[]? Shortcuts = null,
        string? Footnote = null,
        string? CheckBoxText = null);

    /// <summary>
    /// The Getting Started and About windows: logo and title, a few short paragraphs, an optional
    /// table of shortcuts and an optional check box. Laid out by auto-sizing panels, so it fits any DPI.
    /// </summary>
    internal static class InfoDialog
    {
        /// <returns>Whether the check box (if any) was left ticked.</returns>
        public static bool Show(DialogContent content, Icon icon, bool checkBoxDefault = true)
        {
            Theme.Refresh();
            Font body = new Font("Segoe UI", 10f);
            Font small = new Font("Segoe UI", 9f);
            Font title = new Font("Segoe UI Semibold", 15f);
            Font keys = new Font("Segoe UI Semibold", 9f);

            using Form form = new Form
            {
                Text = content.Title,
                Icon = icon,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterScreen,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = true,
                TopMost = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = body,
            };
            form.HandleCreated += (s, e) => Theme.ApplyTitleBar(form);

            int width = form.LogicalToDeviceUnits(420);
            TableLayoutPanel page = new TableLayoutPanel
            {
                AutoSize = true,
                ColumnCount = 1,
                Padding = Scale(form, new Padding(28, 24, 28, 20)),
                BackColor = Theme.Surface,
            };

            // Logo, title and subtitle side by side.
            TableLayoutPanel header = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, form.LogicalToDeviceUnits(14)) };
            int logoSize = form.LogicalToDeviceUnits(48);
            header.Controls.Add(new PictureBox
            {
                Image = new Icon(icon, logoSize, logoSize).ToBitmap(),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(logoSize, logoSize),
                Margin = new Padding(0, 0, form.LogicalToDeviceUnits(14), 0),
            }, 0, 0);
            header.SetRowSpan(header.GetControlFromPosition(0, 0)!, 2);
            header.Controls.Add(Text(content.Title, title, Theme.Text, width - logoSize), 1, 0);
            header.Controls.Add(Text(content.Subtitle, body, Theme.MutedText, width - logoSize), 1, 1);
            page.Controls.Add(header);

            foreach (string paragraph in content.Paragraphs)
            {
                Label label = Text(paragraph, body, Theme.Text, width);
                label.Margin = new Padding(0, 0, 0, form.LogicalToDeviceUnits(12));
                page.Controls.Add(label);
            }

            if (content.Shortcuts is { Length: > 0 })
            {
                TableLayoutPanel table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0, form.LogicalToDeviceUnits(2), 0, form.LogicalToDeviceUnits(12)) };
                int row = 0;
                foreach ((string keyText, string action) in content.Shortcuts)
                {
                    Label key = new Label
                    {
                        Text = keyText,
                        Font = keys,
                        AutoSize = true,
                        BackColor = Theme.KeyCap,
                        ForeColor = Theme.Text,
                        Padding = Scale(form, new Padding(7, 3, 7, 3)),
                        Margin = Scale(form, new Padding(0, 3, 14, 3)),
                        Anchor = AnchorStyles.Left,
                    };
                    Label what = Text(action, body, Theme.Text, width - form.LogicalToDeviceUnits(130));
                    what.Anchor = AnchorStyles.Left;
                    table.Controls.Add(key, 0, row);
                    table.Controls.Add(what, 1, row);
                    row++;
                }
                page.Controls.Add(table);
            }

            if (content.Footnote != null)
                page.Controls.Add(Text(content.Footnote, small, Theme.MutedText, width));

            // Bottom row: optional check box on the left, OK on the right.
            TableLayoutPanel buttons = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill, Margin = new Padding(0, form.LogicalToDeviceUnits(18), 0, 0) };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            CheckBox? checkBox = null;
            if (content.CheckBoxText != null)
            {
                checkBox = new CheckBox { Text = content.CheckBoxText, Checked = checkBoxDefault, AutoSize = true, ForeColor = Theme.Text, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
                buttons.Controls.Add(checkBox, 0, 0);
            }
            Button ok = new Button
            {
                Text = "Got it",
                DialogResult = DialogResult.OK,
                AutoSize = true,
                MinimumSize = form.LogicalToDeviceUnits(new Size(96, 32)),
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Accent,
                ForeColor = Color.White,
                Font = keys,
                Anchor = AnchorStyles.Right,
                Margin = Padding.Empty,
            };
            ok.FlatAppearance.BorderSize = 0;
            buttons.Controls.Add(ok, 1, 0);
            page.Controls.Add(buttons);

            form.Controls.Add(page);
            form.AcceptButton = ok;
            form.CancelButton = ok;
            form.ShowDialog();

            foreach (Font font in new[] { body, small, title, keys }) font.Dispose();
            return checkBox?.Checked ?? false;
        }

        private static Padding Scale(Control control, Padding p) => new Padding(
            control.LogicalToDeviceUnits(p.Left), control.LogicalToDeviceUnits(p.Top),
            control.LogicalToDeviceUnits(p.Right), control.LogicalToDeviceUnits(p.Bottom));

        private static Label Text(string text, Font font, Color color, int maxWidth) => new Label
        {
            Text = text,
            Font = font,
            ForeColor = color,
            AutoSize = true,
            MaximumSize = new Size(maxWidth, 0),
            Margin = Padding.Empty,
            UseMnemonic = false,
        };
    }
}
