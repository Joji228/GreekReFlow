using GreekFlow.Core;
using GreekFlow.Core.Layouts;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac
{
    /// <summary>
    /// macOS key codes (kVK_… in Carbon's Events.h). They name the key's place on the keyboard, not what it types,
    /// so they map straight onto the engine's <see cref="PhysicalKey"/> (the key as a US keyboard labels it).
    /// </summary>
    internal static class MacKeys
    {
        public const ushort Return = 36, Tab = 48, Space = 49, Delete = 51, Escape = 53, KeypadEnter = 76;
        public const ushort RightCommand = 54, Command = 55, Shift = 56, CapsLock = 57, Option = 58, Control = 59;
        public const ushort RightShift = 60, RightOption = 61, RightControl = 62, Function = 63;

        /// <summary>Key code → US label ('a'…'z', '0'…'9', ; ' , . / [ ] \ - = `).</summary>
        public static readonly IReadOnlyDictionary<ushort, char> CodeOfKey = new Dictionary<ushort, char>
        {
            [0] = 'a', [1] = 's', [2] = 'd', [3] = 'f', [4] = 'h', [5] = 'g', [6] = 'z', [7] = 'x', [8] = 'c', [9] = 'v',
            [11] = 'b', [12] = 'q', [13] = 'w', [14] = 'e', [15] = 'r', [16] = 'y', [17] = 't',
            [18] = '1', [19] = '2', [20] = '3', [21] = '4', [22] = '6', [23] = '5', [24] = '=', [25] = '9', [26] = '7',
            [27] = '-', [28] = '8', [29] = '0', [30] = ']', [31] = 'o', [32] = 'u', [33] = '[', [34] = 'i', [35] = 'p',
            [37] = 'l', [38] = 'j', [39] = '\'', [40] = 'k', [41] = ';', [42] = '\\', [43] = ',', [44] = '/', [45] = 'n',
            [46] = 'm', [47] = '.', [50] = '`',
        };

        public static bool IsModifier(ushort keyCode) => keyCode is >= RightCommand and <= Function;

        /// <summary>A key press as the keyboard-language fixer needs it.</summary>
        public static LayoutKeyPress ToLayoutPress(ushort keyCode, bool shift, bool capsLock, bool shortcutModifier, KeyboardLanguage language)
        {
            if (IsModifier(keyCode)) return new LayoutKeyPress(LayoutKeyType.Modifier, language);

            if (CodeOfKey.TryGetValue(keyCode, out char code))
            {
                // Caps Lock works on letters only, as Shift does.
                bool shifted = code is >= 'a' and <= 'z' ? shift ^ capsLock : shift;
                return new LayoutKeyPress(LayoutKeyType.Key, language, new PhysicalKey(code, shifted), shortcutModifier);
            }

            LayoutKeyType type = keyCode switch
            {
                Space => LayoutKeyType.Space,
                Return or KeypadEnter => LayoutKeyType.Enter,
                Tab => LayoutKeyType.Tab,
                Delete => LayoutKeyType.Backspace,
                _ => LayoutKeyType.Other,
            };
            return new LayoutKeyPress(type, language, default, shortcutModifier);
        }

        /// <summary>A key press as the Greeklish processor needs it (the keyboard is on English).</summary>
        public static KeyPress ToGreeklishPress(ushort keyCode, bool shift, bool capsLock, bool shortcutModifier)
        {
            if (IsModifier(keyCode)) return new KeyPress(KeyType.Modifier);

            if (CodeOfKey.TryGetValue(keyCode, out char code))
            {
                if (code is >= 'a' and <= 'z')
                    return new KeyPress(KeyType.WordChar, shift ^ capsLock ? char.ToUpperInvariant(code) : code, shortcutModifier);
                if (code is >= '0' and <= '9' && !shift)
                    return new KeyPress(KeyType.WordChar, code, shortcutModifier);

                char? punctuation = (code, shift) switch
                {
                    ('.', false) => '.',
                    ('.', true) => '>',
                    (',', false) => ',',
                    (',', true) => '<',
                    (';', false) => ';',
                    (';', true) => ':',
                    ('/', false) => '/',
                    ('/', true) => '?',
                    ('1', true) => '!',
                    _ => null,
                };
                if (punctuation != null) return new KeyPress(KeyType.Punctuation, punctuation.Value, shortcutModifier);

                // Other keys that end a word: ) ( " ' - = [ ] \ `. Replayed after the conversion; only the
                // apostrophe matters to the converter (σ', μ').
                return new KeyPress(KeyType.WordEnd, code == '\'' && !shift ? '\'' : '\0', shortcutModifier);
            }

            return keyCode switch
            {
                Tab => new KeyPress(KeyType.WordEnd, '\0', shortcutModifier),
                Delete => new KeyPress(KeyType.Backspace, '\0', shortcutModifier),
                Space => new KeyPress(KeyType.Space, ' ', shortcutModifier),
                Return or KeypadEnter => new KeyPress(KeyType.Enter, '\0', shortcutModifier),
                _ => new KeyPress(KeyType.Other, '\0', shortcutModifier),
            };
        }
    }
}
