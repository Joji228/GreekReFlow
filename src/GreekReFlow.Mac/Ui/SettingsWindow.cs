using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac.Ui
{
    /// <summary>
    /// Every setting in one window, in groups, as on Windows. Each change applies at once (there is no Save). Built
    /// again whenever something changes, here or from the menu, so it always shows what is in use.
    /// </summary>
    internal sealed class SettingsWindow : AppWindow
    {
        private ShortcutsGuide? _shortcuts;

        public SettingsWindow()
        {
            Closing += (_, _) => _shortcuts?.Picker.StopRecording();
        }

        protected override Control Build()
        {
            Title = L.SettingsTitle;
            MacSettings s = MacApp.Settings;
            const double column = 340, full = 760;

            StackPanel page = Kit.Column(0);
            page.Margin = new Thickness(24, 20, 24, 18);
            page.Width = full;

            // Logo, name and version; on the right "Update to …" when a new version is out, and the language.
            DockPanel header = new DockPanel();
            StackPanel right = Kit.Row(12);
            right.VerticalAlignment = VerticalAlignment.Center;
            if (UiController.AvailableUpdate is { } update)
                right.Children.Add(Kit.AccentButton(L.UpdateTo(update.Version.ToString()), UiController.ShowUpdateDialog));
            right.Children.Add(Kit.LanguageSwitch(UiController.LanguageChanged));
            DockPanel.SetDock(right, Dock.Right);
            header.Children.Add(right);
            header.Children.Add(Kit.Row(12, Kit.Logo(40), Kit.Column(0,
                Kit.Label("GreekReFlow", Kit.Title, Palette.Text, FontWeight.SemiBold),
                Kit.Detail(L.VersionLine(HelpContent.Version)))));
            page.Children.Add(header);

            // On or paused (or waiting for permission): the first thing to see, with the one button that changes it.
            string? hotkey = Hotkey.CurrentText;
            bool permission = MacApp.HasPermission;
            bool on = MacApp.Enabled;
            DockPanel status = new DockPanel();
            Button toggle = !permission
                ? Kit.AccentButton(L.OpenSettings, MacApp.AskForPermission)
                : on ? Kit.OutlineButton(L.Pause, MacApp.Toggle) : Kit.AccentButton(L.TurnOn, MacApp.Toggle);
            toggle.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(toggle, Dock.Right);
            status.Children.Add(toggle);
            status.Children.Add(Kit.Row(12,
                Kit.Dot(!permission ? Brushes.Orange : on ? Palette.Accent : Palette.Off),
                Kit.Column(1,
                    Kit.StrongLabel(!permission ? L.StatusNoPermission : on ? L.StatusOn : L.StatusOff),
                    Kit.Detail(!permission ? L.StatusNoPermissionDetail : on ? L.StatusOnDetail(hotkey) : L.StatusOffDetail(hotkey), full - 260))));
            Border statusBox = Kit.Box(status);
            statusBox.Margin = new Thickness(0, 16, 0, 0);
            page.Children.Add(statusBox);

            // What it does.
            page.Children.Add(Kit.Heading(L.ModeHeading));
            bool keyboardFix = s.Mode == Mode.KeyboardFix;
            Grid modes = new Grid { ColumnDefinitions = new ColumnDefinitions($"{column + 20},*") };
            StackPanel left = Kit.Column(4,
                Kit.Radio("mode", L.ModeKeyboardFix, keyboardFix, () => UiController.ChangeMode(Mode.KeyboardFix)),
                Indent(Kit.Detail(L.ModeKeyboardFixDetail, column)),
                Kit.Radio("mode", L.ModeGreeklish, !keyboardFix, () => UiController.ChangeMode(Mode.Greeklish)),
                Indent(Kit.Detail(L.ModeGreeklishDetail, column)));
            modes.Children.Add(left);
            StackPanel option = keyboardFix
                ? Kit.Column(2, Kit.Check(L.SwitchKeyboard, s.SwitchKeyboard, v => Change(() => s.SwitchKeyboard = v)), Indent(Kit.Detail(L.SwitchKeyboardDetail, column)))
                : Kit.Column(2, Kit.Check(L.QuestionMark, s.GreekQuestionMark, v => Change(() => s.GreekQuestionMark = v)), Indent(Kit.Detail(L.QuestionMarkDetail, column)));
            Grid.SetColumn(option, 1);
            modes.Children.Add(option);
            page.Children.Add(modes);

            // Shortcuts.
            page.Children.Add(Kit.Heading(L.ShortcutsHeading));
            _shortcuts = new ShortcutsGuide(full, () => Change(() => { }), UiController.SettingsChanged);
            page.Children.Add(_shortcuts.Panel);

            // Two columns: general and look on the left; lists and links on the right.
            Grid columns = new Grid { ColumnDefinitions = new ColumnDefinitions($"{column + 20},*") };
            StackPanel general = Kit.Column(6, Kit.Heading(L.GeneralHeading),
                Kit.Check(L.StartAtLogin, LoginItem.IsEnabled, v => { LoginItem.Set(v); UiController.SettingsChanged(); }),
                Kit.Check(L.Sounds, s.Sounds, v => Change(() => s.Sounds = v)),
                Kit.Check(L.AutoUpdate, s.CheckForUpdates, v => Change(() => s.CheckForUpdates = v)),
                Indent(Kit.Row(10, Kit.Detail(L.AutoUpdateDetail), Kit.Link(L.CheckNow, UiController.CheckForUpdatesNow))),
                Kit.Heading(L.LookHeading),
                Kit.Row(16,
                    Kit.Radio("look", L.LookLight, s.Appearance == Appearance.Light, () => SetLook(Appearance.Light)),
                    Kit.Radio("look", L.LookDark, s.Appearance == Appearance.Dark, () => SetLook(Appearance.Dark)),
                    Kit.Radio("look", L.LookSystem, s.Appearance == Appearance.LikeMacOS, () => SetLook(Appearance.LikeMacOS))));
            columns.Children.Add(general);
            StackPanel lists = Kit.Column(4, Kit.Heading(L.ListsHeading),
                Kit.Detail(L.ListsNote),
                Kit.Row(16, Kit.Link(L.KeptWordsLink, MacApp.OpenKeptWords), Kit.Link(L.ExcludedAppsLink, UiController.OpenExcludedApps)),
                new Border { Height = 18 },
                Kit.Row(16,
                    Kit.Link(L.WelcomeGuideLink, () => UiController.ShowWelcome()),
                    Kit.Link(L.HowToUse, UiController.ShowHelp),
                    Kit.Link(L.About, UiController.ShowAbout)),
                Kit.Link(L.UninstallLink, UiController.Uninstall));
            Grid.SetColumn(lists, 1);
            columns.Children.Add(lists);
            page.Children.Add(columns);
            return page;
        }

        private static Control Indent(Control control)
        {
            control.Margin = new Thickness(28, 0, 0, 4);
            return control;
        }

        private static void Change(Action change)
        {
            change();
            UiController.SettingsChanged();
        }

        private static void SetLook(Appearance look)
        {
            if (MacApp.Settings.Appearance == look) return;
            Change(() => MacApp.Settings.Appearance = look);
        }
    }
}
