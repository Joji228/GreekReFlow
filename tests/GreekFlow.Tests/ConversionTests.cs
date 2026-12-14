using GreekFlow.Core;

namespace GreekFlow.Tests;

public class ConversionTests : IClassFixture<ConverterFixture>
{
    private readonly ConverterFixture _fixture;

    public ConversionTests(ConverterFixture fixture) => _fixture = fixture;

    /// <summary>
    /// Words where several Greek words sound the same. Before frequency ranking, the
    /// alphabetically first one won (the "previously" column).
    /// </summary>
    [Theory]
    [InlineData("loipon", "λοιπόν")]   // previously λιπών
    [InlineData("tyxh", "τύχη")]       // previously τείχη
    [InlineData("tuxh", "τύχη")]       // previously τείχη
    [InlineData("tyxi", "τύχη")]       // previously τείχη
    [InlineData("opws", "όπως")]       // previously οπός
    [InlineData("opos", "όπως")]       // previously οπός
    [InlineData("fige", "φύγε")]       // previously φηγέ
    [InlineData("fyge", "φύγε")]
    [InlineData("poly", "πολύ")]
    [InlineData("polh", "πόλη")]       // typed η: the city, not πολύ
    [InlineData("isws", "ίσως")]
    [InlineData("isos", "ίσως")]       // ίσος is much rarer
    [InlineData("sxoleio", "σχολείο")]
    public void PicksTheLikeliestHomophone(string typed, string expected)
    {
        Assert.Equal(expected, _fixture.Convert(typed));
    }

    /// <summary>Swear words and slang are Greek words like any other.</summary>
    [Theory]
    [InlineData("malakas", "μαλάκας")]
    [InlineData("malaka", "μαλάκα")]
    [InlineData("gamwto", "γαμώτο")]
    [InlineData("skata", "σκατά")]
    [InlineData("kariolh", "καριόλη")]
    [InlineData("malakismenos", "μαλακισμένος")]
    public void SwearWordsAreConverted(string typed, string expected)
    {
        Assert.Equal(expected, _fixture.Convert(typed));
    }

    /// <summary>The same word typed in the common Greeklish styles.</summary>
    [Theory]
    [InlineData("kalimera", "καλημέρα")]
    [InlineData("kalhmera", "καλημέρα")]
    [InlineData("kalispera", "καλησπέρα")]
    [InlineData("efxaristw", "ευχαριστώ")]
    [InlineData("eyxaristw", "ευχαριστώ")]
    [InlineData("euxaristo", "ευχαριστώ")]
    [InlineData("evxaristo", "ευχαριστώ")]
    [InlineData("parakalw", "παρακαλώ")]
    [InlineData("ellhnika", "ελληνικά")]
    [InlineData("ellinika", "ελληνικά")]
    [InlineData("pragmatika", "πραγματικά")]
    [InlineData("mhpws", "μήπως")]
    [InlineData("mipos", "μήπως")]
    [InlineData("thelw", "θέλω")]
    [InlineData("8elw", "θέλω")]
    [InlineData("kserw", "ξέρω")]
    [InlineData("3erw", "ξέρω")]
    [InlineData("ftiaxnw", "φτιάχνω")]
    [InlineData("psaxnw", "ψάχνω")]
    [InlineData("spiti", "σπίτι")]
    [InlineData("dhladh", "δηλαδή")]
    [InlineData("diladi", "δηλαδή")]
    [InlineData("avrio", "αύριο")]
    [InlineData("aurio", "αύριο")]
    [InlineData("simera", "σήμερα")]
    [InlineData("shmera", "σήμερα")]
    [InlineData("oxi", "όχι")]
    [InlineData("ohi", "όχι")]
    [InlineData("exw", "έχω")]
    [InlineData("ehw", "έχω")]
    [InlineData("agapi", "αγάπη")]
    [InlineData("agaph", "αγάπη")]
    [InlineData("paidia", "παιδιά")]
    [InlineData("pedia", "παιδιά")]
    [InlineData("douleia", "δουλειά")]
    [InlineData("doulia", "δουλειά")]
    [InlineData("mporeis", "μπορείς")]
    [InlineData("boreis", "μπορείς")]
    [InlineData("entaksei", "εντάξει")]
    [InlineData("entaxei", "εντάξει")]
    [InlineData("tipota", "τίποτα")]
    [InlineData("akoma", "ακόμα")]
    [InlineData("oraia", "ωραία")]
    [InlineData("wraia", "ωραία")]
    [InlineData("nomizw", "νομίζω")]
    [InlineData("nomizo", "νομίζω")]
    [InlineData("pisteuw", "πιστεύω")]
    [InlineData("pistevo", "πιστεύω")]
    [InlineData("eimai", "είμαι")]
    [InlineData("ime", "είμαι")]
    [InlineData("einai", "είναι")]
    [InlineData("ine", "είναι")]
    [InlineData("xronia", "χρόνια")]
    [InlineData("hronia", "χρόνια")]
    [InlineData("prepei", "πρέπει")]
    [InlineData("prepi", "πρέπει")]
    [InlineData("kapoios", "κάποιος")]
    [InlineData("kapios", "κάποιος")]
    [InlineData("thlefwno", "τηλέφωνο")]
    [InlineData("tilefono", "τηλέφωνο")]
    [InlineData("mhnyma", "μήνυμα")]
    [InlineData("minima", "μήνυμα")]
    [InlineData("ksana", "ξανά")]
    [InlineData("xana", "ξανά")]
    [InlineData("aytokinhto", "αυτοκίνητο")]
    [InlineData("aftokinito", "αυτοκίνητο")]
    [InlineData("panepisthmio", "πανεπιστήμιο")]
    [InlineData("panepistimio", "πανεπιστήμιο")]
    public void ConvertsCommonSpellingStyles(string typed, string expected)
    {
        Assert.Equal(expected, _fixture.Convert(typed));
    }

    /// <summary>"i" after a vowel read as η, and overlapping letter pairs.</summary>
    [Theory]
    [InlineData("voithia", "βοήθεια")]
    [InlineData("voithise", "βοήθησε")]
    [InlineData("proi", "πρωί")]
    [InlineData("zoi", "ζωή")]
    [InlineData("noima", "νόημα")]
    [InlineData("anoitos", "ανόητος")]
    [InlineData("paraskevi", "παρασκευή")]
    [InlineData("elegksw", "ελέγξω")]
    [InlineData("anthropos", "άνθρωπος")]
    [InlineData("lampsi", "λάμψη")]
    public void ReadsTrickyLetterSequences(string typed, string expected)
    {
        Assert.Equal(expected, _fixture.Convert(typed));
    }

    [Theory]
    [InlineData("th", "τη")]
    [InlineData("thn", "την")]
    [InlineData("ths", "της")]
    public void ShortArticlesUseFixedRules(string typed, string expected)
    {
        Conversion? conversion = _fixture.Converter.Convert(typed);
        Assert.Equal(expected, conversion?.Text);
        Assert.Equal(ConversionSource.Rule, conversion?.Source);
    }

    [Theory]
    [InlineData("Kalimera", "Καλημέρα")]
    [InlineData("KALIMERA", "ΚΑΛΗΜΕΡΑ")]
    [InlineData("Loipon", "Λοιπόν")]
    public void KeepsTheTypedCasing(string typed, string expected)
    {
        Assert.Equal(expected, _fixture.Convert(typed));
    }

    [Theory]
    [InlineData("A8hna", "Αθήνα")]        // the city, not the name Αθηνά
    [InlineData("Athina", "Αθήνα")]
    [InlineData("Savvato", "Σάββατο")]    // only listed capitalized
    [InlineData("savvato", "σάββατο")]
    [InlineData("kyriakh", "κυριακή")]
    [InlineData("xari", "χάρη")]          // an ordinary word beats Χάρι (Harry)
    [InlineData("mpainei", "μπαίνει")]
    public void PlacesDaysAndOrdinaryWordsGetTheRightSpelling(string typed, string expected)
    {
        Assert.Equal(expected, _fixture.Convert(typed));
    }

    [Theory]
    [InlineData("Giorgos", "Γιώργος")]
    [InlineData("Maria", "Μαρία")]
    [InlineData("Nikos", "Νίκος")]
    public void CapitalizedWordsMatchNames(string typed, string expected)
    {
        Conversion? conversion = _fixture.Converter.Convert(typed);
        Assert.Equal(expected, conversion?.Text);
        Assert.Equal(ConversionSource.Name, conversion?.Source);
    }

    [Theory]
    [InlineData("meeting")]
    [InlineData("email")]
    [InlineData("server")]
    [InlineData("commit")]
    [InlineData("2024")]
    public void LeavesEnglishAndNumbersAlone(string typed)
    {
        Assert.Null(_fixture.Converter.Convert(typed));
    }

    /// <summary>Greeklish words that also appear (rarely) in the English subtitle list.</summary>
    [Theory]
    [InlineData("pare", "πάρε")]
    [InlineData("kata", "κατά")]
    [InlineData("fora", "φορά")]
    [InlineData("pali", "πάλι")]
    [InlineData("mena", "μένα")]
    [InlineData("nea", "νέα")]
    [InlineData("kyrie", "κύριε")]
    [InlineData("ute", "ούτε")]
    [InlineData("Pali", "Πάλι")]   // start of a sentence
    [InlineData("Kata", "Κατά")]
    [InlineData("file", "φίλε")]    // far more common as Greeklish than as English
    [InlineData("kita", "κοίτα")]   // one letter off, but a very rare English word
    [InlineData("alpha", "άλφα")]   // ph → φ
    [InlineData("philos", "φίλος")]
    [InlineData("cosmos", "κόσμος")] // c → κ
    [InlineData("phga", "πήγα")]    // ph is still π + η here
    public void RareEnglishWordsThatAreCommonGreekAreConverted(string typed, string expected)
    {
        Assert.Equal(expected, _fixture.Convert(typed));
    }

    [Theory]
    [InlineData("care")]   // one letter from κάρε, but common in English
    [InlineData("like")]
    [InlineData("kappa")]  // on the always-convert list, but no Greek match: leave it rather than guess
    [InlineData("saw")]
    [InlineData("pure")]   // πήρε is spelled differently
    [InlineData("repo")]
    [InlineData("bash")]
    [InlineData("thesis")]
    [InlineData("PARE")]   // all capitals: could be an acronym
    [InlineData("Baby")]   // sounds like the name Μπάμπης, but is English
    public void CommonEnglishWordsStayEnglish(string typed)
    {
        Assert.Null(_fixture.Converter.Convert(typed));
    }

    [Theory]
    [InlineData("xd")]
    [InlineData("pls")]
    [InlineData("www")]
    [InlineData("github")]
    [InlineData("html")]
    [InlineData("pdf")]
    [InlineData("mp3")]
    [InlineData("gmail")]
    [InlineData("viber")]
    [InlineData("tiktok")]
    public void TechAndChatWordsStayAsTyped(string typed)
    {
        Assert.Null(_fixture.Converter.Convert(typed));
    }

    [Fact]
    public void UnknownWordsAreTransliterated()
    {
        Conversion? conversion = _fixture.Converter.Convert("kseflouzoume");
        Assert.Equal(ConversionSource.Transliteration, conversion?.Source);
        Assert.Equal("ξεφλουζουμε", conversion?.Text);
    }
}
