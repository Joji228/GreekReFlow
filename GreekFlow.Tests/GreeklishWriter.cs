using System.Text;

namespace GreekFlow.Tests;

/// <summary>Writes Greek words in Greeklish, the way people type them. Used to build the accuracy benchmark.</summary>
public static class GreeklishWriter
{
    public enum Style
    {
        /// <summary>Spelled as it sounds: η/υ/ει/οι → i, ω → o, αι → e ("kalimera", "efxaristo", "ime").</summary>
        Phonetic,
        /// <summary>Mirrors the Greek letters: η → h, υ → y, ω → w, ει → ei ("kalhmera", "eyxaristw", "eimai").</summary>
        Orthographic,
    }

    private static readonly string[] Digraphs = { "ου", "ει", "οι", "υι", "αι", "αυ", "ευ", "μπ", "ντ", "γκ", "τσ", "τζ" };

    /// <summary>Returns null for words this writer does not handle (diaeresis, non-Greek letters).</summary>
    public static string? Write(string greekWord, Style style)
    {
        if (greekWord.IndexOfAny(new[] { 'ϊ', 'ϋ', 'ΐ', 'ΰ' }) >= 0) return null;

        string s = RemoveAccents(greekWord).ToLowerInvariant().Replace('ς', 'σ');
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            string? pair = i + 1 < s.Length ? s.Substring(i, 2) : null;
            if (pair != null && Digraphs.Contains(pair))
            {
                char after = i + 2 < s.Length ? s[i + 2] : '\0';
                sb.Append(WriteDigraph(pair, after, style));
                i++;
                continue;
            }

            string? latin = WriteLetter(s[i], style);
            if (latin == null) return null;
            sb.Append(latin);
        }
        return sb.ToString();
    }

    private static string WriteDigraph(string pair, char after, Style style)
    {
        // αυ/ευ sound "af/ef" before voiceless consonants and at the end, "av/ev" elsewhere.
        bool voiceless = after == '\0' || "θκξπστφχψ".Contains(after);
        return (pair, style) switch
        {
            ("ου", _) => "ou",
            ("ει", Style.Phonetic) or ("οι", Style.Phonetic) or ("υι", Style.Phonetic) => "i",
            ("ει", _) => "ei",
            ("οι", _) => "oi",
            ("υι", _) => "yi",
            ("αι", Style.Phonetic) => "e",
            ("αι", _) => "ai",
            ("αυ", Style.Phonetic) => voiceless ? "af" : "av",
            ("αυ", _) => "ay",
            ("ευ", Style.Phonetic) => voiceless ? "ef" : "ev",
            ("ευ", _) => "ey",
            ("μπ", _) => "mp",
            ("ντ", _) => "nt",
            ("γκ", _) => "gk",
            ("τσ", _) => "ts",
            ("τζ", _) => "tz",
            _ => throw new ArgumentOutOfRangeException(nameof(pair)),
        };
    }

    private static string? WriteLetter(char c, Style style) => c switch
    {
        'α' => "a", 'β' => "v", 'γ' => "g", 'δ' => "d", 'ε' => "e", 'ζ' => "z",
        'η' => style == Style.Phonetic ? "i" : "h",
        'θ' => "th", 'ι' => "i", 'κ' => "k", 'λ' => "l", 'μ' => "m", 'ν' => "n", 'ξ' => "ks",
        'ο' => "o", 'π' => "p", 'ρ' => "r", 'σ' => "s", 'τ' => "t",
        'υ' => style == Style.Phonetic ? "i" : "y",
        'φ' => "f", 'χ' => "x", 'ψ' => "ps",
        'ω' => style == Style.Phonetic ? "o" : "w",
        _ => null,
    };

    private static string RemoveAccents(string text)
    {
        string normalized = text.Normalize(NormalizationForm.FormD);
        StringBuilder sb = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
