using System.Text;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core
{
    /// <summary>A Greek spelling of the typed word, and how far-fetched that reading is (0 = most natural).</summary>
    internal readonly record struct Candidate(string Text, double Cost);

    /// <summary>
    /// Turns a Greeklish word into the Greek spellings it could stand for, cheapest first.
    /// </summary>
    internal static class CandidateGenerator
    {
        /// <summary>How many partial spellings are kept per letter. Bounds the work per word.</summary>
        public const int BeamWidth = 256;

        /// <summary>Cost of reading the whole word as Greek typed on the English keyboard layout.</summary>
        private const double QwertyLayoutCost = 2.0;

        private readonly record struct Option(string Greek, double Cost);

        private static readonly Dictionary<string, Option[]> Digraphs = new Dictionary<string, Option[]>
        {
            ["th"] = new[] { new Option("θ", 0), new Option("τη", 1) },   // "thlefwno" → τηλέφωνο
            ["ch"] = new[] { new Option("χ", 0), new Option("χη", 1) },
            ["ph"] = new[] { new Option("πη", 0), new Option("φ", 0.5), new Option("πχ", 1) }, // "phga" → πήγα, "alpha" → άλφα
            ["ps"] = new[] { new Option("ψ", 0), new Option("πσ", 1) },
            ["ks"] = new[] { new Option("ξ", 0) },
            ["ou"] = new[] { new Option("ου", 0) },
            ["oy"] = new[] { new Option("ου", 0) },
            ["mp"] = new[] { new Option("μπ", 0) },
            ["nt"] = new[] { new Option("ντ", 0) },
            ["ts"] = new[] { new Option("τσ", 0) },
            ["tz"] = new[] { new Option("τζ", 0) },
            ["gk"] = new[] { new Option("γκ", 0) },
        };

        private static readonly Dictionary<char, Option[]> Letters = new Dictionary<char, Option[]>
        {
            ['u'] = new[] { new Option("υ", 0), new Option("ου", 0), new Option("θ", 1) }, // θ: Greek keyboard layout
            ['w'] = new[] { new Option("ω", 0), new Option("ς", 1) },                      // ς: Greek keyboard layout
            ['x'] = new[] { new Option("χ", 0), new Option("ξ", 0) },
            ['j'] = new[] { new Option("ξ", 0) },
            ['c'] = new[] { new Option("ψ", 0), new Option("κ", 1) },                      // ψ: Greek keyboard; κ: "cosmos"
            ['b'] = new[] { new Option("β", 0), new Option("μπ", 0) },
            ['d'] = new[] { new Option("δ", 0), new Option("ντ", 0.5) },
            ['h'] = new[] { new Option("η", 0), new Option("χ", 1) },                      // "ehw" → έχω
        };

        private static readonly Dictionary<char, char> SimpleLetters = new Dictionary<char, char>
        {
            ['a'] = 'α', ['g'] = 'γ', ['e'] = 'ε', ['z'] = 'ζ', ['i'] = 'ι', ['k'] = 'κ', ['l'] = 'λ',
            ['m'] = 'μ', ['n'] = 'ν', ['o'] = 'ο', ['p'] = 'π', ['r'] = 'ρ', ['s'] = 'σ', ['t'] = 'τ',
            ['f'] = 'φ', ['y'] = 'υ', ['8'] = 'θ', ['9'] = 'θ', ['3'] = 'ξ', ['4'] = 'ψ',
        };

        /// <summary>
        /// Every reading of <paramref name="input"/> (lower case) within the beam, cheapest first.
        /// Each candidate ends in ς instead of σ. The first candidate is the plain letter-by-letter
        /// transliteration.
        /// </summary>
        public static List<Candidate> Generate(string input)
        {
            List<Candidate> beam = new List<Candidate> { new Candidate("", 0) };

            int index = 0;
            while (index < input.Length)
            {
                Option[] options;
                int consumed;
                if (index + 1 < input.Length && Digraphs.TryGetValue(input.Substring(index, 2), out Option[]? digraph)
                    && !StartsStrongDigraph(input, index + 1))
                {
                    options = digraph;
                    consumed = 2;
                }
                else
                {
                    options = OptionsFor(input[index]);
                    consumed = 1;
                }

                List<Candidate> next = new List<Candidate>(beam.Count * options.Length);
                foreach (Candidate partial in beam)
                {
                    foreach (Option option in options)
                        next.Add(new Candidate(partial.Text + option.Greek, partial.Cost + option.Cost));

                    // "v" after α/ε is usually the υ of αυ/ευ ("avrio" → αύριο, "evxaristw" → ευχαριστώ).
                    if (input[index] == 'v' && consumed == 1)
                    {
                        bool afterAlphaOrEpsilon = partial.Text.EndsWith('α') || partial.Text.EndsWith('ε');
                        next.Add(new Candidate(partial.Text + "υ", partial.Cost + (afterAlphaOrEpsilon ? 0 : 1)));
                    }

                    // "i" after a vowel can be a separate η rather than half of οι/αι/ει/υι:
                    // "voithia" → βοήθεια, "proi" → πρωί, "zoi" → ζωή, "paraskevi" → παρασκευή.
                    if (input[index] == 'i' && consumed == 1 && partial.Text.Length > 0 && IsGreekVowel(partial.Text[^1]))
                    {
                        next.Add(new Candidate(partial.Text + "η", partial.Cost + VowelThenEtaCost));
                    }
                }

                beam = next.Count > BeamWidth ? Cheapest(next, BeamWidth) : next;
                index += consumed;
            }

            List<Candidate> results = new List<Candidate>(beam.Count + 1);
            foreach (Candidate candidate in beam)
                results.Add(candidate with { Text = WithFinalSigma(candidate.Text) });
            results.Add(new Candidate(QwertyToGreek(input), QwertyLayoutCost));
            return Cheapest(results, results.Count);
        }

        /// <summary>
        /// Where two letter pairs overlap, th, ks and ps win: "nth" is ν + θ ("anthropos" → άνθρωπος),
        /// "gks" is γ + ξ ("elegksw" → ελέγξω), "mps" is μ + ψ ("lampsi" → λάμψη).
        /// </summary>
        private static bool StartsStrongDigraph(string input, int index)
        {
            if (index + 1 >= input.Length) return false;
            char a = input[index], b = input[index + 1];
            return (a == 't' && b == 'h') || (a == 'k' && b == 's') || (a == 'p' && b == 's');
        }

        private const double VowelThenEtaCost = 0.5;

        private static bool IsGreekVowel(char c) => c is 'α' or 'ε' or 'η' or 'ι' or 'ο' or 'υ' or 'ω';

        private static Option[] OptionsFor(char c)
        {
            if (c == 'v') return new[] { new Option("β", 0), new Option("ω", 1) }; // υ is added per partial
            if (Letters.TryGetValue(c, out Option[]? options)) return options;
            return new[] { new Option(SimpleLetters.TryGetValue(c, out char greek) ? greek.ToString() : c.ToString(), 0) };
        }

        /// <summary>Stable sort by cost, so equal-cost readings keep their natural order.</summary>
        private static List<Candidate> Cheapest(List<Candidate> candidates, int count)
        {
            return candidates.Select((candidate, order) => (candidate, order))
                             .OrderBy(x => x.candidate.Cost).ThenBy(x => x.order)
                             .Take(count)
                             .Select(x => x.candidate)
                             .ToList();
        }

        private static string WithFinalSigma(string text)
        {
            return text.Length > 0 && text[^1] == 'σ' ? text[..^1] + 'ς' : text;
        }

        /// <summary>The letters Greek keyboard layout would produce for the same keys.</summary>
        private static string QwertyToGreek(string input)
        {
            StringBuilder sb = new StringBuilder(input.Length);
            foreach (char c in input)
            {
                sb.Append(c switch
                {
                    'w' => 'ς', 'e' => 'ε', 'r' => 'ρ', 't' => 'τ', 'y' => 'υ', 'u' => 'θ', 'i' => 'ι',
                    'o' => 'ο', 'p' => 'π', 'a' => 'α', 's' => 'σ', 'd' => 'δ', 'f' => 'φ', 'g' => 'γ',
                    'h' => 'η', 'j' => 'ξ', 'k' => 'κ', 'l' => 'λ', 'z' => 'ζ', 'x' => 'χ', 'c' => 'ψ',
                    'v' => 'ω', 'b' => 'β', 'n' => 'ν', 'm' => 'μ',
                    _ => c
                });
            }
            return sb.ToString();
        }
    }
}
