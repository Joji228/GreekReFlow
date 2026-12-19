using static GreekFlow.Mac.Native;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac
{
    /// <summary>Types into the app in front: Delete, text, Return, or a key as the keyboard types it.</summary>
    internal static unsafe class Typer
    {
        /// <summary>Marks the events GreekReFlow posts itself, so the event tap can let them through ("GFLW").</summary>
        public const long Marker = 0x47464C57;

        // A private source: the user's Shift or Caps Lock held right now doesn't leak into the text typed.
        private static readonly IntPtr Source = CGEventSourceCreate(kCGEventSourceStatePrivate);

        private static readonly HashSet<string> BrowsersWithGuesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "com.google.Chrome", "com.google.Chrome.beta", "com.google.Chrome.canary", "com.microsoft.edgemac", "com.brave.Browser",
            "com.vivaldi.Vivaldi", "com.operasoftware.Opera", "company.thebrowser.Browser", "org.chromium.Chromium", "com.apple.Safari",
        };

        /// <summary>
        /// Erases <paramref name="erase"/> characters and types the replacement.
        /// </summary>
        /// <param name="firstKey">A key to press before anything else (null for none): the key that completes an accent key.</param>
        /// <param name="replayKey">A key to press after the text (null for none), e.g. the ) that ended the word, with its Shift.</param>
        /// <param name="frontBundleId">The app in front, for the browsers' address-bar guess (see below).</param>
        public static void Replace(int erase, string text, bool pressEnter, (ushort Code, ulong Flags)? firstKey, (ushort Code, ulong Flags)? replayKey, string? frontBundleId)
        {
            if (firstKey is var (firstCode, firstFlags)) Key(firstCode, firstFlags);

            // Browsers' address bars show a guess after the caret ("ti" + "tanic.com"), selected. The first Delete would
            // only remove that guess and leave a letter of the word. A Space typed first takes the guess's place
            // (addresses have no spaces, so no new guess comes), and one more Delete erases it. In a web page it is
            // typed and erased, and the text after the caret stays.
            bool clearGuess = erase > 0 && frontBundleId != null && BrowsersWithGuesses.Contains(frontBundleId);
            if (clearGuess) Key(MacKeys.Space, 0);
            for (int i = 0; i < erase + (clearGuess ? 1 : 0); i++) Key(MacKeys.Delete, 0);

            int start = 0;
            for (int i = 0; i <= text.Length; i++)
            {
                if (i < text.Length && text[i] != ' ') continue;
                if (i > start) Text(text.AsSpan(start, i - start));
                // A real Space key works in more apps than a typed space.
                if (i < text.Length) Key(MacKeys.Space, 0);
                start = i + 1;
            }

            if (pressEnter) Key(MacKeys.Return, 0);
            // The same key again, with its Shift, so the keyboard picks the character.
            if (replayKey is var (replayCode, replayFlags)) Key(replayCode, replayFlags);
        }

        /// <summary>Presses and lets go of a key, as the keyboard in use types it.</summary>
        public static void Key(ushort keyCode, ulong flags)
        {
            foreach (byte down in new byte[] { 1, 0 })
            {
                IntPtr e = CGEventCreateKeyboardEvent(Source, keyCode, down);
                if (e == IntPtr.Zero) continue;
                CGEventSetFlags(e, flags & (kCGEventFlagMaskShift | kCGEventFlagMaskAlphaShift));
                Post(e);
            }
        }

        /// <summary>Types text as Unicode, whatever the keyboard; a few characters per event, as some apps take no more.</summary>
        private static void Text(ReadOnlySpan<char> text)
        {
            const int chunk = 16;
            for (int at = 0; at < text.Length; at += chunk)
            {
                ReadOnlySpan<char> part = text.Slice(at, Math.Min(chunk, text.Length - at));
                foreach (byte down in new byte[] { 1, 0 })
                {
                    IntPtr e = CGEventCreateKeyboardEvent(Source, 0, down);
                    if (e == IntPtr.Zero) continue;
                    CGEventSetFlags(e, 0);
                    fixed (char* p = part) CGEventKeyboardSetUnicodeString(e, (nuint)part.Length, p);
                    Post(e);
                }
            }
        }

        private static void Post(IntPtr e)
        {
            CGEventSetIntegerValueField(e, kCGEventSourceUserData, Marker);
            CGEventPost(kCGHIDEventTap, e);
            CFRelease(e);
        }

        /// <summary>Posts a key event the user typed and GreekReFlow held back; not marked, so the tap handles it as theirs.</summary>
        public static void Repost(IntPtr heldCopy)
        {
            CGEventPost(kCGHIDEventTap, heldCopy);
            CFRelease(heldCopy);
        }
    }
}
