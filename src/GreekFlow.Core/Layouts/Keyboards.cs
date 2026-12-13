using System.Globalization;
using System.Text;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.Layouts
{
    /// <summary>
    /// A key on the keyboard, named by what it types on a US keyboard without Shift:
    /// 'a'–'z', '0'–'9', and ; ' , . / [ ] \ - = `. <see cref="Shift"/> is Shift (for letters: Shift xor Caps Lock).
    /// </summary>
    public readonly record struct PhysicalKey(char Code, bool Shift)
    {
        public bool IsLetter => Code >= 'a' && Code <= 'z';
        public bool IsDigit => Code >= '0' && Code <= '9';
        public override string ToString() => Shift ? "⇧" + Code : Code.ToString();
    }

    /// <summary>What the US English layout types for each key. Any layout with QWERTY letters types the same letters.</summary>
    public static class EnglishKeyboard
    {
        private const string Plain = "`1234567890-=[]\\;',./";
        private const string Shifted = "~!@#$%^&*()_+{}|:\"<>?";

        public static char? Char(PhysicalKey key)
        {
            if (key.IsLetter) return key.Shift ? char.ToUpperInvariant(key.Code) : key.Code;
            int i = Plain.IndexOf(key.Code);
            if (i < 0) return null;
            return key.Shift ? Shifted[i] : Plain[i];
        }

        /// <summary>The text the keys type, one character per key.</summary>
        public static string Type(IReadOnlyList<PhysicalKey> keys)
        {
            StringBuilder text = new StringBuilder(keys.Count);
            foreach (PhysicalKey key in keys) text.Append(Char(key) ?? '�');
            return text.ToString();
        }
    }

    /// <summary>
    /// What a Greek keyboard layout types: one character per key, except accent keys (dead keys),
    /// which type nothing themselves and put their accent on the next letter (΄ + α = ά).
    /// The app builds it from the layout installed in Windows, so every variant (Greek, 220, 319) works;
    /// <see cref="Standard"/> is the usual "Greek" layout, for tests and when none is installed.
    /// </summary>
    public sealed class GreekKeyboard
    {
        private readonly Dictionary<PhysicalKey, string> _chars = new Dictionary<PhysicalKey, string>();
        private readonly Dictionary<PhysicalKey, string> _deadMarks = new Dictionary<PhysicalKey, string>(); // key → combining marks
        private readonly Dictionary<PhysicalKey, char> _deadChars = new Dictionary<PhysicalKey, char>();     // key → its character on its own

        /// <param name="keys">Each key, what it types, and whether it is an accent (dead) key.</param>
        public GreekKeyboard(IEnumerable<(PhysicalKey Key, string Text, bool IsDead)> keys)
        {
            foreach ((PhysicalKey key, string text, bool isDead) in keys)
            {
                if (string.IsNullOrEmpty(text)) continue;
                if (isDead)
                {
                    string marks = CombiningMarks(text[0]);
                    if (marks.Length == 0) continue; // an accent we can't place: treat the key as unknown
                    _deadMarks[key] = marks;
                    _deadChars[key] = text[0];
                }
                else _chars[key] = text;
            }
        }

        /// <summary>The standard Windows "Greek" layout (00000408), as Windows itself reports it.</summary>
        public static GreekKeyboard Standard { get; } = new GreekKeyboard(StandardKeys());

        public bool IsDeadKey(PhysicalKey key) => _deadMarks.ContainsKey(key);

        /// <summary>What an accent key types when Space follows it: the accent on its own (¨).</summary>
        public char AccentAlone(PhysicalKey key) => _deadChars[key];

        /// <summary>
        /// True if the keys at <paramref name="index"/> are an accent key with one accent (΄ or ¨) and a letter it joined
        /// with (ά, ϊ). Only Greek is typed that way; the double accent ΅ is not counted, because on the Greek layout
        /// it sits on Shift+W, so an English "With" comes out as ΐτη.
        /// </summary>
        public bool IsAccentedLetter(IReadOnlyList<PhysicalKey> keys, int index)
        {
            if (index + 1 >= keys.Count || !_deadMarks.TryGetValue(keys[index], out string? marks) || marks.Length != 1) return false;
            if (!_chars.TryGetValue(keys[index + 1], out string? next) || next.Length != 1 || !char.IsLetter(next[0])) return false;
            return (next + marks).Normalize(NormalizationForm.FormC).Length == 1;
        }

        /// <summary>True if the key types something on this layout or is an accent key.</summary>
        public bool Knows(PhysicalKey key) => _chars.ContainsKey(key) || _deadMarks.ContainsKey(key);

        /// <summary>
        /// The text the keys type in a row, as Windows would show it. Null if a key types nothing here,
        /// or an accent key is left waiting at the end or is followed by another accent key.
        /// </summary>
        public string? Type(IReadOnlyList<PhysicalKey> keys)
        {
            StringBuilder text = new StringBuilder(keys.Count);
            for (int i = 0; i < keys.Count; i++)
            {
                if (_deadMarks.TryGetValue(keys[i], out string? marks))
                {
                    if (i + 1 >= keys.Count || !_chars.TryGetValue(keys[i + 1], out string? next)) return null;
                    // Windows joins accent and letter when Unicode has the accented letter (ά), else types both (΄κ).
                    string joined = (next + marks).Normalize(NormalizationForm.FormC);
                    if (joined.Length == next.Length) text.Append(joined);
                    else text.Append(_deadChars[keys[i]]).Append(next);
                    i++;
                }
                else if (_chars.TryGetValue(keys[i], out string? chars)) text.Append(chars);
                else return null;
            }
            return text.ToString();
        }

        /// <summary>The combining accents a spacing accent stands for: ΄ → U+0301, ¨ → U+0308, ΅ → both.</summary>
        private static string CombiningMarks(char spacing)
        {
            string marks = spacing switch
            {
                '`' => "̀",
                '^' => "̂",
                '~' => "̃",
                _ => string.Concat(spacing.ToString().Normalize(NormalizationForm.FormKD)
                        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)),
            };
            return marks;
        }

        private static IEnumerable<(PhysicalKey, string, bool)> StandardKeys()
        {
            const string latin = "abcdefghijklmnopqrstuvwxyz";
            const string lower = "αβψδεφγηιξκλμνοπ;ρστθωςχυζ";
            const string upper = "ΑΒΨΔΕΦΓΗΙΞΚΛΜΝΟΠ:ΡΣΤΘΩ΅ΧΥΖ";
            for (int i = 0; i < latin.Length; i++)
            {
                yield return (new PhysicalKey(latin[i], false), lower[i].ToString(), false);
                yield return (new PhysicalKey(latin[i], true), upper[i].ToString(), latin[i] == 'w'); // Shift+W is the ΅ accent key
            }
            const string plain = "`1234567890-=[]\\',./";
            const string shifted = "~!@#$%^&*()_+{}|\"<>?";
            for (int i = 0; i < plain.Length; i++)
            {
                yield return (new PhysicalKey(plain[i], false), plain[i].ToString(), false);
                yield return (new PhysicalKey(plain[i], true), shifted[i].ToString(), false);
            }
            yield return (new PhysicalKey(';', false), "΄", true);
            yield return (new PhysicalKey(';', true), "¨", true);
        }
    }
}
