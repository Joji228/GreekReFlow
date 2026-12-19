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
    /// The on/off shortcut and the buttons that change it: Change…, Remove, Reset to Shift+Space. While it waits for
    /// a new one, the next key press goes to it (the event tap hands it over and keeps it from the app in front).
    /// </summary>
    internal sealed class HotkeyPicker
    {
        public Border Cap { get; private set; } = null!;
        public WrapPanel Actions { get; } = new WrapPanel();
        public TextBlock Note { get; }
        public event Action? Changed;
        public bool IsRecording => Hotkey.Recording != null;

        public HotkeyPicker(double noteWidth)
        {
            Note = Kit.Detail("", noteWidth);
            Note.Foreground = Palette.Accent;
            Note.IsVisible = false;
            Show();
        }

        /// <summary>Shows the shortcut in use and the buttons that fit it.</summary>
        public void Show()
        {
            string text = Hotkey.IsSet ? Hotkey.ToText(Hotkey.KeyCode, Hotkey.Modifiers) : L.HotkeyNone;
            if (Cap == null) Cap = Kit.KeyCap(text);
            else ((TextBlock)Cap.Child!).Text = text;

            Actions.Children.Clear();
            Actions.Children.Add(Small(Hotkey.IsSet ? L.HotkeyChange : L.HotkeySet, StartRecording));
            if (Hotkey.IsSet) Actions.Children.Add(Small(L.HotkeyRemove, () => SetTo(-1, HotkeyModifiers.None)));
            if (Hotkey.KeyCode != Hotkey.StandardKey || Hotkey.Modifiers != Hotkey.StandardModifiers)
                Actions.Children.Add(Small(L.HotkeyReset(Hotkey.ToText(Hotkey.StandardKey, Hotkey.StandardModifiers)),
                    () => SetTo(Hotkey.StandardKey, Hotkey.StandardModifiers)));
        }

        private static Button Small(string text, Action onClick)
        {
            Button button = Kit.OutlineButton(text, onClick);
            button.FontSize = Kit.Small;
            button.Padding = new Thickness(10, 3);
            button.Margin = new Thickness(0, 0, 6, 6);
            return button;
        }

        public void StartRecording()
        {
            ((TextBlock)Cap.Child!).Text = "…";
            Note.Text = L.HotkeyHowTo;
            Note.Foreground = Palette.Accent;
            Note.IsVisible = true;
            Hotkey.Recording = (keyCode, modifiers) => Dispatcher.UIThread.Post(() => Recorded(keyCode, modifiers));
        }

        public void StopRecording()
        {
            Hotkey.Recording = null;
            Note.IsVisible = false;
            Show();
        }

        private void Recorded(int keyCode, HotkeyModifiers modifiers)
        {
            if (keyCode == MacKeys.Escape && modifiers == HotkeyModifiers.None)
            {
                StopRecording();
                return;
            }
            string? problem = Hotkey.Problem(keyCode, modifiers);
            if (problem != null)
            {
                // Keep waiting, and say why that one can't be used.
                ((TextBlock)Cap.Child!).Text = Hotkey.ToText(keyCode, modifiers);
                Note.Text = problem + " " + L.HotkeyHowTo;
                Note.Foreground = Brushes.IndianRed;
                return;
            }
            Hotkey.Recording = null;
            SetTo(keyCode, modifiers);
        }

        private void SetTo(int keyCode, HotkeyModifiers modifiers)
        {
            Hotkey.Set(keyCode, modifiers);
            Note.IsVisible = false;
            Show();
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Every shortcut in one table, in the settings window and the welcome guide: the keys, what they do, and the
    /// control that changes them, right there.
    /// </summary>
    internal sealed class ShortcutsGuide
    {
        public const string DoubleShiftKeys = "Shift × 2", UndoKeys = "Delete × 2";

        public Grid Panel { get; }
        public HotkeyPicker Picker { get; }

        public ShortcutsGuide(double width, Action settingsChanged, Action hotkeyChanged)
        {
            MacSettings s = MacApp.Settings;
            const double capColumn = 120, stateColumn = 110;
            double textWidth = width - capColumn - stateColumn;
            Panel = new Grid { ColumnDefinitions = new ColumnDefinitions($"{capColumn},{textWidth},{stateColumn}") };

            Picker = new HotkeyPicker(textWidth);
            Picker.Changed += hotkeyChanged;
            StackPanel onOff = Cell(L.ShortcutToggleTitle, L.ShortcutToggleDetail, textWidth);
            Picker.Actions.Margin = new Thickness(0, 6, 0, 0);
            onOff.Children.Add(Picker.Actions);
            onOff.Children.Add(Picker.Note);
            AddRow(Picker.Cap, onOff, null);

            bool keyboardFix = s.Mode == Mode.KeyboardFix;
            StackPanel swap = Cell(L.ShortcutSwapTitle, keyboardFix ? L.ShortcutSwapDetail : L.ShortcutSwapDetail + " " + L.ShortcutSwapOnlyKeyboardFix, textWidth);
            CheckBox doubleShift = Kit.Check(L.ShortcutOn, s.DoubleShift, on => { s.DoubleShift = on; settingsChanged(); });
            doubleShift.IsEnabled = keyboardFix;
            AddRow(Kit.KeyCap(DoubleShiftKeys), swap, doubleShift);

            StackPanel undo = Cell(L.ShortcutUndoTitle, L.ShortcutUndoDetail, textWidth);
            AddRow(Kit.KeyCap(UndoKeys), undo, Kit.Check(L.ShortcutOn, s.UndoWithBackspace, on => { s.UndoWithBackspace = on; settingsChanged(); }));
        }

        private void AddRow(Control cap, Control cell, Control? state)
        {
            int row = Panel.RowDefinitions.Count;
            Panel.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Thickness top = new Thickness(0, row == 0 ? 0 : 14, 8, 0);
            cap.Margin = top;
            cell.Margin = top;
            Grid.SetRow(cap, row);
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, 1);
            Panel.Children.Add(cap);
            Panel.Children.Add(cell);
            if (state == null) return;
            state.Margin = top;
            state.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetRow(state, row);
            Grid.SetColumn(state, 2);
            Panel.Children.Add(state);
        }

        private static StackPanel Cell(string title, string detail, double width) =>
            Kit.Column(2, Kit.StrongLabel(title, width), Kit.Detail(detail, width));
    }
}
