using System.Globalization;
using System.Text;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core
{
    /// <summary>String helpers for Greek text: phonetic keys, spelling forms, casing, edit distance.</summary>
    internal static class GreekText
    {
        private static readonly CultureInfo Greek = new CultureInfo("el-GR");

        /// <summary>
        /// Reduces a Greek word to how it sounds: accents removed, and letters that are pronounced
        /// the same merged (η/υ/ει/οι/υι → ι, ω → ο, αι → ε, αυ → αφ, ευ → εφ, γγ → γκ, ς → σ).
        /// Words with the same key are the homophones a Greeklish spelling can stand for.
        /// </summary>
        public static string ToPhoneticKey(string greekWord)
        {
            string s = RemoveDiacritics(greekWord).ToLowerInvariant();
            s = s.Replace("ει", "ι").Replace("οι", "ι").Replace("υι", "ι")
                 .Replace("αι", "ε")
                 .Replace("αυ", "αφ").Replace("ευ", "εφ")
                 .Replace("γγ", "γκ")
                 .Replace("ς", "σ");
            StringBuilder phonetic = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                phonetic.Append(c switch
                {
                    'η' or 'υ' => 'ι',
                    'ω' => 'ο',
                    _ => c
                });
            }
            return phonetic.ToString();
        }

        /// <summary>
        /// The letters a word is written with, ignoring accents, case and final sigma
        /// ("Λοιπόν" → "λοιπον"). Unlike the phonetic key, this keeps η/ι/υ/ει/οι and ο/ω apart.
        /// </summary>
        public static string ToSpelling(string greekWord)
        {
            return RemoveDiacritics(greekWord).ToLowerInvariant().Replace('ς', 'σ');
        }

        public static string RemoveDiacritics(string text)
        {
            string normalized = text.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(normalized.Length);
            foreach (char c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>Copies the casing of what the user typed onto the Greek output.</summary>
        public static string ApplyCasing(string originalWord, string greekWord)
        {
            if (IsAllUpper(originalWord) && originalWord.Length > 1)
            {
                return RemoveDiacritics(greekWord).ToUpper(Greek);
            }
            if (char.IsUpper(originalWord[0]))
            {
                return char.ToUpper(greekWord[0], Greek) + greekWord.Substring(1);
            }
            return greekWord;
        }

        private static bool IsAllUpper(string s)
        {
            foreach (char c in s)
                if (char.IsLetter(c) && !char.IsUpper(c)) return false;
            return true;
        }

        /// <summary>
        /// How many sounds are spelled differently between two Greek spellings (Levenshtein distance).
        /// The two-letter vowels αι, ει, οι and υι count as one letter, so writing ε for αι or ι for ει
        /// is one difference, the same as writing ι for η.
        /// </summary>
        public static int SpellingDistance(string a, string b)
        {
            return EditDistance(MergeVowelDigraphs(a), MergeVowelDigraphs(b));
        }

        private static string MergeVowelDigraphs(string s)
        {
            // Private-use characters stand in for the digraphs; they never occur in real text.
            return s.Replace("αι", "\uE000").Replace("ει", "\uE001").Replace("οι", "\uE002").Replace("υι", "\uE003");
        }

        /// <summary>Levenshtein distance: the number of single-letter edits between two strings.</summary>
        public static int EditDistance(string a, string b)
        {
            if (a.Length == 0) return b.Length;
            if (b.Length == 0) return a.Length;

            Span<int> previous = stackalloc int[b.Length + 1];
            Span<int> current = stackalloc int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) previous[j] = j;

            for (int i = 1; i <= a.Length; i++)
            {
                current[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int substitution = previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                    current[j] = Math.Min(substitution, Math.Min(previous[j] + 1, current[j - 1] + 1));
                }
                current.CopyTo(previous);
            }
            return previous[b.Length];
        }
    }
}
