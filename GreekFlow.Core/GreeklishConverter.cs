using System.Reflection;
using System.Text;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core
{
    public enum ConversionSource
    {
        /// <summary>A fixed rule, e.g. "thn" → "την".</summary>
        Rule,
        /// <summary>A capitalized word found in the list of Greek names.</summary>
        Name,
        /// <summary>A word found in the Greek dictionary.</summary>
        Dictionary,
        /// <summary>No dictionary match: letter-by-letter transliteration.</summary>
        Transliteration,
    }

    public readonly record struct Conversion(string Text, ConversionSource Source);

    /// <summary>
    /// Converts one Greeklish word into Greek. Has no Windows dependencies, so it can be tested anywhere.
    /// </summary>
    /// <remarks>
    /// The typed word is expanded into the Greek spellings it could stand for. Dictionary words that
    /// sound the same as one of those spellings are candidates; each is scored by how common it is
    /// minus a penalty for every letter that differs from what was typed. So "tyxh" picks τύχη
    /// (typed υ and η, and a common word) over τείχη, and "loipon" picks λοιπόν over λιπών.
    /// </remarks>
    public sealed class GreeklishConverter
    {
        /// <summary>
        /// Score lost per letter that differs from the typed spelling, in units of ln(word count).
        /// 2.5 means a word needs about 12 times the frequency to overcome one differing letter.
        /// </summary>
        public const double DefaultEditPenalty = 2.5;

        /// <summary>Minimum frequency count given to the hand-picked core words.</summary>
        private const int CoreWordMinimumCount = 1000;

        // Phonetic key → word. Most keys have one word; the rest go to _greekHomophones.
        private readonly Dictionary<string, string> _greek = new Dictionary<string, string>();
        private readonly Dictionary<string, List<string>> _greekHomophones = new Dictionary<string, List<string>>();
        private readonly Dictionary<string, string> _names = new Dictionary<string, string>();
        private readonly Dictionary<string, List<string>> _nameHomophones = new Dictionary<string, List<string>>();
        private readonly Dictionary<string, int> _frequency = new Dictionary<string, int>();
        private readonly HashSet<string> _english = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public double EditPenalty { get; init; } = DefaultEditPenalty;

        public int GreekWordCount => _greek.Count;
        public int EnglishWordCount => _english.Count;

        private GreeklishConverter() { }

        /// <summary>Loads the dictionaries embedded in this assembly.</summary>
        public static GreeklishConverter LoadEmbedded()
        {
            Assembly assembly = typeof(GreeklishConverter).Assembly;
            using TextReader greek = OpenResource(assembly, "GreekFlow.Core.el.txt");
            using TextReader frequencies = OpenResource(assembly, "GreekFlow.Core.el_freq.txt");
            using TextReader english = OpenResource(assembly, "GreekFlow.Core.en.txt");
            using TextReader names = OpenResource(assembly, "GreekFlow.Core.names.txt");
            return Load(greek, frequencies, english, names);
        }

        /// <param name="greekWords">One word per line (anything after a '/' is ignored).</param>
        /// <param name="greekFrequencies">"word count" per line.</param>
        /// <param name="englishWords">One word per line. These are left as typed.</param>
        /// <param name="names">One Greek name per line, matched only for capitalized input.</param>
        public static GreeklishConverter Load(TextReader greekWords, TextReader greekFrequencies, TextReader englishWords, TextReader names)
        {
            GreeklishConverter converter = new GreeklishConverter();

            string? line;
            while ((line = englishWords.ReadLine()) != null)
            {
                string word = line.Trim().TrimStart('﻿');
                if ((word.Length > 1 || word.Equals("a", StringComparison.OrdinalIgnoreCase) || word.Equals("i", StringComparison.OrdinalIgnoreCase))
                    && !WordLists.FalseEnglish.Contains(word))
                {
                    converter._english.Add(word);
                }
            }

            while ((line = greekFrequencies.ReadLine()) != null)
            {
                string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && int.TryParse(parts[1], out int count))
                    converter._frequency.TryAdd(parts[0], count);
            }

            foreach (string coreWord in WordLists.CoreGreekWords)
            {
                AddWord(converter._greek, converter._greekHomophones, coreWord);
                converter._frequency[coreWord] = Math.Max(converter._frequency.GetValueOrDefault(coreWord), CoreWordMinimumCount);
            }

            while ((line = greekWords.ReadLine()) != null)
            {
                string word = line.Split('/')[0].Trim();
                if (word.Length < 2 || !char.IsLetter(word[0]) || char.IsUpper(word[0])) continue;
                AddWord(converter._greek, converter._greekHomophones, word);
            }

            while ((line = names.ReadLine()) != null)
            {
                string name = line.Trim().TrimStart('﻿');
                if (name.Length == 0) continue;
                AddWord(converter._names, converter._nameHomophones, name);
            }

            return converter;
        }

        /// <summary>
        /// Converts one typed word. Returns null when the word should be left as typed
        /// (English, or nothing to convert).
        /// </summary>
        public Conversion? Convert(string typed)
        {
            if (string.IsNullOrEmpty(typed)) return null;

            // Numbers like "2024" stay numbers; digits only stand for letters (8 → θ) inside words.
            if (!typed.Any(char.IsLetter)) return null;

            string lower = typed.ToLowerInvariant();
            if (lower is "th" or "thn" or "ths" or "thw")
            {
                string exact = lower switch
                {
                    "th" => "τη",
                    "thn" => "την",
                    _ => "της"
                };
                return new Conversion(GreekText.ApplyCasing(typed, exact), ConversionSource.Rule);
            }

            List<Candidate> candidates = CandidateGenerator.Generate(lower);

            if (char.IsUpper(typed[0]))
            {
                string? name = BestMatch(candidates, _names, _nameHomophones);
                if (name != null)
                    return new Conversion(GreekText.ApplyCasing(typed, name), ConversionSource.Name);
            }

            if (_english.Contains(typed) && !WordLists.IsCommonGreekShortWord(typed))
                return null;

            string? word = BestMatch(candidates, _greek, _greekHomophones);
            if (word != null)
                return new Conversion(GreekText.ApplyCasing(typed, word), ConversionSource.Dictionary);

            string fallback = GreekText.ApplyCasing(typed, candidates[0].Text);
            if (fallback == typed) return null; // e.g. digits only: nothing to change
            return new Conversion(fallback, ConversionSource.Transliteration);
        }

        /// <summary>
        /// The highest-scoring word that sounds like one of the candidates:
        /// ln(1 + frequency) − EditPenalty × (letters differing from the typed spelling + reading cost).
        /// Ties go to the word found first.
        /// </summary>
        private string? BestMatch(List<Candidate> candidates, Dictionary<string, string> words, Dictionary<string, List<string>> homophones)
        {
            // For each phonetic key, the candidate spellings that produce it.
            Dictionary<string, List<Candidate>> byKey = new Dictionary<string, List<Candidate>>();
            List<string> keyOrder = new List<string>();
            foreach (Candidate candidate in candidates)
            {
                string key = GreekText.ToPhoneticKey(candidate.Text);
                if (!words.ContainsKey(key)) continue;
                if (!byKey.TryGetValue(key, out List<Candidate>? list))
                {
                    byKey[key] = list = new List<Candidate>();
                    keyOrder.Add(key);
                }
                list.Add(candidate with { Text = candidate.Text.Replace('ς', 'σ') });
            }

            string? best = null;
            double bestScore = double.NegativeInfinity;
            foreach (string key in keyOrder)
            {
                foreach (string word in WordsFor(key, words, homophones))
                {
                    string spelling = GreekText.ToSpelling(word);
                    double distance = double.PositiveInfinity;
                    foreach (Candidate candidate in byKey[key])
                        distance = Math.Min(distance, GreekText.SpellingDistance(candidate.Text, spelling) + candidate.Cost);

                    double score = Math.Log(1 + _frequency.GetValueOrDefault(word)) - EditPenalty * distance;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = word;
                    }
                }
            }
            return best;
        }

        private static IEnumerable<string> WordsFor(string key, Dictionary<string, string> words, Dictionary<string, List<string>> homophones)
        {
            yield return words[key];
            if (homophones.TryGetValue(key, out List<string>? more))
                foreach (string word in more) yield return word;
        }

        private static void AddWord(Dictionary<string, string> words, Dictionary<string, List<string>> homophones, string word)
        {
            string key = GreekText.ToPhoneticKey(word);
            if (words.TryAdd(key, word)) return;
            if (words[key] == word) return;
            if (!homophones.TryGetValue(key, out List<string>? list))
                homophones[key] = list = new List<string>();
            if (!list.Contains(word)) list.Add(word);
        }

        private static TextReader OpenResource(Assembly assembly, string name)
        {
            Stream stream = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"Embedded dictionary '{name}' is missing.");
            return new StreamReader(stream, Encoding.UTF8);
        }
    }
}
