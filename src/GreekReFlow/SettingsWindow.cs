using System;
using System.Drawing;
using System.Windows.Forms;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// Every setting in one small window, in groups, opened by clicking the tray icon. Each change applies at
    /// once (there is no Save). Made when opened and freed when closed, so it costs nothing the rest of the time.
    /// Two columns under the shortcuts, so it stays short enough for a 1366×768 screen or a 1080p one at 125%.
    /// </summary>
    internal sealed class SettingsWindow : ThemedForm
    {
        private readonly TrayManager _tray;
        private readonly Bitmap _logo;
        private readonly int _column; // width of each column's text

        private readonly CheckBox _switchKeyboard, _questionMark, _startup, _sounds, _autoUpdate;
        private readonly RadioButton _keyboardFix, _greeklish;
        private readonly Control _switchKeyboardDetail, _questionMarkDetail, _columns;
        private readonly Label _modeHeading;
        private readonly ShortcutsGuide _shortcuts;
        private readonly Button _update;
        private bool _loading; // filling in the values, not the user clicking

        public SettingsWindow(TrayManager tray)
        {
            _tray = tray;
            Text = L.SettingsTitle;
            Icon = tray.AppIcon;
            MinimizeBox = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape && Picker?.IsRecording != true) Close(); };
            // Something may have been changed from the tray menu meanwhile.
            Activated += (s, e) => RefreshValues();

            _column = LogicalToDeviceUnits(340);
            int full = _column * 2 + LogicalToDeviceUnits(32);
            TableLayoutPanel page = new TableLayoutPanel
            {
                AutoSize = true,
                ColumnCount = 1,
                Padding = Scale(new Padding(24, 20, 24, 18)),
                BackColor = Theme.Surface,
            };

            // Logo, name and version; on the right, the language and "Update to …" when a new version is out.
            TableLayoutPanel header = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, Dock = DockStyle.Fill, Margin = Padding.Empty };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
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
            header.Controls.Add(Label("GreekReFlow", TitleFont, Theme.Text, _column), 1, 0);
            header.Controls.Add(Label(L.VersionLine(HelpContent.Version), SmallFont, Theme.MutedText, _column), 1, 1);
            _update = AccentButton("");
            _update.Visible = false;
            _update.Anchor = AnchorStyles.Right;
            _update.Margin = Scale(new Padding(0, 0, 12, 0));
            _update.Click += (s, e) => _tray.ShowUpdateDialog();
            header.Controls.Add(_update, 2, 0);
            header.SetRowSpan(_update, 2);
            Control language = LanguageSwitch(Rebuild);
            header.Controls.Add(language, 3, 0);
            header.SetRowSpan(language, 2);
            page.Controls.Add(header);

            page.Controls.Add(Line(top: 12, bottom: 10));

            // The shortcuts, across the whole width.
            TableLayoutPanel shortcuts = Column();
            Heading(shortcuts, L.ShortcutsHeading, first: true, full);
            // The on/off row also shows whether GreekReFlow is on, and turns it on or off.
            _shortcuts = new ShortcutsGuide(this, SmallFont, StrongFont, full, _tray.RaiseSettingsChanged, () => _tray.UpdateStatus(_tray.IsOn),
                () => _tray.IsOn, _tray.RequestToggle);
            _shortcuts.Panel.Margin = Scale(new Padding(0, 8, 0, 0));
            shortcuts.Controls.Add(_shortcuts.Panel);
            Picker = _shortcuts.Picker;
            page.Controls.Add(shortcuts);
            page.Controls.Add(Line(top: 12, bottom: 10));

            // Left: what it does and how it types. Right: general and the lists.
            TableLayoutPanel left = Column(), right = Column();
            left.Margin = Scale(new Padding(0, 0, 32, 0));

            _modeHeading = Heading(left, L.ModeHeading, first: true, _column);
            _keyboardFix = AddRadio(left, L.ModeKeyboardFix, L.ModeKeyboardFixDetail, first: true);
            _greeklish = AddRadio(left, L.ModeGreeklish, L.ModeGreeklishDetail, first: false);
            _keyboardFix.CheckedChanged += (s, e) => { if (!_loading && _keyboardFix.Checked) ChangeMode(Mode.KeyboardFix); };
            _greeklish.CheckedChanged += (s, e) => { if (!_loading && _greeklish.Checked) ChangeMode(Mode.Greeklish); };

            // Each of these goes with one mode, so it sits right under the modes.
            _switchKeyboard = AddCheck(left, L.SwitchKeyboard, L.SwitchKeyboardDetail, out _switchKeyboardDetail, first: false);
            _switchKeyboard.Margin = Scale(new Padding(0, 14, 0, 0));
            _switchKeyboard.CheckedChanged += (s, e) => { if (!_loading) { Settings.SwitchKeyboard = _switchKeyboard.Checked; _tray.RaiseSettingsChanged(); } };
            _questionMark = AddCheck(left, L.QuestionMark, L.QuestionMarkDetail, out _questionMarkDetail, first: false);
            _questionMark.Margin = Scale(new Padding(0, 14, 0, 0));
            _questionMark.CheckedChanged += (s, e) => { if (!_loading) { Settings.GreekQuestionMark = _questionMark.Checked; _tray.RaiseSettingsChanged(); } };

            Heading(right, L.GeneralHeading, first: true, _column);
            _startup = AddCheck(right, L.StartWithWindows, null, out _, first: true);
            _startup.CheckedChanged += (s, e) => { if (!_loading) _tray.SetStartup(_startup.Checked); };
            _sounds = AddCheck(right, L.Sounds, null, out _, first: false);
            _sounds.CheckedChanged += (s, e) => { if (!_loading) Settings.Sounds = _sounds.Checked; };
            _autoUpdate = AddCheck(right, L.AutoUpdate, L.AutoUpdateDetail, out _, first: false);
            _autoUpdate.CheckedChanged += (s, e) => { if (!_loading) Settings.CheckForUpdates = _autoUpdate.Checked; };
            // The answer comes up in front of this window, which stays open.
            right.Controls.Add(Links(Scale(new Padding(24, 2, 0, 0)), (L.CheckNow, _tray.CheckForUpdates)));

            // Light, Dark or like Windows: in a panel of their own, so they don't group with the mode options.
            Heading(left, L.LookHeading, first: false, _column);
            FlowLayoutPanel looks = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Scale(new Padding(0, 2, 0, 0)) };
            Appearance current = Settings.Appearance;
            foreach ((Appearance appearance, string text) in new[] { (Appearance.Light, L.LookLight), (Appearance.Dark, L.LookDark), (Appearance.LikeWindows, L.LookWindows) })
            {
                RadioButton option = RadioButton(text, first: true);
                option.Checked = appearance == current;
                option.Margin = Scale(new Padding(0, 0, 14, 0));
                option.CheckedChanged += (s, e) => { if (option.Checked && !_loading) ChangeAppearance(appearance); };
                looks.Controls.Add(option);
            }
            looks.Margin = Scale(new Padding(0, 8, 0, 0));
            left.Controls.Add(looks);

            Heading(right, L.ListsHeading, first: false, _column);
            Control lists = Links(Scale(new Padding(0, 6, 0, 0)),
                (L.KeptWordsLink, _tray.OpenKeptWords),
                (L.ExcludedAppsLink, _tray.OpenExcludedApps));
            lists.MaximumSize = new Size(_column, 0);
            right.Controls.Add(lists);

            TableLayoutPanel columns = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
            columns.Controls.Add(left, 0, 0);
            columns.Controls.Add(right, 1, 0);
            _columns = columns;
            page.Controls.Add(columns);
            page.Controls.Add(Line(top: 12, bottom: 8));

            // The welcome guide, How to use and About on the left, Close on the right.
            TableLayoutPanel footer = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill, Margin = Scale(new Padding(0, 4, 0, 0)) };
            footer.Margin = Padding.Empty;
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Control help = Links(Padding.Empty, (L.WelcomeGuideLink, _tray.ShowWelcome), (L.HowToUse, _tray.ShowHelp), (L.About, _tray.ShowAbout));
            help.Anchor = AnchorStyles.Left;
            footer.Controls.Add(help, 0, 0);
            Button close = AccentButton(L.Close);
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
                Mode mode = Settings.Mode;
                _keyboardFix.Checked = mode == Mode.KeyboardFix;
                _greeklish.Checked = mode == Mode.Greeklish;
                // Each of these only does something in one mode.
                _switchKeyboard.Visible = _switchKeyboardDetail.Visible = mode == Mode.KeyboardFix;
                _questionMark.Visible = _questionMarkDetail.Visible = mode == Mode.Greeklish;
                _switchKeyboard.Checked = Settings.SwitchKeyboard;
                _questionMark.Checked = Settings.GreekQuestionMark;
                _startup.Checked = TrayManager.IsStartupEnabled();
                _sounds.Checked = Settings.Sounds;
                _autoUpdate.Checked = Settings.CheckForUpdates;
                Version? update = _tray.AvailableUpdate;
                _update.Visible = update != null;
                if (update != null) _update.Text = L.UpdateTo(update.ToString());
                if (Picker?.IsRecording != true) _shortcuts.Refresh();
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>New colors or a new language: open the window again in its place, built in them.</summary>
        private void Rebuild()
        {
            Theme.Refresh();
            _tray.LanguageChanged();
            BeginInvoke(() =>
            {
                Point at = Location;
                Close();
                _tray.ShowSettingsWindow(at);
            });
        }

        private void ChangeAppearance(Appearance appearance)
        {
            Settings.Appearance = appearance;
            Rebuild();
        }

        /// <summary>Loading the other mode's word lists takes a moment: grey the settings out and say so meanwhile.</summary>
        private void ChangeMode(Mode mode)
        {
            _columns.Enabled = false;
            _modeHeading.Text = L.ModeHeading + "  ·  " + L.Loading;
            Update(); // paint that now: the loading below keeps this window busy
            try
            {
                _tray.RequestMode(mode);
            }
            finally
            {
                _modeHeading.Text = L.ModeHeading;
                _columns.Enabled = true;
                RefreshValues();
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _logo.Dispose();
        }

        /// <param name="detail">A line of explanation under it, or null.</param>
        private CheckBox AddCheck(TableLayoutPanel column, string text, string? detail, out Control detailLabel, bool first)
        {
            CheckBox box = CheckBox(text, first);
            column.Controls.Add(box);
            Label label = Detail(detail ?? "", _column);
            label.Visible = detail != null;
            column.Controls.Add(label);
            detailLabel = label;
            return box;
        }

        private RadioButton AddRadio(TableLayoutPanel column, string text, string detail, bool first)
        {
            RadioButton radio = RadioButton(text, first);
            column.Controls.Add(radio);
            column.Controls.Add(Detail(detail, _column));
            return radio;
        }
    }
}
