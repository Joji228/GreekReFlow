using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// What the settings, welcome and update windows share: the theme's colors, the fonts, and small helpers that
    /// make labels, check boxes, links and buttons the same way everywhere. Sizes are given at 100% and scaled.
    /// </summary>
    internal abstract class ThemedForm : Form
    {
        protected readonly Font BodyFont = new Font("Segoe UI", 10f);
        protected readonly Font SmallFont = new Font("Segoe UI", 9f);
        protected readonly Font TitleFont = new Font("Segoe UI Semibold", 15f);
        protected readonly Font StrongFont = new Font("Segoe UI Semibold", 10f);
        protected readonly Font HeadingFont = new Font("Segoe UI Semibold", 8.5f);

        /// <summary>The on/off shortcut picker in this window, if any: it gets the keys while it waits for one.</summary>
        protected HotkeyPicker? Picker;

        protected ThemedForm()
        {
            Theme.Refresh();
            FormBorderStyle = FormBorderStyle.FixedSingle;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            ShowInTaskbar = true;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = BodyFont;
            KeyPreview = true;
            HandleCreated += (s, e) => Theme.ApplyTitleBar(this);
            Deactivate += (s, e) => Picker?.StopRecording();
            FormClosed += (s, e) => Hotkey.IsRecording = false;
        }

        /// <summary>
        /// On a short screen (1366×768, or a big text size) a window taller than the screen stops growing and
        /// scrolls instead, so its bottom buttons are never out of reach.
        /// </summary>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle screen = Screen.FromControl(this).WorkingArea;
            if (Height <= screen.Height) return;
            AutoSize = false;
            AutoScroll = true;
            Size = new Size(Width + SystemInformation.VerticalScrollBarWidth, screen.Height);
            Location = new Point(Math.Max(screen.Left, Left), screen.Top);
        }

        /// <summary>While the picker waits for a shortcut, every key press in the window is a candidate.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (Picker is { IsRecording: true } picker) return picker.HandleKey(keyData);
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing) return;
            foreach (Font font in new[] { BodyFont, SmallFont, TitleFont, StrongFont, HeadingFont }) font.Dispose();
        }

        public Padding Scale(Padding p) => new Padding(
            LogicalToDeviceUnits(p.Left), LogicalToDeviceUnits(p.Top),
            LogicalToDeviceUnits(p.Right), LogicalToDeviceUnits(p.Bottom));

        public static TableLayoutPanel Column() => new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = Padding.Empty, Anchor = AnchorStyles.Top | AnchorStyles.Left };

        /// <summary>A thin line across the window between parts.</summary>
        public Control Line(int top = 14, int bottom = 12) => new Panel
        {
            Height = Math.Max(1, LogicalToDeviceUnits(1)),
            BackColor = Theme.Border,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = Scale(new Padding(0, top, 0, bottom)),
        };

        public Label Label(string text, Font font, Color color, int maxWidth) => new Label
        {
            Text = text,
            Font = font,
            ForeColor = color,
            AutoSize = true,
            MaximumSize = new Size(maxWidth, 0),
            Margin = Padding.Empty,
            UseMnemonic = false,
        };

        /// <summary>A small blue heading in capitals, as in the settings window.</summary>
        public Label Heading(TableLayoutPanel column, string text, bool first, int maxWidth)
        {
            Label heading = Label(text, HeadingFont, Theme.Accent, maxWidth);
            heading.Margin = Scale(new Padding(0, first ? 0 : 18, 0, 0));
            column.Controls.Add(heading);
            return heading;
        }

        public CheckBox CheckBox(string text, bool first) => new ThemedCheckBox
        {
            Text = text,
            AutoSize = true,
            ForeColor = Theme.Text,
            Margin = Scale(new Padding(0, first ? 6 : 10, 0, 0)),
        };

        public RadioButton RadioButton(string text, bool first) => new ThemedRadioButton
        {
            Text = text,
            AutoSize = true,
            ForeColor = Theme.Text,
            Margin = Scale(new Padding(0, first ? 6 : 10, 0, 0)),
        };

        /// <summary>Muted text indented under a check box or option, lined up with its text.</summary>
        public Label Detail(string text, int maxWidth)
        {
            int indent = LogicalToDeviceUnits(Toggle.TextOffset);
            Label label = Label(text, SmallFont, Theme.MutedText, maxWidth - indent);
            label.Margin = new Padding(indent, 0, 0, 0);
            return label;
        }

        public LinkLabel Link(string text, Action onClick, Font? font = null)
        {
            LinkLabel link = new LinkLabel
            {
                Text = text,
                Font = font ?? BodyFont,
                AutoSize = true,
                LinkColor = Theme.Accent,
                ActiveLinkColor = Theme.Accent,
                VisitedLinkColor = Theme.Accent,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Anchor = AnchorStyles.Left,
                Margin = Scale(new Padding(0, 0, 16, 0)),
                UseMnemonic = false,
            };
            link.LinkClicked += (s, e) => onClick();
            return link;
        }

        public Control Links(Padding margin, params (string Text, Action OnClick)[] links)
        {
            FlowLayoutPanel row = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = margin };
            foreach ((string text, Action onClick) in links) row.Controls.Add(Link(text, onClick));
            return row;
        }

        /// <summary>A filled blue button: the main action.</summary>
        public Button AccentButton(string text)
        {
            Button button = new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = LogicalToDeviceUnits(new Size(96, 32)),
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Accent,
                ForeColor = Color.White,
                Font = StrongFont,
                Margin = Padding.Empty,
                UseMnemonic = false,
            };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        /// <summary>An outlined button: a second choice next to the main one.</summary>
        public Button OutlineButton(string text)
        {
            Button button = new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = LogicalToDeviceUnits(new Size(96, 32)),
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Surface,
                ForeColor = Theme.Accent,
                Font = StrongFont,
                Margin = Padding.Empty,
                UseMnemonic = false,
            };
            button.FlatAppearance.BorderColor = Theme.Accent;
            button.FlatAppearance.BorderSize = 1;
            return button;
        }

        /// <summary>A small outlined button for an action inside a section: Change…, Remove, Words kept as typed….</summary>
        public Button SmallButton(string text, Action onClick)
        {
            Button button = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = LogicalToDeviceUnits(new Size(0, 28)),
                Padding = Scale(new Padding(8, 0, 8, 0)),
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Surface,
                ForeColor = Theme.Accent,
                Font = SmallFont,
                Margin = Scale(new Padding(0, 0, 8, 0)),
                Cursor = Cursors.Hand,
                UseMnemonic = false,
            };
            button.FlatAppearance.BorderColor = Theme.Accent;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.MouseOverBackColor = Theme.Hover;
            button.Click += (s, e) => onClick();
            return button;
        }

        /// <summary>Restyles a button as the main action (filled) or a second one (outlined).</summary>
        public static void SetAccent(Button button, bool filled)
        {
            button.BackColor = filled ? Theme.Accent : Theme.Surface;
            button.ForeColor = filled ? Color.White : Theme.Accent;
            button.FlatAppearance.BorderColor = Theme.Accent;
            button.FlatAppearance.BorderSize = filled ? 0 : 1;
        }

        /// <summary>A key drawn like a key cap: Shift + Space.</summary>
        public Label KeyCap(string text) => new Label
        {
            Text = text,
            Font = HeadingFont,
            AutoSize = true,
            BackColor = Theme.KeyCap,
            ForeColor = Theme.Text,
            Padding = Scale(new Padding(7, 3, 7, 3)),
            Margin = Scale(new Padding(0, 0, 12, 0)),
            Anchor = AnchorStyles.Left,
            UseMnemonic = false,
        };

        /// <summary>
        /// "ΕΛ | EN": the language of the app, switched at once. The window is built again in the new language by
        /// <paramref name="onChanged"/>.
        /// </summary>
        public Control LanguageSwitch(Action onChanged)
        {
            FlowLayoutPanel row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty, Anchor = AnchorStyles.Right | AnchorStyles.Top };
            foreach ((UiLanguage language, string text, string name) in new[] { (UiLanguage.Greek, "ΕΛ", "Ελληνικά"), (UiLanguage.English, "EN", "English") })
            {
                bool current = L.Language == language;
                Button button = new Button
                {
                    Text = text,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    Padding = Scale(new Padding(6, 0, 6, 0)),
                    MinimumSize = LogicalToDeviceUnits(new Size(40, 28)),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = current ? Theme.Accent : Theme.Surface,
                    ForeColor = current ? Color.White : Theme.MutedText,
                    Font = HeadingFont,
                    Margin = Padding.Empty,
                    UseMnemonic = false,
                    AccessibleName = name,
                    TabStop = !current,
                };
                button.FlatAppearance.BorderColor = current ? Theme.Accent : Theme.Border;
                button.FlatAppearance.BorderSize = 1;
                button.Click += (s, e) =>
                {
                    if (L.Language == language) return;
                    Settings.Language = language;
                    L.Language = language;
                    onChanged();
                };
                row.Controls.Add(button);
            }
            return row;
        }

        /// <summary>
        /// Check boxes and options drawn in the theme's colors: the Windows ones are light even in dark mode,
        /// where the option dots also read backwards. Ticked: a blue box with a white check, or a blue dot.
        /// </summary>
        public static class Toggle
        {
            private const int Box = 16, Gap = 8;
            public const int TextOffset = Box + Gap;

            public static Size PreferredSize(ButtonBase control)
            {
                Size text = TextRenderer.MeasureText(control.Text, control.Font, Size.Empty, TextFormatFlags.NoPrefix);
                int box = control.LogicalToDeviceUnits(Box);
                return new Size(control.LogicalToDeviceUnits(TextOffset) + text.Width + 2, Math.Max(box, text.Height) + control.LogicalToDeviceUnits(4));
            }

            public static void Paint(ButtonBase control, Graphics g, bool isChecked, bool round, bool focused)
            {
                g.Clear(control.Parent?.BackColor ?? Theme.Surface);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int size = control.LogicalToDeviceUnits(Box);
                RectangleF box = new RectangleF(1, (control.Height - size) / 2f, size - 2, size - 2);
                Color accent = control.Enabled ? Theme.Accent : Theme.Off;
                Color border = control.Enabled ? Theme.MutedText : Theme.Border;
                float stroke = Math.Max(1.2f, size / 12f);

                if (round)
                {
                    using Pen ring = new Pen(isChecked ? accent : border, stroke);
                    g.DrawEllipse(ring, box);
                    if (isChecked)
                    {
                        RectangleF dot = RectangleF.Inflate(box, -size / 4.2f, -size / 4.2f);
                        using SolidBrush fill = new SolidBrush(accent);
                        g.FillEllipse(fill, dot);
                    }
                }
                else
                {
                    using GraphicsPath path = Theme.RoundedRectangle(box, size / 5f);
                    if (isChecked)
                    {
                        using SolidBrush fill = new SolidBrush(accent);
                        g.FillPath(fill, path);
                        using Pen tick = new Pen(Color.White, Math.Max(1.6f, size / 8f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                        g.DrawLines(tick, new[]
                        {
                            new PointF(box.Left + box.Width * 0.24f, box.Top + box.Height * 0.52f),
                            new PointF(box.Left + box.Width * 0.43f, box.Top + box.Height * 0.70f),
                            new PointF(box.Left + box.Width * 0.77f, box.Top + box.Height * 0.32f),
                        });
                    }
                    else
                    {
                        using Pen pen = new Pen(border, stroke);
                        g.DrawPath(pen, path);
                    }
                }

                int x = control.LogicalToDeviceUnits(TextOffset);
                Rectangle textArea = new Rectangle(x, 0, control.Width - x, control.Height);
                TextRenderer.DrawText(g, control.Text, control.Font, textArea, control.Enabled ? control.ForeColor : Theme.MutedText,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                if (focused)
                {
                    Size text = TextRenderer.MeasureText(control.Text, control.Font, Size.Empty, TextFormatFlags.NoPrefix);
                    ControlPaint.DrawFocusRectangle(g, new Rectangle(x - 2, (control.Height - text.Height) / 2, text.Width + 4, text.Height));
                }
            }
        }

        private sealed class ThemedCheckBox : System.Windows.Forms.CheckBox
        {
            public ThemedCheckBox()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                UseMnemonic = false;
            }

            public override Size GetPreferredSize(Size proposedSize) => Toggle.PreferredSize(this);
            protected override void OnPaint(PaintEventArgs e) => Toggle.Paint(this, e.Graphics, Checked, round: false, Focused && ShowFocusCues);
        }

        private sealed class ThemedRadioButton : System.Windows.Forms.RadioButton
        {
            public ThemedRadioButton()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                UseMnemonic = false;
            }

            public override Size GetPreferredSize(Size proposedSize) => Toggle.PreferredSize(this);
            protected override void OnPaint(PaintEventArgs e) => Toggle.Paint(this, e.Graphics, Checked, round: true, Focused && ShowFocusCues);
        }
    }
}
