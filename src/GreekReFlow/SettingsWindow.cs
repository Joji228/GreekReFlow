using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// Every setting in one small window, in groups, opened by clicking the tray icon. Each change applies at
    /// once (there is no Save). Made when opened and freed when closed, so it costs nothing the rest of the time.
    /// Two columns, so it stays short enough for a 1366×768 screen or a 1080p one at 125%.
    /// </summary>
    internal sealed class SettingsWindow : Form
    {
        private const string ModeHeading = "WHAT IT DOES";

        private readonly TrayManager _tray;
        private readonly Font _body = new Font("Segoe UI", 10f);
        private readonly Font _small = new Font("Segoe UI", 9f);
        private readonly Font _title = new Font("Segoe UI Semibold", 15f);
        private readonly Font _strong = new Font("Segoe UI Semibold", 10f);
        private readonly Font _heading = new Font("Segoe UI Semibold", 8.5f);
        private readonly Bitmap _logo;
        private readonly int _column; // width of each column's text

        private readonly CheckBox _on, _switchKeyboard, _questionMark, _undo, _startup, _sounds, _autoUpdate;
        private readonly RadioButton _keyboardFix, _greeklish;
        private readonly Control _switchKeyboardDetail, _questionMarkDetail, _columns;
        private readonly Label _modeHeading, _hotkeyCap, _hotkeyNote;
        private readonly LinkLabel _changeHotkey, _resetHotkey;
        private readonly Button _update;
        private bool _loading; // filling in the values, not the user clicking

        public SettingsWindow(TrayManager tray)
        {
            _tray = tray;
            Theme.Refresh();

            Text = "GreekReFlow settings";
            Icon = tray.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = true;
            ShowInTaskbar = true;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = _body;
            KeyPreview = true;
            HandleCreated += (s, e) => Theme.ApplyTitleBar(this);
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            // Something may have been changed from the tray menu meanwhile.
            Activated += (s, e) => RefreshValues();

            _column = LogicalToDeviceUnits(300);
            TableLayoutPanel page = new TableLayoutPanel
            {
                AutoSize = true,
                ColumnCount = 1,
                Padding = Scale(new Padding(24, 20, 24, 18)),
                BackColor = Theme.Surface,
            };

            // Logo, name and version; on the right, "Update to …" when a new version is out.
            TableLayoutPanel header = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Dock = DockStyle.Fill, Margin = Padding.Empty };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            int logoSize = LogicalToDeviceUnits(40);
            using (Icon big = new Icon(tray.AppIcon, logoSize, logoSize)) _logo = big.ToBitmap();
            PictureBox logo = new PictureBox
            {
                Image = _logo,
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(logoSize, logoSize),
                Margin = Scale(new Padding(0, 0, 12, 0)),
            };
            header.Controls.Add(logo, 0, 0);
            header.SetRowSpan(logo, 2);
            header.Controls.Add(Label("GreekReFlow", _title, Theme.Text), 1, 0);
            header.Controls.Add(Label($"Version {HelpContent.Version}", _small, Theme.MutedText), 1, 1);
            _update = AccentButton("");
            _update.Visible = false;
            _update.Anchor = AnchorStyles.Right;
            _update.Click += (s, e) => { Close(); _tray.RequestUpdate(); };
            header.Controls.Add(_update, 2, 0);
            header.SetRowSpan(_update, 2);
            page.Controls.Add(header);

            TableLayoutPanel status = Column();
            status.Margin = Scale(new Padding(0, 10, 0, 0));
            _on = Check(status, "GreekReFlow is on", null, out _, first: true);
            _on.Font = _strong;
            _on.CheckedChanged += (s, e) => { if (!_loading) _tray.RequestToggle(); };

            // "Turn on or off with [Shift+Space]  Change  Reset", then a line for "press the new shortcut".
            int indent = LogicalToDeviceUnits(Toggle.TextOffset);
            FlowLayoutPanel hotkeyRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(indent, LogicalToDeviceUnits(2), 0, 0) };
            Label turnOnWith = Label("Turn on or off from anywhere with", _small, Theme.MutedText);
            turnOnWith.Anchor = AnchorStyles.Left;
            turnOnWith.Margin = Scale(new Padding(0, 0, 6, 0));
            _hotkeyCap = new Label
            {
                Font = _heading,
                AutoSize = true,
                BackColor = Theme.KeyCap,
                ForeColor = Theme.Text,
                Padding = Scale(new Padding(7, 3, 7, 3)),
                Margin = Scale(new Padding(0, 0, 12, 0)),
                Anchor = AnchorStyles.Left,
                UseMnemonic = false,
            };
            _changeHotkey = SmallLink("Change", StartRecording);
            _resetHotkey = SmallLink("Reset to Shift+Space", () => SetHotkey(Hotkey.Default));
            hotkeyRow.Controls.AddRange(new Control[] { turnOnWith, _hotkeyCap, _changeHotkey, _resetHotkey });
            status.Controls.Add(hotkeyRow);
            _hotkeyNote = Label("", _small, Theme.Accent);
            _hotkeyNote.MaximumSize = new Size(_column * 2 - indent, 0);
            _hotkeyNote.Margin = new Padding(indent, LogicalToDeviceUnits(4), 0, 0);
            _hotkeyNote.Visible = false;
            status.Controls.Add(_hotkeyNote);
            Deactivate += (s, e) => StopRecording();
            FormClosed += (s, e) => Hotkey.IsRecording = false;
            page.Controls.Add(status);
            page.Controls.Add(Line());

            // Left: what it does and how it types. Right: general and the lists.
            TableLayoutPanel left = Column(), right = Column();
            left.Margin = Scale(new Padding(0, 0, 32, 0));

            _modeHeading = Heading(left, ModeHeading, first: true);
            _keyboardFix = Radio(left, "Fix the keyboard language", "Greek keyboard, but you forget to switch it: kalhm;era becomes καλημέρα, ηελλο becomes hello. Missed a word? Press Shift twice to swap it.", first: true);
            _greeklish = Radio(left, "Greeklish → Greek", "Keep the English keyboard: type kalimera, get καλημέρα.", first: false);
            _keyboardFix.CheckedChanged += (s, e) => { if (!_loading && _keyboardFix.Checked) ChangeMode(Mode.KeyboardFix); };
            _greeklish.CheckedChanged += (s, e) => { if (!_loading && _greeklish.Checked) ChangeMode(Mode.Greeklish); };

            Heading(left, "TYPING", first: false);
            _switchKeyboard = Check(left, "Switch the keyboard after a fix", "So the next word is typed in the right language.", out _switchKeyboardDetail, first: true);
            _switchKeyboard.CheckedChanged += (s, e) => { if (!_loading) { Settings.SwitchKeyboard = _switchKeyboard.Checked; _tray.RaiseSettingsChanged(); } };
            _questionMark = Check(left, "Greek question mark: ? becomes ;", "After a word that became Greek.", out _questionMarkDetail, first: true);
            _questionMark.CheckedChanged += (s, e) => { if (!_loading) { Settings.GreekQuestionMark = _questionMark.Checked; _tray.RaiseSettingsChanged(); } };
            _undo = Check(left, "Backspace twice undoes a fix", "Right after a fix: puts back what you typed and leaves that word alone from then on.", out _, first: false);
            _undo.CheckedChanged += (s, e) => { if (!_loading) { Settings.UndoWithBackspace = _undo.Checked; _tray.RaiseSettingsChanged(); } };

            Heading(right, "GENERAL", first: true);
            _startup = Check(right, "Start with Windows", null, out _, first: true);
            _startup.CheckedChanged += (s, e) => { if (!_loading) _tray.SetStartup(_startup.Checked); };
            _sounds = Check(right, "Sounds", "A short chime when it turns on or off.", out _, first: false);
            _sounds.CheckedChanged += (s, e) => { if (!_loading) Settings.Sounds = _sounds.Checked; };
            _autoUpdate = Check(right, "Check for updates daily", null, out _, first: false);
            _autoUpdate.CheckedChanged += (s, e) => { if (!_loading) Settings.CheckForUpdates = _autoUpdate.Checked; };
            // The answer comes up in front of this window, which stays open.
            right.Controls.Add(Links(Scale(new Padding(24, 2, 0, 0)), ("Check now", _tray.CheckForUpdates)));

            // Light, Dark or like Windows: in a panel of their own, so they don't group with the mode options.
            Label look = Label("Look", _body, Theme.Text);
            look.Margin = Scale(new Padding(0, 10, 0, 0));
            right.Controls.Add(look);
            FlowLayoutPanel looks = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Scale(new Padding(0, 2, 0, 0)) };
            Appearance current = Settings.Appearance;
            foreach ((Appearance appearance, string text) in new[] { (Appearance.Light, "Light"), (Appearance.Dark, "Dark"), (Appearance.LikeWindows, "Like Windows") })
            {
                RadioButton option = new ThemedRadioButton { Text = text, AutoSize = true, ForeColor = Theme.Text, Checked = appearance == current, Margin = Scale(new Padding(0, 0, 14, 0)) };
                option.CheckedChanged += (s, e) => { if (option.Checked && !_loading) ChangeAppearance(appearance); };
                looks.Controls.Add(option);
            }
            right.Controls.Add(looks);

            Heading(right, "YOUR LISTS", first: false);
            Label listsNote = Label("Plain text files, one entry per line. Changes apply as soon as you save.", _small, Theme.MutedText);
            listsNote.Margin = Scale(new Padding(0, 6, 0, 0));
            right.Controls.Add(listsNote);
            right.Controls.Add(Links(Scale(new Padding(0, 4, 0, 0)),
                ("Words kept as typed…", _tray.OpenKeptWords),
                ("Apps where it's off…", _tray.OpenExcludedApps)));

            TableLayoutPanel columns = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
            columns.Controls.Add(left, 0, 0);
            columns.Controls.Add(right, 1, 0);
            _columns = columns;
            page.Controls.Add(columns);
            page.Controls.Add(Line());

            // How to use and About on the left, Close on the right.
            TableLayoutPanel footer = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill, Margin = Scale(new Padding(0, 4, 0, 0)) };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Control help = Links(Padding.Empty, ("How to use", _tray.ShowHelp), ("About", _tray.ShowAbout));
            help.Anchor = AnchorStyles.Left;
            footer.Controls.Add(help, 0, 0);
            Button close = AccentButton("Close");
            close.Anchor = AnchorStyles.Right;
            close.Click += (s, e) => Close();
            footer.Controls.Add(close, 1, 0);
            page.Controls.Add(footer);

            Controls.Add(page);
            RefreshValues();
        }

        /// <summary>Shows the current settings (after a change here, from the tray menu or from the on/off shortcut).</summary>
        public void RefreshValues()
        {
            if (IsDisposed) return;
            _loading = true;
            try
            {
                _on.Checked = _tray.IsOn;
                Mode mode = Settings.Mode;
                _keyboardFix.Checked = mode == Mode.KeyboardFix;
                _greeklish.Checked = mode == Mode.Greeklish;
                // Each of these only does something in one mode.
                _switchKeyboard.Visible = _switchKeyboardDetail.Visible = mode == Mode.KeyboardFix;
                _questionMark.Visible = _questionMarkDetail.Visible = mode == Mode.Greeklish;
                _switchKeyboard.Checked = Settings.SwitchKeyboard;
                _questionMark.Checked = Settings.GreekQuestionMark;
                _undo.Checked = Settings.UndoWithBackspace;
                _startup.Checked = TrayManager.IsStartupEnabled();
                _sounds.Checked = Settings.Sounds;
                _autoUpdate.Checked = Settings.CheckForUpdates;
                Version? update = _tray.AvailableUpdate;
                _update.Visible = update != null;
                if (update != null) _update.Text = $"Update to {update}";
                if (!Hotkey.IsRecording) ShowHotkey();
            }
            finally
            {
                _loading = false;
            }
        }

        private void ShowHotkey()
        {
            _hotkeyCap.Text = Hotkey.ToText(Hotkey.Current);
            _hotkeyNote.Visible = false;
            _changeHotkey.Visible = true;
            _resetHotkey.Visible = Hotkey.Current != Hotkey.Default;
        }

        /// <summary>"Change": the next shortcut pressed in this window becomes the on/off shortcut.</summary>
        private void StartRecording()
        {
            Hotkey.IsRecording = true; // the keyboard hook lets keys through to this window meanwhile
            _hotkeyCap.Text = "Press the new shortcut…";
            _hotkeyNote.Text = "Hold Ctrl, Alt or Shift and press a key. Esc to cancel.";
            _hotkeyNote.Visible = true;
            _changeHotkey.Visible = _resetHotkey.Visible = false;
            ActiveControl = null; // so Space or Enter doesn't also click whatever had the focus
        }

        private void StopRecording()
        {
            if (!Hotkey.IsRecording) return;
            Hotkey.IsRecording = false;
            ShowHotkey();
        }

        private void SetHotkey(Keys hotkey)
        {
            Hotkey.IsRecording = false;
            Hotkey.Set(hotkey);
            _tray.UpdateStatus(_tray.IsOn); // the tray tooltip and menu show the shortcut
            ShowHotkey();
        }

        /// <summary>While recording, every key press in the window is a candidate shortcut.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!Hotkey.IsRecording) return base.ProcessCmdKey(ref msg, keyData);
            Keys key = keyData & Keys.KeyCode;
            if (key is Keys.ShiftKey or Keys.ControlKey or Keys.Menu or Keys.LWin or Keys.RWin) return true; // wait for the key itself
            if (keyData == Keys.Escape)
            {
                StopRecording();
                return true;
            }
            string? problem = Hotkey.Problem(keyData);
            if (problem != null) _hotkeyNote.Text = $"{Hotkey.ToText(keyData)}: {problem} Esc to cancel.";
            else SetHotkey(keyData);
            return true;
        }

        private LinkLabel SmallLink(string text, Action onClick)
        {
            LinkLabel link = new LinkLabel
            {
                Text = text,
                Font = _small,
                AutoSize = true,
                LinkColor = Theme.Accent,
                ActiveLinkColor = Theme.Accent,
                VisitedLinkColor = Theme.Accent,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Anchor = AnchorStyles.Left,
                Margin = Scale(new Padding(0, 0, 12, 0)),
                UseMnemonic = false,
            };
            link.LinkClicked += (s, e) => onClick();
            return link;
        }

        /// <summary>New colors: open the window again in its place, built in them.</summary>
        private void ChangeAppearance(Appearance appearance)
        {
            Settings.Appearance = appearance;
            Theme.Refresh();
            BeginInvoke(() =>
            {
                Point at = Location;
                Close();
                _tray.ShowSettingsWindow(at);
            });
        }

        /// <summary>Loading the other mode's word lists takes a moment: grey the settings out and say so meanwhile.</summary>
        private void ChangeMode(Mode mode)
        {
            _columns.Enabled = false;
            _modeHeading.Text = ModeHeading + "  ·  LOADING…";
            Update(); // paint that now: the loading below keeps this window busy
            try
            {
                _tray.RequestMode(mode);
            }
            finally
            {
                _modeHeading.Text = ModeHeading;
                _columns.Enabled = true;
                RefreshValues();
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing) return;
            foreach (Font font in new[] { _body, _small, _title, _strong, _heading }) font.Dispose();
            _logo.Dispose();
        }

        private static TableLayoutPanel Column() => new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Margin = Padding.Empty, Anchor = AnchorStyles.Top | AnchorStyles.Left };

        /// <summary>A thin line across the window between parts.</summary>
        private Control Line() => new Panel
        {
            Height = Math.Max(1, LogicalToDeviceUnits(1)),
            BackColor = Theme.Border,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = Scale(new Padding(0, 14, 0, 12)),
        };

        private Label Heading(TableLayoutPanel column, string text, bool first)
        {
            Label heading = Label(text, _heading, Theme.Accent);
            heading.Margin = Scale(new Padding(0, first ? 0 : 18, 0, 0));
            column.Controls.Add(heading);
            return heading;
        }

        /// <param name="detail">A line of explanation under it, or null.</param>
        private CheckBox Check(TableLayoutPanel column, string text, string? detail, out Control detailLabel, bool first)
        {
            CheckBox box = new ThemedCheckBox
            {
                Text = text,
                AutoSize = true,
                ForeColor = Theme.Text,
                Margin = Scale(new Padding(0, first ? 6 : 10, 0, 0)),
            };
            column.Controls.Add(box);
            detailLabel = Detail(column, detail);
            return box;
        }

        private RadioButton Radio(TableLayoutPanel column, string text, string detail, bool first)
        {
            RadioButton radio = new ThemedRadioButton
            {
                Text = text,
                AutoSize = true,
                ForeColor = Theme.Text,
                Margin = Scale(new Padding(0, first ? 6 : 10, 0, 0)),
            };
            column.Controls.Add(radio);
            Detail(column, detail);
            return radio;
        }

        /// <summary>Muted text indented under a check box or option, lined up with its text.</summary>
        private Control Detail(TableLayoutPanel column, string? text)
        {
            int indent = LogicalToDeviceUnits(Toggle.TextOffset);
            Label label = Label(text ?? "", _small, Theme.MutedText);
            label.MaximumSize = new Size(_column - indent, 0);
            label.Margin = new Padding(indent, 0, 0, 0);
            label.Visible = text != null;
            column.Controls.Add(label);
            return label;
        }

        private Control Links(Padding margin, params (string Text, Action OnClick)[] links)
        {
            FlowLayoutPanel row = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = margin };
            foreach ((string text, Action onClick) in links)
            {
                LinkLabel link = new LinkLabel
                {
                    Text = text,
                    Font = _body,
                    AutoSize = true,
                    LinkColor = Theme.Accent,
                    ActiveLinkColor = Theme.Accent,
                    VisitedLinkColor = Theme.Accent,
                    LinkBehavior = LinkBehavior.HoverUnderline,
                    Margin = Scale(new Padding(0, 0, 16, 0)),
                    UseMnemonic = false,
                };
                link.LinkClicked += (s, e) => onClick();
                row.Controls.Add(link);
            }
            return row;
        }

        private Button AccentButton(string text)
        {
            Button button = new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = LogicalToDeviceUnits(new Size(96, 32)),
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Accent,
                ForeColor = Color.White,
                Font = _strong,
                Margin = Padding.Empty,
                UseMnemonic = false,
            };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        private Label Label(string text, Font font, Color color) => new Label
        {
            Text = text,
            Font = font,
            ForeColor = color,
            AutoSize = true,
            MaximumSize = new Size(_column, 0),
            Margin = Padding.Empty,
            UseMnemonic = false,
        };

        private Padding Scale(Padding p) => new Padding(
            LogicalToDeviceUnits(p.Left), LogicalToDeviceUnits(p.Top),
            LogicalToDeviceUnits(p.Right), LogicalToDeviceUnits(p.Bottom));

        /// <summary>
        /// Check boxes and options drawn in the theme's colors: the Windows ones are light even in dark mode,
        /// where the option dots also read backwards. Ticked: a blue box with a white check, or a blue dot.
        /// </summary>
        private static class Toggle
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

        private sealed class ThemedCheckBox : CheckBox
        {
            public ThemedCheckBox()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                UseMnemonic = false;
            }

            public override Size GetPreferredSize(Size proposedSize) => Toggle.PreferredSize(this);
            protected override void OnPaint(PaintEventArgs e) => Toggle.Paint(this, e.Graphics, Checked, round: false, Focused && ShowFocusCues);
        }

        private sealed class ThemedRadioButton : RadioButton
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
