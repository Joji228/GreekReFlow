using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac.Ui
{
    /// <summary>
    /// The welcome guide, shown the first time GreekReFlow starts and from the menu later: what it does and how you
    /// type Greek, the Accessibility permission (the Mac's own step), the on/off shortcut, all the shortcuts, and where
    /// to find it afterwards. Short steps with Back and Next; each choice applies at once.
    /// </summary>
    internal sealed class WelcomeWindow : AppWindow
    {
        private const int Steps = 5;
        private const double Width_ = 520;
        private int _step;
        private HotkeyPicker? _picker;
        private readonly DispatcherTimer _permissionTimer;
        private bool? _trusted;
        private (bool, bool)? _seen;

        public WelcomeWindow(int step = 0)
        {
            _step = Math.Clamp(step, 0, Steps - 1);
            // Back after the restart that follows the permissions: go on to the next step.
            if (_step == 1 && MacApp.HasPermission) _step = 2;
            // While the permission step shows, watch for the permission, so the step says when it's granted.
            _permissionTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _permissionTimer.Tick += (_, _) =>
            {
                bool trusted = MacApp.IsTrusted && MacApp.CanListen;
                (bool, bool) state = (MacApp.IsTrusted, MacApp.CanListen);
                if (trusted != _trusted) Rebuild();
                // Each time a switch is turned on in System Settings, come back in front of it,
                // so the guide isn't lost behind the Settings window.
                if (_seen is { } seen && seen != state && (state.Item1 && !seen.Item1 || state.Item2 && !seen.Item2)) ShowInFront();
                _seen = state;
            };
            Closing += (_, _) =>
            {
                _picker?.StopRecording();
                _permissionTimer.Stop();
            };
        }

        protected override Control Build()
        {
            Title = L.WelcomeWindowTitle;
            _picker?.StopRecording();
            _picker = null;
            if (_step == 1) _permissionTimer.Start(); else _permissionTimer.Stop();

            StackPanel page = Kit.Column(10);
            page.Margin = new Thickness(24, 20);
            page.Width = Width_;

            DockPanel header = new DockPanel();
            Control language = Kit.LanguageSwitch(UiController.LanguageChanged);
            language.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(language, Dock.Right);
            header.Children.Add(language);
            header.Children.Add(Kit.Row(12, Kit.Logo(44), Kit.Column(0,
                Kit.Label(StepTitle(), Kit.Title, Palette.Text, FontWeight.SemiBold),
                Kit.Detail(L.StepOf(_step + 1, Steps)))));
            page.Children.Add(header);

            StackPanel body = Kit.Column(8);
            body.Margin = new Thickness(0, 8, 0, 8);
            body.MinHeight = 260;
            switch (_step)
            {
                case 0: WhatAndMode(body); break;
                case 1: Permission(body); break;
                case 2: Shortcut(body); break;
                case 3: AllShortcuts(body); break;
                default: MenuBar(body); break;
            }
            page.Children.Add(body);

            StackPanel buttons = Kit.Row(8);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            if (_step > 0) buttons.Children.Add(Kit.OutlineButton(L.Back, () => Go(_step - 1)));
            bool last = _step == Steps - 1;
            buttons.Children.Add(Kit.AccentButton(last ? L.Finish : L.Next, () => { if (last) Close(); else Go(_step + 1); }));
            page.Children.Add(buttons);
            return page;
        }

        private void Go(int step)
        {
            _step = step;
            if (!MacApp.Settings.FirstRunDone)
            {
                MacApp.Settings.WelcomeStep = step;
                MacApp.Settings.Save();
            }
            Rebuild();
        }

        private string StepTitle() => _step switch
        {
            0 => L.WelcomeTitle,
            1 => L.WelcomePermissionTitle,
            2 => L.WelcomeHotkeyTitle,
            3 => L.WelcomeShortcutsTitle,
            _ => L.WelcomeTrayTitle,
        };

        /// <summary>Step 1: what it does, and how the user types Greek.</summary>
        private void WhatAndMode(StackPanel body)
        {
            body.Children.Add(Kit.Label(L.WelcomeWhat, Kit.Body, Palette.Text, FontWeight.Normal, Width_));
            TextBlock question = Kit.StrongLabel(L.WelcomeHowType);
            question.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(question);
            bool keyboardFix = MacApp.Settings.Mode == Mode.KeyboardFix;
            body.Children.Add(Kit.Radio("welcome-mode", L.ModeKeyboardFixQuestion, keyboardFix, () => UiController.ChangeMode(Mode.KeyboardFix)));
            body.Children.Add(Indent(Kit.Detail(L.WelcomeKeyboardFixDetail, Width_ - 30)));
            body.Children.Add(Kit.Radio("welcome-mode", L.ModeGreeklishQuestion, !keyboardFix, () => UiController.ChangeMode(Mode.Greeklish)));
            body.Children.Add(Indent(Kit.Detail(L.WelcomeGreeklishDetail, Width_ - 30)));
        }

        /// <summary>Step 2 (the Mac's own): the Accessibility permission, which says when it has been granted.</summary>
        private void Permission(StackPanel body)
        {
            _trusted = MacApp.IsTrusted && MacApp.CanListen;
            body.Children.Add(Kit.Label(L.WelcomePermissionWhat, Kit.Body, Palette.Text, FontWeight.Normal, Width_));
            body.Children.Add(Kit.Label(L.WelcomePermissionHow, Kit.Body, Palette.Text, FontWeight.Normal, Width_));
            Button open = Kit.AccentButton(L.OpenSettings, MacApp.AskForPermission);
            open.Margin = new Thickness(0, 6, 0, 0);
            if (_trusted != true) body.Children.Add(open);
            TextBlock state = _trusted == true
                ? Kit.Label(MacApp.HasPermission ? L.WelcomePermissionGranted : L.WelcomePermissionRestarting, Kit.Body, Palette.Accent, FontWeight.SemiBold, Width_)
                : Kit.Label(MacApp.NeedsInputMonitoring ? L.WelcomePermissionWaitingInput : L.WelcomePermissionWaiting, Kit.Body, Palette.MutedText, FontWeight.Normal, Width_);
            state.Margin = new Thickness(0, 6, 0, 0);
            body.Children.Add(state);
            if (MacApp.Settings.Mode == Mode.KeyboardFix && !MacApp.HasGreekKeyboard)
                body.Children.Add(Kit.Label(L.WelcomeNoGreekKeyboard, Kit.Body, Brushes.Orange, FontWeight.Normal, Width_));
        }

        /// <summary>Step 3: Shift+Space, another shortcut, or none.</summary>
        private void Shortcut(StackPanel body)
        {
            body.Children.Add(Kit.Label(L.WelcomeHotkeyWhat, Kit.Body, Palette.Text, FontWeight.Normal, Width_));
            bool standard = Hotkey.KeyCode == Hotkey.StandardKey && Hotkey.Modifiers == Hotkey.StandardModifiers;
            bool none = !Hotkey.IsSet;
            HotkeyPicker picker = _picker = new HotkeyPicker(Width_ - 30);
            picker.Changed += UiController.SettingsChanged;

            body.Children.Add(Kit.Radio("welcome-hotkey", L.HotkeyStandard(Hotkey.ToText(Hotkey.StandardKey, Hotkey.StandardModifiers)), standard, () =>
            {
                Hotkey.Set(Hotkey.StandardKey, Hotkey.StandardModifiers);
                UiController.SettingsChanged();
            }));
            body.Children.Add(Kit.Radio("welcome-hotkey", L.HotkeyOther, !standard && !none, () =>
            {
                if (Hotkey.IsSet && !(Hotkey.KeyCode == Hotkey.StandardKey && Hotkey.Modifiers == Hotkey.StandardModifiers)) return;
                picker.StartRecording();
            }));
            if (!standard && !none) body.Children.Add(Indent(Kit.Row(10, picker.Cap, Kit.OutlineButton(L.HotkeyChange, picker.StartRecording))));
            body.Children.Add(Indent(picker.Note));
            body.Children.Add(Kit.Radio("welcome-hotkey", L.HotkeyNoneOption, none, () =>
            {
                Hotkey.Set(-1, HotkeyModifiers.None);
                UiController.SettingsChanged();
            }));
            body.Children.Add(Indent(Kit.Detail(L.HotkeyNoneDetail, Width_ - 30)));
        }

        /// <summary>Step 4: every shortcut, on or off, changed right here.</summary>
        private void AllShortcuts(StackPanel body)
        {
            body.Children.Add(Kit.Label(L.WelcomeShortcutsWhat, Kit.Body, Palette.Text, FontWeight.Normal, Width_));
            ShortcutsGuide guide = new ShortcutsGuide(Width_, UiController.SettingsChanged, UiController.SettingsChanged);
            _picker = guide.Picker;
            guide.Panel.Margin = new Thickness(0, 8, 0, 0);
            body.Children.Add(guide.Panel);
        }

        /// <summary>Step 5: where it lives, and a few choices.</summary>
        private void MenuBar(StackPanel body)
        {
            MacSettings s = MacApp.Settings;
            body.Children.Add(Kit.Label(L.WelcomeTrayWhat, Kit.Body, Palette.Text, FontWeight.Normal, Width_));
            body.Children.Add(MenuBarPicture());
            foreach (string line in new[] { L.WelcomeTrayClick, L.WelcomeTrayHidden })
                body.Children.Add(Kit.Label("•  " + line, Kit.Body, Palette.Text, FontWeight.Normal, Width_));
            body.Children.Add(new Border { Height = 6 });
            body.Children.Add(Kit.Check(L.StartAtLogin, LoginItem.IsEnabled, v => { LoginItem.Set(v); UiController.SettingsChanged(); }));
            body.Children.Add(Kit.Check(L.Sounds, s.Sounds, v => { s.Sounds = v; UiController.SettingsChanged(); }));
            body.Children.Add(Kit.Check(L.AutoUpdate, s.CheckForUpdates, v => { s.CheckForUpdates = v; UiController.SettingsChanged(); }));
            body.Children.Add(Indent(Kit.Detail(L.AutoUpdateDetail)));
            if (s.Mode == Mode.Greeklish)
                body.Children.Add(Kit.Check(L.QuestionMark, s.GreekQuestionMark, v => { s.GreekQuestionMark = v; UiController.SettingsChanged(); }));
        }

        /// <summary>A little drawing of the right end of the menu bar: the α (circled), the input menu, the clock.</summary>
        private static Control MenuBarPicture()
        {
            StackPanel bar = Kit.Row(18);
            bar.HorizontalAlignment = HorizontalAlignment.Right;
            bar.Children.Add(new Border
            {
                BorderBrush = Palette.Accent,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(8, 0),
                Child = new TextBlock { Text = "α", FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Palette.Text },
            });
            foreach (string item in new[] { "ΕΛ", "🔋", "Κυρ 10:00" })
                bar.Children.Add(new TextBlock { Text = item, FontSize = 13, Foreground = Palette.Text, VerticalAlignment = VerticalAlignment.Center });
            return new Border
            {
                Background = Palette.Background,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14, 6),
                Margin = new Thickness(0, 6),
                Child = bar,
            };
        }

        private static Control Indent(Control control)
        {
            control.Margin = new Thickness(28, 0, 0, 4);
            return control;
        }
    }
}
