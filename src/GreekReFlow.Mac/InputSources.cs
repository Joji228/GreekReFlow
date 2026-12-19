using GreekFlow.Core.Layouts;
using static GreekFlow.Mac.Native;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac
{
    /// <summary>
    /// The macOS side of the keyboard-language fix: which language the keyboard is on, what the Greek layout types on
    /// each key, and switching between the Greek and English keyboards (as the menu bar's input menu would).
    /// Call from the main thread only: Text Input Sources are not thread-safe.
    /// </summary>
    internal static unsafe class InputSources
    {
        private static readonly IntPtr PropLanguages = Global(Carbon, "kTISPropertyInputSourceLanguages");
        private static readonly IntPtr PropCategory = Global(Carbon, "kTISPropertyInputSourceCategory");
        private static readonly IntPtr PropSelectCapable = Global(Carbon, "kTISPropertyInputSourceIsSelectCapable");
        private static readonly IntPtr PropLayoutData = Global(Carbon, "kTISPropertyUnicodeKeyLayoutData");
        private static readonly IntPtr PropId = Global(Carbon, "kTISPropertyInputSourceID");
        private static readonly IntPtr CategoryKeyboard = Global(Carbon, "kTISCategoryKeyboardInputSource");

        /// <summary>The language of an input source: Greek, English, or null for any other.</summary>
        public static KeyboardLanguage? LanguageOf(IntPtr source)
        {
            IntPtr languages = TISGetInputSourceProperty(source, PropLanguages);
            if (languages == IntPtr.Zero || CFArrayGetCount(languages) == 0) return null;
            // The first language is the layout's own ("el" for Greek; "en" for U.S., ABC, British…).
            return ToStringOrNull(CFArrayGetValueAtIndex(languages, 0)) switch
            {
                "el" => KeyboardLanguage.Greek,
                "en" => KeyboardLanguage.English,
                _ => null,
            };
        }

        public static string IdOf(IntPtr source) => ToStringOrNull(TISGetInputSourceProperty(source, PropId)) ?? "";

        /// <summary>The language of the keyboard in use now, and its id.</summary>
        public static KeyboardLanguage? Current(out string id)
        {
            IntPtr source = TISCopyCurrentKeyboardInputSource();
            if (source == IntPtr.Zero)
            {
                id = "";
                return null;
            }
            try
            {
                id = IdOf(source);
                return LanguageOf(source);
            }
            finally
            {
                CFRelease(source);
            }
        }

        /// <summary>
        /// Switches to a keyboard of that language: the one with <paramref name="preferredId"/> if it is still enabled
        /// (the one the user last used), otherwise the first one in the input menu. False if there is none.
        /// </summary>
        public static bool Switch(KeyboardLanguage language, string? preferredId)
        {
            IntPtr source = FindKeyboard(language, preferredId);
            if (source == IntPtr.Zero) return false;
            try
            {
                return TISSelectInputSource(source) == 0;
            }
            finally
            {
                CFRelease(source);
            }
        }

        /// <summary>An enabled keyboard of that language: <paramref name="preferredId"/> if enabled, else the first; zero if there is none. The caller releases it.</summary>
        private static IntPtr FindKeyboard(KeyboardLanguage language, string? preferredId)
        {
            IntPtr list = TISCreateInputSourceList(IntPtr.Zero, 0);
            if (list == IntPtr.Zero) return IntPtr.Zero;
            try
            {
                IntPtr chosen = IntPtr.Zero;
                nint count = CFArrayGetCount(list);
                for (nint i = 0; i < count; i++)
                {
                    IntPtr source = CFArrayGetValueAtIndex(list, i);
                    if (!IsSelectableKeyboard(source) || LanguageOf(source) != language) continue;
                    if (chosen == IntPtr.Zero || IdOf(source) == preferredId) chosen = source;
                }
                return chosen == IntPtr.Zero ? IntPtr.Zero : CFRetain(chosen);
            }
            finally
            {
                CFRelease(list);
            }
        }

        private static bool IsSelectableKeyboard(IntPtr source)
        {
            IntPtr category = TISGetInputSourceProperty(source, PropCategory);
            if (ToStringOrNull(category) != ToStringOrNull(CategoryKeyboard)) return false;
            IntPtr selectable = TISGetInputSourceProperty(source, PropSelectCapable);
            return selectable != IntPtr.Zero && CFGetTypeID(selectable) == CFBooleanGetTypeID() && CFBooleanGetValue(selectable) != 0;
        }

        /// <summary>
        /// What the Greek keyboard types on each key, asked from macOS itself (UCKeyTranslate), so any Greek layout
        /// is typed exactly as on screen. The standard Greek layout if none is enabled or macOS doesn't answer.
        /// </summary>
        public static GreekKeyboard ReadGreekLayout(string? preferredId, out string id)
        {
            id = "";
            IntPtr source = FindKeyboard(KeyboardLanguage.Greek, preferredId);
            if (source == IntPtr.Zero) return GreekKeyboard.Standard;
            try
            {
                id = IdOf(source);
                IntPtr data = TISGetInputSourceProperty(source, PropLayoutData);
                if (data == IntPtr.Zero) return GreekKeyboard.Standard;
                byte* layout = CFDataGetBytePtr(data);
                uint keyboardType = LMGetKbdType();
                const uint shiftKeyState = 0x0200 >> 8; // shiftKey from Events.h, as UCKeyTranslate wants it

                List<(PhysicalKey, string, bool)> keys = new List<(PhysicalKey, string, bool)>();
                char* buffer = stackalloc char[8];
                foreach ((ushort keyCode, char code) in MacKeys.CodeOfKey)
                {
                    foreach (bool shift in new[] { false, true })
                    {
                        uint deadState = 0;
                        nuint length = 0;
                        uint modifiers = shift ? shiftKeyState : 0;
                        if (UCKeyTranslate(layout, keyCode, 0, modifiers, keyboardType, 0, &deadState, 8, &length, buffer) != 0) continue;
                        bool dead = length == 0 && deadState != 0;
                        if (dead)
                        {
                            // An accent key: Space after it gives the accent on its own (΄), which says which accent it is.
                            uint state = deadState;
                            if (UCKeyTranslate(layout, MacKeys.Space, 0, 0, keyboardType, 0, &state, 8, &length, buffer) != 0 || length == 0) continue;
                        }
                        if (length == 0) continue;
                        string text = new string(buffer, 0, dead ? 1 : (int)length);
                        if (text.Length == 0 || char.IsControl(text[0])) continue;
                        keys.Add((new PhysicalKey(code, shift), text, dead));
                    }
                }
                // Too few keys means macOS didn't answer as expected: fall back rather than mistype.
                return keys.Count >= 60 ? new GreekKeyboard(keys) : GreekKeyboard.Standard;
            }
            catch
            {
                return GreekKeyboard.Standard;
            }
            finally
            {
                CFRelease(source);
            }
        }
    }
}
