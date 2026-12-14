using System;
using System.Drawing;
using System.Windows.Forms;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// Every shortcut and gesture in one table, in the settings window and in the welcome window: the keys, what
    /// they do, whether they're on, and the control that changes them, right there.
    /// </summary>
    internal sealed class ShortcutsGuide
    {
        private readonly CheckBox _doubleShift, _undo;
        private readonly CheckBox? _on;
        private readonly Func<bool>? _isOn;
        private readonly Label _doubleShiftDetail;
        private bool _loading;

        public TableLayoutPanel Panel { get; }
        public HotkeyPicker Picker { get; }

        /// <param name="width">The width it may take.</param>
        /// <param name="settingsChanged">Double Shift or Backspace × 2 was turned on or off.</param>
        /// <param name="hotkeyChanged">The on/off shortcut changed.</param>
        /// <param name="isOn">Whether GreekReFlow is on, to show it in the on/off row; null to leave that out (before it runs).</param>
        /// <param name="toggle">Turns GreekReFlow on or off, from that row.</param>
        public ShortcutsGuide(ThemedForm form, Font small, Font strong, int width, Action settingsChanged, Action hotkeyChanged,
            Func<bool>? isOn = null, Action? toggle = null)
        {
            _isOn = isOn;
            // Key cap | what it does | on or off, at the right.
            int capColumn = form.LogicalToDeviceUnits(116), stateColumn = form.LogicalToDeviceUnits(104);
            int textWidth = width - capColumn - stateColumn;
            Panel = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Margin = Padding.Empty, Anchor = AnchorStyles.Top | AnchorStyles.Left };
            Panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, capColumn));
            Panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, textWidth));
            Panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, stateColumn));

            // On/off: the key cap is the picker's, so it shows the shortcut in use (or "none").
            Picker = new HotkeyPicker(form, small, textWidth);
            Picker.Changed += hotkeyChanged;
            TableLayoutPanel onOff = Cell(form, L.ShortcutToggleTitle, L.ShortcutToggleDetail, small, strong, textWidth, out _);
            onOff.Controls.Add(Picker.Actions);
            onOff.Controls.Add(Picker.Note);
            if (isOn != null && toggle != null)
            {
                _on = StateBox(form);
                _on.CheckedChanged += (s, e) =>
                {
                    ShowState(_on);
                    if (!_loading) toggle();
                };
            }
            AddRow(form, Picker.Cap, onOff, _on, first: true);

            TableLayoutPanel swap = Cell(form, L.ShortcutSwapTitle, L.ShortcutSwapDetail, small, strong, textWidth, out _doubleShiftDetail);
            _doubleShift = StateBox(form);
            _doubleShift.CheckedChanged += (s, e) =>
            {
                ShowState(_doubleShift);
                if (_loading) return;
                Settings.DoubleShift = _doubleShift.Checked;
                settingsChanged();
            };
            AddRow(form, form.KeyCap("Shift, Shift"), swap, _doubleShift, first: false);

            TableLayoutPanel undo = Cell(form, L.ShortcutUndoTitle, L.ShortcutUndoDetail, small, strong, textWidth, out _);
            _undo = StateBox(form);
            _undo.CheckedChanged += (s, e) =>
            {
                ShowState(_undo);
                if (_loading) return;
                Settings.UndoWithBackspace = _undo.Checked;
                settingsChanged();
            };
            AddRow(form, form.KeyCap("Backspace × 2"), undo, _undo, first: false);

            Refresh();
        }

        /// <summary>Shows the current values (they may have been changed elsewhere meanwhile).</summary>
        public void Refresh()
        {
            _loading = true;
            try
            {
                Picker.Show();
                if (_on != null && _isOn != null)
                {
                    _on.Checked = _isOn();
                    ShowState(_on);
                }
                _doubleShift.Checked = Settings.DoubleShift;
                _undo.Checked = Settings.UndoWithBackspace;
                // Double Shift only does something when fixing the keyboard language.
                bool keyboardFix = Settings.Mode == Mode.KeyboardFix;
                _doubleShift.Enabled = keyboardFix;
                _doubleShiftDetail.Text = keyboardFix ? L.ShortcutSwapDetail : L.ShortcutSwapDetail + " " + L.ShortcutSwapOnlyKeyboardFix;
                ShowState(_doubleShift);
                ShowState(_undo);
            }
            finally
            {
                _loading = false;
            }
        }

        private static void ShowState(CheckBox box) => box.Text = box.Checked ? L.StateOn : L.StateOff;

        private void AddRow(ThemedForm form, Label cap, Control cell, Control? state, bool first)
        {
            int top = first ? 0 : 12;
            cap.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            cap.Margin = form.Scale(new Padding(0, top + 2, 8, 0));
            cell.Margin = form.Scale(new Padding(0, top, 8, 0));
            int row = Panel.RowCount++;
            Panel.Controls.Add(cap, 0, row);
            Panel.Controls.Add(cell, 1, row);
            if (state == null) return;
            state.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            state.Margin = form.Scale(new Padding(0, top + 8, 0, 0));
            Panel.Controls.Add(state, 2, row);
        }

        /// <summary>A title, a line of explanation under it, and room for the control that changes it.</summary>
        private static TableLayoutPanel Cell(ThemedForm form, string title, string detail, Font small, Font strong, int width, out Label detailLabel)
        {
            TableLayoutPanel cell = ThemedForm.Column();
            cell.Controls.Add(form.Label(title, strong, Theme.Text, width));
            detailLabel = form.Label(detail, small, Theme.MutedText, width);
            cell.Controls.Add(detailLabel);
            return cell;
        }

        private static CheckBox StateBox(ThemedForm form) => form.CheckBox(L.StateOff, first: true);
    }
}
