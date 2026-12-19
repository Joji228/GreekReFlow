using System.Text;
using static GreekFlow.Mac.Native;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac
{
    [Flags]
    public enum HotkeyModifiers { None = 0, Shift = 1, Control = 2, Option = 4, Command = 8 }

    /// <summary>
    /// The shortcut that turns GreekReFlow on or off: Shift+Space unless the user picked another, or none (then only
    /// the α turns it on or off). A macOS key code and the modifiers held with it.
    /// </summary>
    internal static class Hotkey
    {
        public const int StandardKey = MacKeys.Space;
        public const HotkeyModifiers StandardModifiers = HotkeyModifiers.Shift;

        public static int KeyCode => MacApp.Settings.HotkeyKeyCode;
        public static HotkeyModifiers Modifiers => (HotkeyModifiers)MacApp.Settings.HotkeyModifiers;
        public static bool IsSet => KeyCode >= 0;

        /// <summary>The settings window or welcome guide is waiting for a new shortcut: the next key press goes to it.</summary>
        public static Action<int, HotkeyModifiers>? Recording;

        public static void Set(int keyCode, HotkeyModifiers modifiers)
        {
            MacApp.Settings.HotkeyKeyCode = keyCode;
            MacApp.Settings.HotkeyModifiers = (int)modifiers;
            MacApp.Settings.Save();
        }

        public static HotkeyModifiers FromFlags(ulong flags) =>
            ((flags & kCGEventFlagMaskShift) != 0 ? HotkeyModifiers.Shift : 0)
            | ((flags & kCGEventFlagMaskControl) != 0 ? HotkeyModifiers.Control : 0)
            | ((flags & kCGEventFlagMaskAlternate) != 0 ? HotkeyModifiers.Option : 0)
            | ((flags & kCGEventFlagMaskCommand) != 0 ? HotkeyModifiers.Command : 0);

        public static bool Matches(int keyCode, ulong flags) => IsSet && keyCode == KeyCode && FromFlags(flags) == Modifiers;

        private static bool IsFunctionKey(int keyCode) => FunctionKeys.ContainsKey(keyCode);

        /// <summary>Why a shortcut can't be used, or null if it can.</summary>
        public static string? Problem(int keyCode, HotkeyModifiers modifiers)
        {
            bool special = IsFunctionKey(keyCode);
            if (modifiers == HotkeyModifiers.None && !special) return L.HotkeyProblemNoModifier;
            if (modifiers == HotkeyModifiers.Shift && !special && keyCode != MacKeys.Space) return L.HotkeyProblemShiftTyping;
            if ((modifiers & ~HotkeyModifiers.Shift) == HotkeyModifiers.Option && !special && keyCode != MacKeys.Space) return L.HotkeyProblemOption;
            // It would stop working everywhere else: Cmd+Tab, Cmd+Space (Spotlight), Ctrl+Space (switch keyboard), Cmd+C…
            if (modifiers == HotkeyModifiers.Command && (keyCode is MacKeys.Tab or MacKeys.Space
                    || (MacKeys.CodeOfKey.TryGetValue((ushort)keyCode, out char c) && "acvxzsqwhmnpt`".Contains(c))))
                return L.HotkeyProblemTaken;
            if (modifiers is HotkeyModifiers.Control or (HotkeyModifiers.Control | HotkeyModifiers.Option) && keyCode == MacKeys.Space)
                return L.HotkeyProblemTaken;
            return null;
        }

        public static string? CurrentText => IsSet ? ToText(KeyCode, Modifiers) : null;

        /// <summary>"Control+Option+G", "Shift+Space". <see cref="L.HotkeyNone"/> for none.</summary>
        public static string ToText(int keyCode, HotkeyModifiers modifiers, bool spaced = false)
        {
            if (keyCode < 0) return L.HotkeyNone;
            string plus = spaced ? " + " : "+";
            StringBuilder text = new StringBuilder();
            if ((modifiers & HotkeyModifiers.Control) != 0) text.Append("Control").Append(plus);
            if ((modifiers & HotkeyModifiers.Option) != 0) text.Append("Option").Append(plus);
            if ((modifiers & HotkeyModifiers.Shift) != 0) text.Append("Shift").Append(plus);
            if ((modifiers & HotkeyModifiers.Command) != 0) text.Append("Command").Append(plus);
            return text.Append(KeyName(keyCode)).ToString();
        }

        private static readonly Dictionary<int, string> FunctionKeys = new Dictionary<int, string>
        {
            [122] = "F1", [120] = "F2", [99] = "F3", [118] = "F4", [96] = "F5", [97] = "F6", [98] = "F7", [100] = "F8",
            [101] = "F9", [109] = "F10", [103] = "F11", [111] = "F12", [105] = "F13", [107] = "F14", [113] = "F15",
            [106] = "F16", [64] = "F17", [79] = "F18", [80] = "F19", [90] = "F20",
        };

        private static string KeyName(int keyCode)
        {
            if (FunctionKeys.TryGetValue(keyCode, out string? f)) return f;
            return keyCode switch
            {
                MacKeys.Space => "Space",
                MacKeys.Return => "Return",
                MacKeys.Tab => "Tab",
                MacKeys.Delete => "Delete",
                MacKeys.Escape => "Esc",
                MacKeys.KeypadEnter => "Enter",
                123 => "←", 124 => "→", 125 => "↓", 126 => "↑",
                115 => "Home", 119 => "End", 116 => "Page Up", 121 => "Page Down", 117 => "⌦",
                _ when MacKeys.CodeOfKey.TryGetValue((ushort)keyCode, out char c) => char.ToUpperInvariant(c).ToString(),
                _ => $"#{keyCode}",
            };
        }
    }
}
