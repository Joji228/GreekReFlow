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
        /// <summary>The keys, as on the key caps here and in How to use. The same in both languages.</summary>
        public const string DoubleShiftKeys = "Shift × 2", UndoKeys = "Backspace × 2";

        private readonly CheckBox _doubleShift, _undo;
        private readonly Label _doubleShiftDetail;
        private bool _loading;

        public TableLayoutPanel Panel { get; }
        public HotkeyPicker Picker { get; }

        /// <param name="width">The width it may take.</param>
        /// <param name="settingsChanged">Double Shift or Backspace × 2 was turned on or off.</param>
        /// <param name="hotkeyChanged">The on/off shortcut changed.</param>
        public ShortcutsGuide(ThemedForm form, Font small, Font strong, int width, Action settingsChanged, Action hotkeyChanged)
        {
            // Key cap | what it does | at the right, what changes it: the buttons, or an on/off tick. In a narrow
            // window (the welcome guide) the shortcut's buttons go under its text instead, which keeps its room.
            bool narrow = width < form.LogicalToDeviceUnits(640);
            int capColumn = form.LogicalToDeviceUnits(116), stateColumn = form.LogicalToDeviceUnits(narrow ? 104 : 196);
            int textWidth = width - capColumn - stateColumn;
            Panel = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Margin = Padding.Empty, Anchor = AnchorStyles.Top | AnchorStyles.Left };
            Panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, capColumn));
            Panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, textWidth));
            Panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, stateColumn));

            // On/off: the key cap is the picker's, so it shows the shortcut in use (or "none"), with the buttons that
            // change or remove it. Whether GreekReFlow itself is on is shown apart (the settings window's top bar),
            // so the ticks in this table only ever mean "this shortcut works".
            Picker = new HotkeyPicker(form, small, textWidth);
            Picker.Changed += hotkeyChanged;
            TableLayoutPanel onOff = Cell(form, L.ShortcutToggleTitle, L.ShortcutToggleDetail, small, strong, textWidth, out _);
            if (narrow)
            {
                Picker.Actions.Margin = form.Scale(new Padding(0, 6, 0, 0));
                onOff.Controls.Add(Picker.Actions);
                onOff.Controls.Add(Picker.Note);
                AddRow(form, Picker.Cap, onOff, null, first: true);
            }
            else
            {
                onOff.Controls.Add(Picker.Note);
                Picker.Actions.MaximumSize = new Size(stateColumn, 0); // "Reset to Shift+Space" goes under the others
                AddRow(form, Picker.Cap, onOff, Picker.Actions, first: true);
            }

            TableLayoutPanel swap = Cell(form, L.ShortcutSwapTitle, L.ShortcutSwapDetail, small, strong, textWidth, out _doubleShiftDetail);
            _doubleShift = StateBox(form, L.ShortcutSwapTitle);
            _doubleShift.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                Settings.DoubleShift = _doubleShift.Checked;
                settingsChanged();
            };
            AddRow(form, form.KeyCap(DoubleShiftKeys), swap, _doubleShift, first: false);

            TableLayoutPanel undo = Cell(form, L.ShortcutUndoTitle, L.ShortcutUndoDetail, small, strong, textWidth, out _);
            _undo = StateBox(form, L.ShortcutUndoTitle);
            _undo.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                Settings.UndoWithBackspace = _undo.Checked;
                settingsChanged();
            };
            AddRow(form, form.KeyCap(UndoKeys), undo, _undo, first: false);

            Refresh();
        }

        /// <summary>Shows the current values (they may have been changed elsewhere meanwhile).</summary>
        public void Refresh()
        {
            _loading = true;
            try
            {
                Picker.Show();
                _doubleShift.Checked = Settings.DoubleShift;
                _undo.Checked = Settings.UndoWithBackspace;
                // Double Shift only does something when fixing the keyboard language.
                bool keyboardFix = Settings.Mode == Mode.KeyboardFix;
                _doubleShift.Enabled = keyboardFix;
                _doubleShiftDetail.Text = keyboardFix ? L.ShortcutSwapDetail : L.ShortcutSwapDetail + " " + L.ShortcutSwapOnlyKeyboardFix;
            }
            finally
            {
                _loading = false;
            }
        }


        private void AddRow(ThemedForm form, Label cap, Control cell, Control? state, bool first)
        {
            int top = first ? 0 : 14;
            cap.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            cap.Margin = form.Scale(new Padding(0, top + 2, 8, 0));
            cell.Margin = form.Scale(new Padding(0, top, 8, 0));
            int row = Panel.RowCount++;
            Panel.Controls.Add(cap, 0, row);
            Panel.Controls.Add(cell, 1, row);
            if (state == null) return;
            state.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            state.Margin = form.Scale(new Padding(0, top + (state is CheckBox ? 8 : 0), 0, 0));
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

        /// <summary>A tick with a fixed label, "On": ticked, the shortcut works. Screen readers hear which one it is.</summary>
        private static CheckBox StateBox(ThemedForm form, string shortcut)
        {
            CheckBox box = form.CheckBox(L.ShortcutOn, first: true);
            box.AccessibleName = $"{shortcut}: {L.ShortcutOn}";
            return box;
        }
    }
}
