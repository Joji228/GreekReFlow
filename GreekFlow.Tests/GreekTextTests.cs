using System.Text;
using GreekFlow.Core;

namespace GreekFlow.Tests;

public class GreekTextTests
{
    /// <summary>The fast table-based accent stripping must match the Unicode normalization it replaced, for every dictionary word.</summary>
    [Theory]
    [InlineData("el.txt")]
    [InlineData("names.txt")]
    [InlineData("en.txt")]
    public void FastAccentStrippingMatchesUnicodeNormalization(string resource)
    {
        using Stream stream = typeof(GreeklishConverter).Assembly.GetManifestResourceStream("GreekFlow.Core." + resource)!;
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
        string? line;
        int checkedWords = 0;
        while ((line = reader.ReadLine()) != null)
        {
            string expected = GreekText.RemoveDiacritics(line).ToLowerInvariant();
            Assert.Equal(expected, GreekText.ToLowerWithoutAccents(line));
            checkedWords++;
        }
        Assert.True(checkedWords > 400);
    }

    /// <summary>The phonetic key as originally written with string.Replace, kept as the reference.</summary>
    private static string ReferencePhoneticKey(string word)
    {
        string s = GreekText.RemoveDiacritics(word).ToLowerInvariant();
        s = s.Replace("ει", "ι").Replace("οι", "ι").Replace("υι", "ι")
             .Replace("αι", "ε")
             .Replace("αυ", "αφ").Replace("ευ", "εφ")
             .Replace("γγ", "γκ")
             .Replace("ς", "σ");
        StringBuilder phonetic = new StringBuilder(s.Length);
        foreach (char c in s)
            phonetic.Append(c switch { 'η' or 'υ' => 'ι', 'ω' => 'ο', _ => c });
        return phonetic.ToString();
    }

    [Theory]
    [InlineData("el.txt")]
    [InlineData("names.txt")]
    public void PhoneticKeyMatchesTheOriginalDefinition(string resource)
    {
        using Stream stream = typeof(GreeklishConverter).Assembly.GetManifestResourceStream("GreekFlow.Core." + resource)!;
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
        string? line;
        while ((line = reader.ReadLine()) != null)
            Assert.Equal(ReferencePhoneticKey(line), GreekText.ToPhoneticKey(line));
    }

    [Theory]
    [InlineData("οει")]    // ει → ι creates a new οι
    [InlineData("αυι")]    // υι → ι creates a new αι
    [InlineData("ευυ")]
    [InlineData("γγγ")]
    [InlineData("")]
    public void PhoneticKeyHandlesChainedReplacementsLikeTheOriginal(string word)
    {
        Assert.Equal(ReferencePhoneticKey(word), GreekText.ToPhoneticKey(word));
    }

    [Theory]
    [InlineData("ΐΰϊϋΆΈΉΊΌΎΏ", "ιυιυαεηιουω")]
    [InlineData("Λοιπόν", "λοιπον")]
    [InlineData("ά", "α")]   // α + combining acute: takes the general path
    [InlineData("kali", "kali")]
    public void StripsAccentsAndLowerCases(string input, string expected)
    {
        Assert.Equal(expected, GreekText.ToLowerWithoutAccents(input));
    }

    [Theory]
    [InlineData("λοιπόν", "λιπον")]
    [InlineData("αύριο", "αφριο")]
    [InlineData("καιρός", "κεροσ")]
    [InlineData("Άγγελος", "αγκελοσ")]
    public void PhoneticKeysMergeLettersThatSoundTheSame(string word, string key)
    {
        Assert.Equal(key, GreekText.ToPhoneticKey(word));
    }
}
