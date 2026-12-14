using System.Globalization;
using System.Reflection;
using System.Text;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.Layouts
{
    /// <summary>Which language a typed word belongs to.</summary>
    public enum WordKind
    {
        /// <summary>Can't be judged: digits, symbols, an unfinished accent.</summary>
        Invalid,
        Greek,
        English,
        /// <summary>A real word in both languages (to/το, me/με): the words around it decide.</summary>
        Ambiguous,
        /// <summary>A word in neither list, such as a name or a typo: left alone.</summary>
        Unknown,
    }

    /// <summary>
    /// The word lists the keyboard-language fix needs: every Greek word (for "is this Greek?"), and how
    /// common the short words are in each language (to settle words that are real in both).
    /// Loads in a fraction of the time and memory of the Greeklish engine.
    /// </summary>
    public sealed class LayoutLexicon
    {
        /// <summary>
        /// A word real in both languages counts as one of them when it is this many times more common
        /// there (by frequency rank): "kai" (rank 6,516 in English) is και (rank 6 in Greek).
        /// </summary>
        public const int DominanceRatio = 20;

        private const int UnrankedGreek = 60_000;

        // Every Greek word with its frequency rank (0: a core word with no rank).
        private readonly CompactWordMap _greek = new CompactWordMap();
        // The common words without accents, for capitals (ΚΑΛΗΜΕΡΑ) and a forgotten accent (καλημερα).
        private readonly CompactWordMap _greekUnaccented = new CompactWordMap();
        private readonly CompactWordMap _englishRank = new CompactWordMap();

        public int GreekWordCount => _greek.Count;
        public int EnglishWordCount => _englishRank.Count;

        /// <summary>Approximate bytes held, for the benchmark.</summary>
        public long MemoryBytes => _greek.MemoryBytes + _greekUnaccented.MemoryBytes + _englishRank.MemoryBytes;

        public static LayoutLexicon LoadEmbedded()
        {
            Assembly assembly = typeof(LayoutLexicon).Assembly;
            using TextReader frequencies = Open(assembly, "GreekFlow.Core.el_freq.txt");
            using TextReader english = Open(assembly, "GreekFlow.Core.en.txt");
            return Load(frequencies, english);
        }

        /// <remarks>
        /// The full Greek word list (800,000 words) is not needed here: a word typed with an accent is Greek
        /// by that alone, and of the full list's words without an accent all but a few hundred names and
        /// loanwords are among the common words. Leaving it out saves most of the memory and load time.
        /// </remarks>
        /// <param name="greekFrequencies">"word count" per line, most common first.</param>
        /// <param name="englishWords">One word per line, most common first.</param>
        public static LayoutLexicon Load(TextReader greekFrequencies, TextReader englishWords)
        {
            LayoutLexicon lexicon = new LayoutLexicon();
            string? line;

            // Rare Greek spellings of everyday English words, as the Greek keyboard types them (ποστ, μονιτορ):
            // without the accent key they are the English word typed on the wrong keyboard.
            HashSet<string> loans = new HashSet<string>(WordLists.EverydayEnglish.Select(word => Lower(OnGreekKeys(word))));

            int greekRank = 0;
            while ((line = greekFrequencies.ReadLine()) != null)
            {
                int space = line.IndexOf(' ');
                string word = Lower(space > 0 ? line.Substring(0, space) : line);
                if (word.Length == 0 || lexicon._greek.Contains(word)) continue;
                greekRank++;
                string bare = WithoutAccents(word);
                bool loan = greekRank > CommonLoanRank && loans.Contains(bare);
                if (!(loan && bare == word)) lexicon._greek.TryAdd(word, greekRank);
                if (bare != word && !loan) lexicon._greekUnaccented.TryAdd(bare, greekRank);
            }

            foreach (string word in WordLists.CoreGreekWords) lexicon._greek.TryAdd(Lower(word), 0);
            // Swear words and slang count as fairly common, also without their accents (malakas, gamwto).
            foreach (string word in WordLists.SlangGreek)
            {
                string lower = Lower(word);
                if (lexicon._greek.TryAdd(lower, SlangRank) && WithoutAccents(lower) is string bare && bare != lower)
                    lexicon._greekUnaccented.TryAdd(bare, SlangRank);
            }
            foreach (string word in GreekAbbreviations) lexicon._greek.TryAdd(word, CommonRank);
            lexicon._greek.TrimExcess();
            lexicon._greekUnaccented.TrimExcess();

            int rank = 0;
            while ((line = englishWords.ReadLine()) != null)
            {
                rank++;
                string word = line.Trim().TrimStart('﻿').ToLowerInvariant();
                if (word.Length > 0 && word.All(c => c is >= 'a' and <= 'z')) lexicon._englishRank.TryAdd(word, rank);
            }
            // Chat and computer words count as common, whatever their place in the list.
            foreach (string word in WordLists.ExtraEnglish.Concat(OfficeEnglish).Concat(WordLists.EverydayEnglish))
            {
                string lower = word.ToLowerInvariant();
                lexicon._englishRank.Set(lower, Math.Min(lexicon._englishRank.GetValueOrDefault(lower, int.MaxValue), CommonRank));
            }
            lexicon._englishRank.TrimExcess();
            return lexicon;
        }

        /// <summary>A loanword this common in Greek (τεστ, σκι, φαν) stays a Greek word: Greeks write it in Greek too.</summary>
        private const int CommonLoanRank = 10_000;

        /// <summary>"post" → "ποστ": what the keys of an English word type on the Greek keyboard.</summary>
        private static string OnGreekKeys(string english) =>
            new string(english.Select(c => c is >= 'a' and <= 'z' ? GreekKeys[c - 'a'] : c).ToArray());

        private const string GreekKeys = "αβψδεφγηιξκλμνοπ;ρστθωςχυζ";

        /// <summary>Whether the word is in the Greek list, with or without its accents.</summary>
        public bool IsGreekWord(string word)
        {
            string lower = Lower(word);
            return _greek.Contains(lower) || _greekUnaccented.Contains(lower);
        }

        /// <summary>Whether the word is among the few hundred most used English words (be, and, just, call).</summary>
        public bool IsCommonEnglishWord(string word)
        {
            string letters = new string(word.Where(char.IsLetter).ToArray()).ToLowerInvariant();
            return _englishRank.TryGetValue(letters, out int rank) && rank <= CommonEnglishWordRank;
        }

        private const int CommonEnglishWordRank = 500;

        /// <summary>Whether the word is in the English list at all, however rare.</summary>
        public bool IsEnglishWord(string word) => _englishRank.Contains(word.ToLowerInvariant());

        /// <summary>Greek words in lowercase, with a final σ written ς, as the word lists have them.</summary>
        public static string Lower(string word)
        {
            string lower = word.ToLowerInvariant();
            return lower.Length > 1 && lower[^1] == 'σ' ? lower[..^1] + "ς" : lower;
        }

        /// <summary>
        /// Judges a word on its own: is it Greek, English, either or neither?
        /// </summary>
        /// <param name="greek">The word as the Greek layout types it, without punctuation at the end; null if it can't be typed.</param>
        /// <param name="latin">The word as the English layout types it, letters only; null if it has anything else.</param>
        /// <param name="accented">Whether an accent key put an accent on a letter: only Greek is typed that way.</param>
        public (WordKind Kind, Dominance Dominance) Judge(string? greek, string? latin, bool accented)
        {
            // Only punctuation in Greek (the ; and : on the Q key): not a word in either language.
            if (greek != null && !greek.Any(char.IsLetter)) return (WordKind.Invalid, Dominance.Even);
            string? greekWord = greek != null && greek.All(char.IsLetter) ? greek : null;
            if (greekWord == null && latin == null) return (WordKind.Invalid, Dominance.Even);

            bool slip = greekWord != null && !LooksTypedInGreek(greekWord) && FinalSigmaSlip(greekWord, latin);
            string? greekLower = greekWord != null && (slip || LooksTypedInGreek(greekWord)) ? Lower(greekWord) : null;

            // An accent key typed inside a word: no English word is spelled that way ("kal;hm;era", ";h").
            if (accented && greekWord != null) return (WordKind.Greek, Dominance.Greek);

            // Short words in capitals are mostly abbreviations (ΕΕ, ΣΕΒ, AP, DPR): only very common words are changed (ΚΑΙ, PM).
            string shown = latin ?? greekWord!;
            bool capitals = shown.Length >= 2 && shown.All(char.IsUpper);
            if (capitals && shown.Length <= MaxAbbreviationLength)
            {
                int greekCapsRank = greekLower == null ? 0 : _greek.GetValueOrDefault(greekLower)
                    is int exact and > 0 ? exact : _greekUnaccented.GetValueOrDefault(greekLower);
                int englishCapsRank = latin != null && _englishRank.TryGetValue(latin.ToLowerInvariant(), out int er) ? er : 0;
                if (greekCapsRank is > 0 and <= CommonRank && englishCapsRank == 0) return (WordKind.Greek, Dominance.Greek);
                if (englishCapsRank is > 0 and <= CommonEnglishAbbreviationRank && greekCapsRank == 0) return (WordKind.English, Dominance.English);
                // A common word in both (ΤΙ/TI, ΤΟ/TO, ΓΙΑ/GIA): the words around decide, as in small letters, so a
                // shouted Greek line comes out Greek whole. Far likelier in one language, it leans there.
                if (greekCapsRank > 0 && englishCapsRank > 0)
                    return (WordKind.Ambiguous, englishCapsRank >= greekCapsRank * (long)CapitalsLeanRatio ? Dominance.Greek
                        : greekCapsRank >= englishCapsRank * (long)CapitalsLeanRatio ? Dominance.English : Dominance.Even);
                return (WordKind.Unknown, Dominance.Even);
            }

            bool isGreek = greekLower != null && _greek.Contains(greekLower);
            // Without its accent (ΚΑΛΗΜΕΡΑ, καλημερα): fine in capitals, which drop accents; otherwise the words around decide.
            bool isGreekUnaccented = !isGreek && greekLower != null && !accented && _greekUnaccented.Contains(greekLower);
            int englishRank = latin != null && _englishRank.TryGetValue(latin.ToLowerInvariant(), out int r) ? r : 0;
            // Short English words count only if they are common: "Al", "Mit" and "ua" are names and noise in the list.
            bool isEnglish = englishRank > 0 && englishRank <= MaxEnglishRank(latin!.Length);

            // "malakas", "eis": Greek only with the final S read as ς, so it leans Greek and the words around
            // decide: Greek at the start of a line or among Greek, left alone among English ("kaffee eis").
            if (slip && (isGreek || isGreekUnaccented)) return (WordKind.Ambiguous, Dominance.Greek);
            if (isGreekUnaccented)
            {
                // Greek without its accents and spelled like no English word: on the English keyboard nobody types
                // accents (malakas, gamwto, skata), so it leans Greek: Greek at the start of a line or among Greek,
                // but among English it stays (a name or a foreign word: "Plano", "arabes", "pro forma").
                // If it is also some English word, however rare ("bio", "neo", "ai"), the words around decide.
                if (englishRank == 0) return (WordKind.Ambiguous, Dominance.Greek);
                return (WordKind.Ambiguous, Dominance.Even);
            }
            // Greek, but also a rare English word ("pew", "sta"): which one it is far more likely to be, for the fixer.
            if (isGreek && !isEnglish) return (WordKind.Greek, englishRank > 0 ? Compare(greekLower!, englishRank) : Dominance.Greek);
            if (isEnglish && !isGreek) return (WordKind.English, Dominance.English);
            if (!isGreek) return (WordKind.Unknown, Dominance.Even);
            return (WordKind.Ambiguous, Compare(greekLower!, englishRank));
        }

        /// <summary>
        /// Whether a word in both lists is so much more common in one language that it goes there even in the
        /// middle of the other ("για" 9th in Greek, "gia" 16,647th in English), unlike "δε"/"de" or "μεν"/"men".
        /// </summary>
        public bool IsOverwhelming(string? greek, string? latin)
        {
            if (greek == null || latin == null || greek.Length == 0 || !greek.All(char.IsLetter)) return false;
            int greekRank = _greek.GetValueOrDefault(Lower(greek));
            int englishRank = _englishRank.GetValueOrDefault(latin.ToLowerInvariant());
            if (greekRank == 0 || englishRank == 0) return false;
            return Math.Max(greekRank, englishRank) >= Math.Min(greekRank, englishRank) * (long)OverwhelmingRatio;
        }

        private const int OverwhelmingRatio = 100;

        private Dominance Compare(string greekLower, int englishRank) => Compare(_greek.GetValueOrDefault(greekLower), englishRank);

        private Dominance Compare(int greekRank, int englishRank)
        {
            if (greekRank <= 0) greekRank = UnrankedGreek;
            return englishRank >= greekRank * (long)DominanceRatio ? Dominance.Greek
                : greekRank >= englishRank * (long)DominanceRatio ? Dominance.English
                : Dominance.Even;
        }

        /// <summary>Where swear words missing from the frequency list rank: common in chat, rarer in subtitles.</summary>
        private const int SlangRank = 5_000;

        /// <summary>A short capital word in both lists leans to a language this many times more common in it ("ti" 7,000th, "τι" 20th).</summary>
        private const int CapitalsLeanRatio = 300;

        /// <summary>A short word in capitals is changed only if it is among this many most common words of its language.</summary>
        private const int CommonRank = 1_000;
        // PM (4,843), AM: English words in capitals are more often what they look like.
        private const int CommonEnglishAbbreviationRank = 5_000;

        /// <summary>Capital words up to this long are left alone, as abbreviations.</summary>
        public const int MaxAbbreviationLength = 3;

        /// <summary>How common (by rank) an English word this long must be to count: one letter "I" and "a", two letters top 1,000…</summary>
        private static int MaxEnglishRank(int length) => length switch
        {
            1 => 10,
            2 => 1_000,
            3 => 10_000,
            _ => int.MaxValue,
        };

        /// <summary>
        /// On a Greek keyboard ς is only typed at the end of a word and σ never is (except alone, as in σ'),
        /// so "ασ" (as) and "ςιλδςοοδ" (Wildwood) were not typed by someone writing Greek.
        /// </summary>
        /// <summary>Words of office e-mail and chat that are rarer in the English list than at work.</summary>
        private static readonly string[] OfficeEnglish =
        {
            "cc", "bcc", "fw", "fwd", "re", "pm", "am", "demo", "slot", "excel", "powerpoint", "onedrive", "sharepoint",
            "dropbox", "anydesk", "teamviewer", "deadline", "invoice", "ticket", "meeting", "update", "upload", "download",
            "restart", "share", "forward", "feedback", "server", "backup", "printer", "scanner", "office", "windows",
            // Office abbreviations, written in capitals among Greek words ("Ο CEO είπε", "Το KPI του μήνα").
            "kpi", "ceo", "cfo", "cto", "hr", "pr", "vpn", "sla", "aws", "ooo", "faq", "eta", "fyi", "qa", "ux", "ui",
            "crm", "erp", "seo", "readme", "jira", "webex", "wifi", "backend", "firefox", "linkedin",
        };

        /// <summary>Common abbreviations, lowercase: in capitals at work (ΦΠΑ, ΑΦΜ) or written short (κλπ, τηλ).</summary>
        private static readonly string[] GreekAbbreviations =
        {
            "ηπα", "οηε", "φπα", "αφμ", "δου", "αμκα", "εφκα", "ικα", "κτεο", "κτελ", "οασα", "δεη", "οτε", "ερτ",
            "επε", "ικε", "κκε", "πασοκ", "συριζα", "ελας", "εαμ", "ενφια", "εοπυυ", "οαεδ", "δυπα", "ταχυδρομειο",
            "κλπ", "χλμ", "τηλ", "δηλ", "κεφ", "σελ", "αρ", "τμ", "ευρω",
        };

        /// <summary>
        /// "malakas": the S key at the end, as in Greeklish, where the Greek keyboard wants W for ς. Taken as Greek
        /// (and fixed with a ς) when no English word is spelled that way.
        /// </summary>
        private bool FinalSigmaSlip(string word, string? latin) =>
            word.Length >= 3 && word[^1] == 'σ' && latin != null && !_englishRank.Contains(latin.ToLowerInvariant())
            && LooksTypedInGreek(word[..^1] + "ς");

        private static bool LooksTypedInGreek(string word)
        {
            if (Array.IndexOf(GreekAbbreviations, Lower(word)) >= 0) return true;
            int final = word.IndexOf('ς');
            if (final >= 0 && final != word.Length - 1) return false;
            if (word.Length >= 2 && word[^1] == 'σ') return false;
            // Every Greek word has a vowel ("πμ" is pm), and the only one-letter words are vowels (ο, η, α, ω).
            string bare = WithoutAccents(word.ToLowerInvariant());
            if (word.Length == 1) return bare is "α" or "η" or "ο" or "ω";
            return bare.AsSpan().IndexOfAny("αεηιουω") >= 0;
        }

        /// <summary>καλημέρα → καλημερα, ϊ → ι.</summary>
        public static string WithoutAccents(string word)
        {
            string decomposed = word.Normalize(NormalizationForm.FormD);
            StringBuilder bare = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) bare.Append(c);
            return bare.ToString().Normalize(NormalizationForm.FormC);
        }

        private static TextReader Open(Assembly assembly, string name)
        {
            Stream stream = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"Embedded dictionary '{name}' is missing.");
            return new StreamReader(stream, Encoding.UTF8);
        }
    }

    /// <summary>For a word real in both languages: the one where it is far more common, if any.</summary>
    public enum Dominance { Even, Greek, English }
}
