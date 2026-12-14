using System;
using System.Drawing;
using System.Windows.Forms;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// The on/off shortcut, shown as a key cap, with buttons "Change…" (or "Set a shortcut…" when there is none),
    /// "Remove" and "Reset to Shift+Space". "Change"
    /// waits for the next shortcut pressed in the window (the window passes keys on through <see cref="HandleKey"/>).
    /// Every change applies and is saved at once.
    /// </summary>
    internal sealed class HotkeyPicker
    {
        private readonly ThemedForm _form;
        private readonly Button _change, _none, _reset;

        /// <summary>The key cap: the shortcut, or "none".</summary>
        public Label Cap { get; }
        /// <summary>The buttons, in one row.</summary>
        public Control Actions { get; }
        /// <summary>A line under them while waiting for a shortcut, or why one can't be used.</summary>
        public Label Note { get; }

        /// <summary>The shortcut changed (to another one or to none).</summary>
        public event Action? Changed;
        /// <summary>The user started or stopped choosing.</summary>
        public event Action? RecordingChanged;

        public bool IsRecording { get; private set; }

        public HotkeyPicker(ThemedForm form, Font linkFont, int noteWidth)
        {
            _form = form;
            Cap = form.KeyCap("");
            _change = form.SmallButton(L.HotkeyChange, StartRecording);
            _none = form.SmallButton(L.HotkeyRemove, () => Set(Keys.None));
            _reset = form.SmallButton(L.HotkeyReset(Hotkey.ToText(Hotkey.Default)), () => Set(Hotkey.Default));
            foreach (Button button in new[] { _change, _none, _reset }) button.Margin = form.Scale(new Padding(0, 0, 6, 6));
            FlowLayoutPanel row = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = Padding.Empty, Anchor = AnchorStyles.Left };
            row.Controls.AddRange(new Control[] { _change, _none, _reset });
            Actions = row;
            Note = form.Label("", linkFont, Theme.Accent, noteWidth);
            Note.Margin = form.Scale(new Padding(0, 4, 0, 0));
            Note.Visible = false;
            Show();
        }

        /// <summary>"Change": the next shortcut pressed in this window becomes the on/off shortcut.</summary>
        public void StartRecording()
        {
            IsRecording = true;
            Hotkey.IsRecording = true; // the keyboard hook lets keys through to this window meanwhile
            Cap.Text = L.HotkeyPress;
            Note.Text = L.HotkeyHowTo;
            Note.Visible = true;
            _change.Visible = _none.Visible = _reset.Visible = false;
            _form.ActiveControl = null; // so Space or Enter doesn't also click whatever had the focus
            RecordingChanged?.Invoke();
        }

        public void StopRecording()
        {
            if (!IsRecording) return;
            IsRecording = false;
            Hotkey.IsRecording = false;
            Show();
            RecordingChanged?.Invoke();
        }

        /// <summary>A key pressed while recording. Always handled.</summary>
        public bool HandleKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key is Keys.ShiftKey or Keys.ControlKey or Keys.Menu or Keys.LWin or Keys.RWin) return true; // wait for the key itself
            if (keyData == Keys.Escape)
            {
                StopRecording();
                return true;
            }
            string? problem = Hotkey.Problem(keyData);
            if (problem != null) Note.Text = $"{Hotkey.ToText(keyData)}: {problem} {L.HotkeyEscCancels}";
            else Set(keyData);
            return true;
        }

        public void Set(Keys hotkey)
        {
            bool wasRecording = IsRecording;
            IsRecording = false;
            Hotkey.IsRecording = false;
            Hotkey.Set(hotkey);
            Show();
            Changed?.Invoke();
            if (wasRecording) RecordingChanged?.Invoke();
        }

        /// <summary>Shows the shortcut in use and the buttons that make sense for it.</summary>
        public void Show()
        {
            if (IsRecording) return;
            Cap.Text = Hotkey.IsSet ? Hotkey.ToText(Hotkey.Current) : L.HotkeyNone;
            Note.Visible = false;
            _change.Visible = true;
            _change.Text = Hotkey.IsSet ? L.HotkeyChange : L.HotkeySet;
            _none.Visible = Hotkey.IsSet;
            _reset.Visible = Hotkey.Current != Hotkey.Default;
        }
    }
}
