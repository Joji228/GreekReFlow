using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// The shortcut that turns GreekReFlow on or off: Shift+Space unless the user picked another in the settings
    /// window, or none (<see cref="Keys.None"/>: then only the tray icon turns it on or off). Kept as a
    /// <see cref="Keys"/> value: the key plus the Shift, Ctrl and Alt flags.
    /// </summary>
    internal static class Hotkey
    {
        public const Keys Default = Keys.Shift | Keys.Space;

        /// <summary>The shortcut in use; read by the keyboard hook on every key, so kept in memory.</summary>
        public static Keys Current { get; private set; } = Load();

        /// <summary>Whether there is a shortcut at all.</summary>
        public static bool IsSet => Current != Keys.None;

        /// <summary>The settings window is waiting for a new shortcut: let every key through to it.</summary>
        public static volatile bool IsRecording;

        public static void Set(Keys hotkey)
        {
            Current = hotkey;
            Settings.ToggleHotkey = hotkey;
        }

        private static Keys Load()
        {
            Keys saved = Settings.ToggleHotkey;
            return saved == Keys.None || Problem(saved) == null ? saved : Default;
        }

        /// <summary>Whether a key press, with the modifiers held, is the shortcut.</summary>
        public static bool Matches(Keys key, bool shift, bool ctrl, bool alt, bool win)
        {
            Keys hotkey = Current;
            return hotkey != Keys.None && key == (hotkey & Keys.KeyCode) && !win
                && shift == ((hotkey & Keys.Shift) != 0)
                && ctrl == ((hotkey & Keys.Control) != 0)
                && alt == ((hotkey & Keys.Alt) != 0);
        }

        /// <summary>Why a shortcut can't be used, or null if it can.</summary>
        public static string? Problem(Keys hotkey)
        {
            Keys key = hotkey & Keys.KeyCode;
            Keys modifiers = hotkey & Keys.Modifiers;
            if (key is Keys.None or Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or Keys.ControlKey or Keys.LControlKey
                    or Keys.RControlKey or Keys.Menu or Keys.LMenu or Keys.RMenu or Keys.LWin or Keys.RWin)
                return L.HotkeyProblemModifierOnly;
            bool special = key is >= Keys.F1 and <= Keys.F24 or Keys.Pause or Keys.Scroll;
            if (modifiers == Keys.None && !special)
                return L.HotkeyProblemNoModifier;
            if (modifiers == Keys.Shift && !special && key != Keys.Space)
                return L.HotkeyProblemShiftTyping;
            // It would stop working everywhere else.
            if (hotkey is (Keys.Alt | Keys.F4) or (Keys.Alt | Keys.Tab) or (Keys.Control | Keys.Alt | Keys.Delete)
                || (modifiers == Keys.Control && key is Keys.A or Keys.C or Keys.V or Keys.X or Keys.Z or Keys.Y or Keys.S))
                return L.HotkeyProblemTaken;
            return null;
        }

        /// <summary>"Ctrl+Alt+G"; with <paramref name="spaced"/>, "Ctrl + Alt + G" as in the help window. "None" for none.</summary>
        public static string ToText(Keys hotkey, bool spaced = false)
        {
            if (hotkey == Keys.None) return L.HotkeyNone;
            string plus = spaced ? " + " : "+";
            StringBuilder text = new StringBuilder();
            if ((hotkey & Keys.Control) != 0) text.Append("Ctrl").Append(plus);
            if ((hotkey & Keys.Alt) != 0) text.Append("Alt").Append(plus);
            if ((hotkey & Keys.Shift) != 0) text.Append("Shift").Append(plus);
            return text.Append(KeyName(hotkey & Keys.KeyCode)).ToString();
        }

        private static string KeyName(Keys key) => key switch
        {
            >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0))).ToString(),
            >= Keys.NumPad0 and <= Keys.NumPad9 => "Num " + (key - Keys.NumPad0),
            Keys.Scroll => "Scroll Lock",
            Keys.Next => "Page Down",
            Keys.Prior => "Page Up",
            Keys.Return => "Enter",
            Keys.Back => "Backspace",
            Keys.Escape => "Esc",
            Keys.Capital => "Caps Lock",
            Keys.Oemtilde => "`",
            Keys.Multiply => "Num *",
            Keys.Add => "Num +",
            Keys.Subtract => "Num -",
            Keys.Divide => "Num /",
            Keys.Decimal => "Num .",
            // ; , . / and the like: the character that key types on the current keyboard.
            _ when key >= Keys.Oem1 && MapVirtualKey((uint)key, 2 /* MAPVK_VK_TO_CHAR */) is uint c and > 32 and < 0x10000 => ((char)c).ToString(),
            _ => key.ToString(),
        };

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint code, uint mapType);
    }
}
