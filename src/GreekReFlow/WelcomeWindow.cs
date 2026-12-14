using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// The welcome guide, shown the first time GreekReFlow starts and from the tray menu later: what it does and
    /// how you type Greek, the on/off shortcut (or none), all the shortcuts, and where to find it afterwards.
    /// Four short steps with Back and Next; each choice applies at once. The language can be switched on any step.
    /// </summary>
    internal sealed class WelcomeWindow : ThemedForm
    {
        private const int Steps = 4;

        private readonly Icon _icon;
        private readonly Action<Mode> _applyMode;
        private readonly Action _settingsChanged;
        private readonly Action _hotkeyChanged;
        private readonly Func<bool> _isStartupEnabled;
        private readonly Action<bool> _setStartup;
        private readonly Bitmap _logo;
        private readonly int _width;
        /// <summary>The user switched ΕΛ/EN here.</summary>
        public event Action? LanguageChanged;

        private int _step;
        private Mode _mode;
        private Control? _initialFocus; // where the keyboard starts on this step (Next if none)

        /// <param name="applyMode">The user picked how they type Greek.</param>
        /// <param name="settingsChanged">A setting the running program uses changed.</param>
        /// <param name="hotkeyChanged">The on/off shortcut changed.</param>
        public WelcomeWindow(Icon icon, Action<Mode> applyMode, Action settingsChanged, Action hotkeyChanged, Func<bool> isStartupEnabled, Action<bool> setStartup)
        {
            _icon = icon;
            _applyMode = applyMode;
            _settingsChanged = settingsChanged;
            _hotkeyChanged = hotkeyChanged;
            _isStartupEnabled = isStartupEnabled;
            _setStartup = setStartup;
            _mode = Settings.Mode;
            Icon = icon;
            MinimizeBox = false;
            TopMost = true;
            _width = LogicalToDeviceUnits(500);
            int logoSize = LogicalToDeviceUnits(40);
            using (Icon big = new Icon(icon, logoSize, logoSize)) _logo = big.ToBitmap();
            Build();
        }

        /// <summary>Builds the window for the step and language in use, in place of what was there.</summary>
        private void Build()
        {
            SuspendLayout();
            Picker?.StopRecording();
            Picker = null;
            _initialFocus = null;
            Control[] old = new Control[Controls.Count];
            Controls.CopyTo(old, 0);
            Controls.Clear();
            foreach (Control control in old) control.Dispose();
            Text = L.WelcomeWindowTitle;

            TableLayoutPanel page = new TableLayoutPanel
            {
                AutoSize = true,
                ColumnCount = 1,
                Padding = Scale(new Padding(28, 22, 28, 20)),
                BackColor = Theme.Surface,
            };

            // Logo, the step's title and "Step 2 of 4"; the language on the right.
            TableLayoutPanel header = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Dock = DockStyle.Fill, Margin = Scale(new Padding(0, 0, 0, 14)) };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            PictureBox logo = new PictureBox { Image = _logo, SizeMode = PictureBoxSizeMode.Zoom, Size = _logo.Size, Margin = Scale(new Padding(0, 0, 12, 0)) };
            header.Controls.Add(logo, 0, 0);
            header.SetRowSpan(logo, 2);
            int titleWidth = _width - _logo.Width - LogicalToDeviceUnits(110);
            header.Controls.Add(Label(StepTitle(), TitleFont, Theme.Text, titleWidth), 1, 0);
            header.Controls.Add(Label(L.StepOf(_step + 1, Steps), SmallFont, Theme.MutedText, titleWidth), 1, 1);
            Control language = LanguageSwitch(() =>
            {
                Build();
                LanguageChanged?.Invoke(); // the tray menu and any open window follow
            });
            header.Controls.Add(language, 2, 0);
            header.SetRowSpan(language, 2);
            page.Controls.Add(header);

            TableLayoutPanel body = Column();
            body.MinimumSize = new Size(_width, LogicalToDeviceUnits(300));
            switch (_step)
            {
                case 0: BuildWelcome(body); break;
                case 1: BuildHotkey(body); break;
                case 2: BuildShortcuts(body); break;
                default: BuildTray(body); break;
            }
            page.Controls.Add(body);

            // Back and Next (Finish on the last step) on the right.
            TableLayoutPanel footer = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Dock = DockStyle.Fill, Margin = Scale(new Padding(0, 18, 0, 0)) };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Button back = OutlineButton(L.Back);
            back.Visible = _step > 0;
            back.Anchor = AnchorStyles.Right;
            back.Margin = Scale(new Padding(0, 0, 10, 0));
            back.Click += (s, e) => { _step--; Build(); };
            footer.Controls.Add(back, 1, 0);
            bool last = _step == Steps - 1;
            Button next = AccentButton(last ? L.Finish : L.Next);
            next.Anchor = AnchorStyles.Right;
            next.Click += (s, e) =>
            {
                if (last) Close();
                else { _step++; Build(); }
            };
            footer.Controls.Add(next, 2, 0);
            page.Controls.Add(footer);

            Controls.Add(page);
            AcceptButton = next; // Enter goes on
            ResumeLayout();
            (_initialFocus ?? next).Select();
        }

        private string StepTitle() => _step switch
        {
            0 => L.WelcomeTitle,
            1 => L.WelcomeHotkeyTitle,
            2 => L.WelcomeShortcutsTitle,
            _ => L.WelcomeTrayTitle,
        };

        private Label Paragraph(TableLayoutPanel body, string text, int bottom = 12)
        {
            Label label = Label(text, BodyFont, Theme.Text, _width);
            label.Margin = Scale(new Padding(0, 0, 0, bottom));
            body.Controls.Add(label);
            return label;
        }

        /// <summary>Step 1: what it does, and how the user types Greek.</summary>
        private void BuildWelcome(TableLayoutPanel body)
        {
            Paragraph(body, L.WelcomeWhat);
            Label question = Label(L.WelcomeHowType, StrongFont, Theme.Text, _width);
            question.Margin = Scale(new Padding(0, 4, 0, 0));
            body.Controls.Add(question);
            foreach ((Mode mode, string text, string detail, bool first) in new[]
            {
                (Mode.KeyboardFix, L.ModeKeyboardFixQuestion, L.WelcomeKeyboardFixDetail, true),
                (Mode.Greeklish, L.ModeGreeklishQuestion, L.WelcomeGreeklishDetail, false),
            })
            {
                RadioButton option = RadioButton(text, first);
                option.Checked = _mode == mode;
                if (option.Checked) _initialFocus = option; // the arrow keys pick the other one; Enter goes on
                option.CheckedChanged += (s, e) =>
                {
                    if (!option.Checked || _mode == mode) return;
                    _mode = mode;
                    _applyMode(mode);
                };
                body.Controls.Add(option);
                body.Controls.Add(Detail(detail, _width));
            }
        }

        /// <summary>Step 2: Shift+Space, another shortcut, or none.</summary>
        private void BuildHotkey(TableLayoutPanel body)
        {
            Paragraph(body, L.WelcomeHotkeyWhat);
            HotkeyPicker picker = new HotkeyPicker(this, SmallFont, _width);
            Picker = picker;

            RadioButton standard = RadioButton(L.HotkeyStandard(Hotkey.ToText(Hotkey.Default)), first: true);
            RadioButton other = RadioButton(L.HotkeyOther, first: false);
            RadioButton none = RadioButton(L.HotkeyNoneOption, first: false);
            Label noneDetail = Detail(L.HotkeyNoneDetail, _width);

            // Under "Another shortcut": the key cap and "Change".
            FlowLayoutPanel custom = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(LogicalToDeviceUnits(Toggle.TextOffset), LogicalToDeviceUnits(4), 0, 0) };
            Button change = SmallButton(L.HotkeyChange, picker.StartRecording);
            custom.Controls.Add(picker.Cap);
            custom.Controls.Add(change);
            picker.Note.Margin = new Padding(LogicalToDeviceUnits(Toggle.TextOffset), LogicalToDeviceUnits(4), 0, 0);

            bool loading = false;
            void ShowChoice()
            {
                loading = true;
                Keys current = Hotkey.Current;
                standard.Checked = current == Hotkey.Default;
                none.Checked = !Hotkey.IsSet;
                other.Checked = Hotkey.IsSet && current != Hotkey.Default;
                custom.Visible = other.Checked || picker.IsRecording;
                change.Visible = !picker.IsRecording;
                loading = false;
            }

            standard.CheckedChanged += (s, e) => { if (!loading && standard.Checked) picker.Set(Hotkey.Default); };
            none.CheckedChanged += (s, e) => { if (!loading && none.Checked) picker.Set(Keys.None); };
            // Choosing "Another shortcut" shows the key cap and Change…; it waits for keys only after a click (on the
            // option or on Change…). Arrowing past it with the keyboard must not start recording, or the arrow keys
            // themselves would be taken as the new shortcut and "No shortcut" could never be reached.
            other.CheckedChanged += (s, e) =>
            {
                if (loading || !other.Checked) return;
                custom.Visible = true;
                change.Visible = true;
            };
            other.MouseUp += (s, e) => { if (e.Button == MouseButtons.Left && other.Checked && !picker.IsRecording) picker.StartRecording(); };
            picker.Changed += () => { _hotkeyChanged(); ShowChoice(); };
            picker.RecordingChanged += () =>
            {
                if (picker.IsRecording) { custom.Visible = true; change.Visible = false; }
                else ShowChoice(); // Esc: back to the shortcut in use
            };

            body.Controls.Add(standard);
            body.Controls.Add(other);
            body.Controls.Add(custom);
            body.Controls.Add(picker.Note);
            body.Controls.Add(none);
            body.Controls.Add(noneDetail);
            ShowChoice();
        }

        /// <summary>Step 3: every shortcut, on or off, changed right here.</summary>
        private void BuildShortcuts(TableLayoutPanel body)
        {
            Paragraph(body, L.WelcomeShortcutsWhat, bottom: 14);
            ShortcutsGuide guide = new ShortcutsGuide(this, SmallFont, StrongFont, _width, _settingsChanged, _hotkeyChanged);
            Picker = guide.Picker;
            body.Controls.Add(guide.Panel);
        }

        /// <summary>Step 4: where it lives, and a few choices.</summary>
        private void BuildTray(TableLayoutPanel body)
        {
            Paragraph(body, L.WelcomeTrayWhat);
            TrayPicture picture = new TrayPicture(_icon) { Size = LogicalToDeviceUnits(new Size(300, 48)), Margin = Scale(new Padding(0, 0, 0, 12)) };
            body.Controls.Add(picture);
            foreach (string line in new[] { L.WelcomeTrayClick, L.WelcomeTrayRightClick, L.WelcomeTrayHidden })
            {
                Label label = Label("•  " + line, SmallFont, Theme.Text, _width);
                label.Margin = Scale(new Padding(0, 0, 0, 4));
                body.Controls.Add(label);
            }

            CheckBox startup = CheckBox(L.StartWithWindows, first: false);
            startup.Margin = Scale(new Padding(0, 14, 0, 0));
            startup.Checked = _isStartupEnabled();
            startup.CheckedChanged += (s, e) => _setStartup(startup.Checked);
            body.Controls.Add(startup);

            CheckBox sounds = CheckBox(L.Sounds, first: false);
            sounds.Checked = Settings.Sounds;
            sounds.CheckedChanged += (s, e) => Settings.Sounds = sounds.Checked;
            body.Controls.Add(sounds);

            CheckBox updates = CheckBox(L.AutoUpdate, first: false);
            updates.Checked = Settings.CheckForUpdates;
            updates.CheckedChanged += (s, e) => Settings.CheckForUpdates = updates.Checked;
            body.Controls.Add(updates);
            body.Controls.Add(Detail(L.AutoUpdateDetail, _width));

            if (_mode == Mode.Greeklish)
            {
                CheckBox questionMark = CheckBox(L.QuestionMark, first: false);
                questionMark.Checked = Settings.GreekQuestionMark;
                questionMark.CheckedChanged += (s, e) => { Settings.GreekQuestionMark = questionMark.Checked; _settingsChanged(); };
                body.Controls.Add(questionMark);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _logo.Dispose();
        }

        /// <summary>A little drawing of the corner of the taskbar: ^, the α (circled), the language and the clock.</summary>
        private sealed class TrayPicture : Control
        {
            private readonly Icon _icon;

            public TrayPicture(Icon icon)
            {
                _icon = icon;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.Clear(Theme.Surface);
                float u = Height / 48f;
                RectangleF bar = new RectangleF(0, 6 * u, Width - 1, 36 * u);
                using (GraphicsPath shape = Theme.RoundedRectangle(bar, 8 * u))
                using (SolidBrush fill = new SolidBrush(Theme.IsDark ? Color.FromArgb(28, 28, 28) : Color.FromArgb(236, 239, 244)))
                using (Pen edge = new Pen(Theme.Border))
                {
                    g.FillPath(fill, shape);
                    g.DrawPath(edge, shape);
                }

                using Font small = new Font("Segoe UI", 11f * u, GraphicsUnit.Pixel);
                using SolidBrush text = new SolidBrush(Theme.Text);
                using SolidBrush muted = new SolidBrush(Theme.MutedText);
                float middle = bar.Top + bar.Height / 2;
                StringFormat centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

                // ^  α  ΕΛ  10:00
                float x = Width - 300 * u;
                g.DrawString("^", small, muted, new RectangleF(x + 96 * u, bar.Top, 24 * u, bar.Height), centered);
                float iconSize = 20 * u;
                RectangleF alpha = new RectangleF(x + 132 * u, middle - iconSize / 2, iconSize, iconSize);
                using (Icon icon = new Icon(_icon, (int)Math.Ceiling(iconSize), (int)Math.Ceiling(iconSize)))
                using (Bitmap picture = icon.ToBitmap())
                    g.DrawImage(picture, alpha);
                using (Pen ring = new Pen(Theme.Accent, 2f * u))
                    g.DrawEllipse(ring, RectangleF.Inflate(alpha, 6 * u, 6 * u));
                g.DrawString("ΕΛ", small, text, new RectangleF(x + 172 * u, bar.Top, 32 * u, bar.Height), centered);
                g.DrawString("10:00", small, text, new RectangleF(x + 212 * u, bar.Top, 70 * u, bar.Height), centered);
            }
        }
    }
}
