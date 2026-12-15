using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GreekFlow.Core.Layouts;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// The Windows side of the keyboard-language fix: which language a window's keyboard is on, the installed
    /// Greek layout's keys, turning a key press into a <see cref="LayoutKeyPress"/>, and switching the keyboard.
    /// </summary>
    internal static class LayoutKeyboard
    {
        private const int LANG_GREEK = 0x08;
        private const int LANG_ENGLISH = 0x09;
        private const uint WM_INPUTLANGCHANGEREQUEST = 0x0050;

        // The keys on the main block other than letters and digits, as the US layout labels them.
        private static readonly (char Code, Keys Key)[] Symbols =
        {
            (';', Keys.Oem1), ('=', Keys.Oemplus), (',', Keys.Oemcomma), ('-', Keys.OemMinus), ('.', Keys.OemPeriod),
            ('/', Keys.OemQuestion), ('`', Keys.Oemtilde), ('[', Keys.OemOpenBrackets), ('\\', Keys.OemPipe),
            (']', Keys.OemCloseBrackets), ('\'', Keys.OemQuotes),
        };

        private static readonly Dictionary<Keys, char> CodeOfKey = BuildCodes();

        /// <summary>The language of a keyboard layout: Greek, English, or null for any other.</summary>
        public static KeyboardLanguage? LanguageOf(IntPtr hkl) => (int)((long)hkl & 0x3FF) switch
        {
            LANG_GREEK => KeyboardLanguage.Greek,
            LANG_ENGLISH => KeyboardLanguage.English,
            _ => null,
        };

        /// <summary>The keyboard layout of the window the user is typing in.</summary>
        public static IntPtr ForegroundLayout(out uint threadId)
        {
            TypingWindow(out threadId);
            return GetKeyboardLayout(threadId);
        }

        /// <summary>
        /// The window keys go to, and its thread: the window in front, or, when its typing box runs in another
        /// program (new Teams, new Outlook and other apps built on WebView2), that box. The box keeps its own
        /// keyboard there, so the language is read from it and a switch is sent to it.
        /// </summary>
        public static IntPtr TypingWindow(out uint threadId)
        {
            IntPtr window = GetForegroundWindow();
            threadId = GetWindowThreadProcessId(window, out _);
            GUITHREADINFO info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
            if (threadId != 0 && GetGUIThreadInfo(threadId, ref info) && info.hwndFocus != IntPtr.Zero)
            {
                uint focusThread = GetWindowThreadProcessId(info.hwndFocus, out _);
                if (focusThread != 0 && focusThread != threadId)
                {
                    threadId = focusThread;
                    return info.hwndFocus;
                }
            }
            return window;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GUITHREADINFO
        {
            public int cbSize, flags;
            public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
            public int caretLeft, caretTop, caretRight, caretBottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

        /// <summary>The first installed layout of that language (as in the language bar), or zero if there is none.</summary>
        public static IntPtr InstalledLayout(KeyboardLanguage language)
        {
            int count = GetKeyboardLayoutList(0, null);
            if (count <= 0) return IntPtr.Zero;
            IntPtr[] layouts = new IntPtr[count];
            count = GetKeyboardLayoutList(count, layouts);
            for (int i = 0; i < count; i++)
                if (LanguageOf(layouts[i]) == language) return layouts[i];
            return IntPtr.Zero;
        }

        /// <summary>
        /// What the Greek layout types on each key, asked from Windows itself, so the 220 and 319 variants and
        /// any custom layout are typed exactly as on screen. The standard Greek layout if none is installed.
        /// </summary>
        public static GreekKeyboard ReadGreekLayout(IntPtr hkl)
        {
            if (hkl == IntPtr.Zero) return GreekKeyboard.Standard;
            try
            {
                List<(PhysicalKey, string, bool)> keys = new List<(PhysicalKey, string, bool)>();
                byte[] state = new byte[256];
                char[] buffer = new char[8];
                foreach ((Keys key, char code) in CodeOfKey)
                {
                    foreach (bool shift in new[] { false, true })
                    {
                        Array.Clear(state);
                        if (shift) state[(int)Keys.ShiftKey] = state[(int)Keys.LShiftKey] = 0x80;
                        uint scan = MapVirtualKeyEx((uint)key, 0, hkl);
                        // Flag 4: leave the keyboard state alone (no accent left waiting in this thread).
                        int result = ToUnicodeEx((uint)key, scan, state, buffer, buffer.Length, 4, hkl);
                        if (result == 0) continue;
                        bool dead = result < 0;
                        string text = new string(buffer, 0, dead ? 1 : result);
                        if (text.Length == 0 || char.IsControl(text[0])) continue;
                        keys.Add((new PhysicalKey(code, shift), text, dead));
                    }
                }
                // Too few keys means Windows didn't answer as expected: fall back rather than mistype.
                return keys.Count >= 60 ? new GreekKeyboard(keys) : GreekKeyboard.Standard;
            }
            catch
            {
                return GreekKeyboard.Standard;
            }
        }

        /// <summary>Asks the window to switch its keyboard, as clicking the language bar would.</summary>
        public static void Switch(IntPtr window, IntPtr hkl)
        {
            if (window != IntPtr.Zero && hkl != IntPtr.Zero) PostMessage(window, WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, hkl);
        }

        /// <summary>A key press as the fixer needs it.</summary>
        public static LayoutKeyPress ToPress(Keys key, bool shift, bool shortcutModifier, KeyboardLanguage language)
        {
            if (key is Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or Keys.Capital
                    or Keys.ControlKey or Keys.LControlKey or Keys.RControlKey
                    or Keys.Menu or Keys.LMenu or Keys.RMenu or Keys.LWin or Keys.RWin)
                return new LayoutKeyPress(LayoutKeyType.Modifier, language);

            if (CodeOfKey.TryGetValue(key, out char code))
            {
                // Caps Lock works on letters only, as Shift does.
                bool shifted = key is >= Keys.A and <= Keys.Z ? shift ^ Control.IsKeyLocked(Keys.CapsLock) : shift;
                return new LayoutKeyPress(LayoutKeyType.Key, language, new PhysicalKey(code, shifted), shortcutModifier);
            }

            LayoutKeyType type = key switch
            {
                Keys.Space => LayoutKeyType.Space,
                Keys.Enter => LayoutKeyType.Enter,
                Keys.Tab => LayoutKeyType.Tab,
                Keys.Back => LayoutKeyType.Backspace,
                _ => LayoutKeyType.Other,
            };
            return new LayoutKeyPress(type, language, default, shortcutModifier);
        }

        private static Dictionary<Keys, char> BuildCodes()
        {
            Dictionary<Keys, char> codes = new Dictionary<Keys, char>();
            for (Keys key = Keys.A; key <= Keys.Z; key++) codes[key] = char.ToLowerInvariant((char)key);
            for (Keys key = Keys.D0; key <= Keys.D9; key++) codes[key] = (char)key;
            foreach ((char code, Keys key) in Symbols) codes[key] = code;
            return codes;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

        [DllImport("user32.dll")]
        private static extern int GetKeyboardLayoutList(int nBuff, [Out] IntPtr[]? lpList);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKeyEx(uint uCode, uint uMapType, IntPtr dwhkl);

        // Unicode: Windows writes cchBuff two-byte characters. Without it the buffer would be passed as
        // one-byte characters, half the size, and Windows would write past its end.
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode, byte[] lpKeyState,
            [Out] char[] pwszBuff, int cchBuff, uint wFlags, IntPtr dwhkl);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    }
}
