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
        (string Text, bool Checked)[]? Choices = null,
        (string Text, string Url)[]? Links = null,
        string? ButtonText = null,
        (string Text, string Detail)[]? Options = null,
        int SelectedOption = 0,
        (string Text, Action OnClick)? SecondButton = null);

    /// <summary>What the user chose in an <see cref="InfoDialog"/>.</summary>
    internal sealed record DialogAnswers(bool[] Choices, int Option);

    /// <summary>
    /// The Getting Started and About windows: logo and title, a few short paragraphs, an optional
    /// table of shortcuts and optional check boxes. Laid out by auto-sizing panels, so it fits any DPI.
    /// </summary>
    internal static class InfoDialog
    {
        /// <returns>Whether each of <see cref="DialogContent.Choices"/> was left ticked, and which option was picked.</returns>
        public static DialogAnswers Show(DialogContent content, Icon icon)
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

            // One of several options, each with a line of explanation under it.
            List<RadioButton> radios = new List<RadioButton>();
            for (int i = 0; i < (content.Options?.Length ?? 0); i++)
            {
                (string text, string detail) = content.Options![i];
                RadioButton radio = new RadioButton
                {
                    Text = text,
                    Checked = i == content.SelectedOption,
                    AutoSize = true,
                    ForeColor = Theme.Text,
                    Font = keys,
                    Margin = new Padding(0, form.LogicalToDeviceUnits(i == 0 ? 2 : 8), 0, 0),
                };
                radios.Add(radio);
                page.Controls.Add(radio);
                Label explanation = Text(detail, small, Theme.MutedText, width - form.LogicalToDeviceUnits(20));
                explanation.Margin = new Padding(form.LogicalToDeviceUnits(20), 0, 0, 0);
                page.Controls.Add(explanation);
            }
            if (radios.Count > 0) page.Controls[^1].Margin = new Padding(form.LogicalToDeviceUnits(20), 0, 0, form.LogicalToDeviceUnits(14));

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

            if (content.Links is { Length: > 0 })
            {
                FlowLayoutPanel links = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, form.LogicalToDeviceUnits(12), 0, 0) };
                foreach ((string text, string url) in content.Links)
                {
                    LinkLabel link = new LinkLabel
                    {
                        Text = text,
                        Font = body,
                        AutoSize = true,
                        LinkColor = Theme.Accent,
                        ActiveLinkColor = Theme.Accent,
                        VisitedLinkColor = Theme.Accent,
                        LinkBehavior = LinkBehavior.HoverUnderline,
                        Margin = new Padding(0, 0, form.LogicalToDeviceUnits(16), 0),
                        UseMnemonic = false,
                    };
                    link.LinkClicked += (s, e) => Updater.OpenInBrowser(url);
                    links.Controls.Add(link);
                }
                page.Controls.Add(links);
            }

            // Choices, one per line, then OK on the right.
            List<CheckBox> checkBoxes = new List<CheckBox>();
            foreach ((string text, bool isChecked) in content.Choices ?? Array.Empty<(string, bool)>())
            {
                CheckBox box = new CheckBox { Text = text, Checked = isChecked, AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(0, form.LogicalToDeviceUnits(checkBoxes.Count == 0 ? 14 : 4), 0, 0) };
                checkBoxes.Add(box);
                page.Controls.Add(box);
            }

            // Buttons on the right: an optional second one (outlined), then the main one.
            TableLayoutPanel buttons = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Dock = DockStyle.Fill, Margin = new Padding(0, form.LogicalToDeviceUnits(18), 0, 0) };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            if (content.SecondButton is var (secondText, _))
            {
                Button second = new Button
                {
                    Text = secondText,
                    DialogResult = DialogResult.Retry, // closes the window; its action runs once it's gone
                    AutoSize = true,
                    MinimumSize = form.LogicalToDeviceUnits(new Size(96, 32)),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Theme.Surface,
                    ForeColor = Theme.Accent,
                    Font = keys,
                    Anchor = AnchorStyles.Right,
                    Margin = new Padding(0, 0, form.LogicalToDeviceUnits(10), 0),
                    UseMnemonic = false,
                };
                second.FlatAppearance.BorderColor = Theme.Accent;
                second.FlatAppearance.BorderSize = 1;
                buttons.Controls.Add(second, 1, 0);
            }
            Button ok = new Button
            {
                Text = content.ButtonText ?? L.GotIt,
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
            buttons.Controls.Add(ok, 2, 0);
            page.Controls.Add(buttons);

            form.Controls.Add(page);
            form.AcceptButton = ok;
            form.CancelButton = ok;
            DialogResult result = form.ShowDialog();

            foreach (Font font in new[] { body, small, title, keys }) font.Dispose();
            DialogAnswers answers = new DialogAnswers(checkBoxes.Select(box => box.Checked).ToArray(), Math.Max(0, radios.FindIndex(r => r.Checked)));
            // After the window is closed, so what the action shows (e.g. "You have the latest version") isn't hidden behind it.
            if (result == DialogResult.Retry) content.SecondButton?.OnClick();
            return answers;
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
