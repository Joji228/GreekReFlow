using GreekFlow.Core.Layouts;

namespace GreekFlow.Tests;

/// <summary>Loads the keyboard-language word lists once for all tests in a class.</summary>
public sealed class LayoutFixture
{
    public LayoutLexicon Lexicon { get; } = LayoutLexicon.LoadEmbedded();

    public LayoutSimulator Simulator(KeyboardLanguage active, bool switchKeyboard = true, LayoutFixer? fixer = null)
    {
        fixer ??= new LayoutFixer(Lexicon, GreekKeyboard.Standard) { SwitchKeyboard = switchKeyboard };
        return new LayoutSimulator(fixer, GreekKeyboard.Standard, active);
    }
}

public class LayoutFixerTests : IClassFixture<LayoutFixture>
{
    private const KeyboardLanguage English = KeyboardLanguage.English;
    private const KeyboardLanguage Greek = KeyboardLanguage.Greek;
    private readonly LayoutFixture _fixture;

    public LayoutFixerTests(LayoutFixture fixture) => _fixture = fixture;

    [Theory]
    [InlineData("καλημέρα ")]
    [InlineData("τι κάνεις; ")]
    [InlineData("θα σε δω αύριο στο γραφείο. ")]
    [InlineData("το σπίτι μου είναι κοντά ")]           // "to" waits, then turns Greek with σπίτι
    [InlineData("να μου στείλεις το αρχείο ")]
    [InlineData("με λένε Γιώργο ")]
    [InlineData("Ευχαριστώ πολύ για όλα! ")]
    [InlineData("σ'αγαπώ ")]
    [InlineData("καλή-μέρα ")]
    [InlineData("Άννα, έλα εδώ ")]
    [InlineData("ΚΑΛΗΜΕΡΑ ")]
    [InlineData("δεν ξέρω ")]
    [InlineData("και τα λοιπά ")]
    public void GreekTypedOnTheEnglishKeyboardIsFixed(string sentence)
    {
        LayoutSimulator typing = _fixture.Simulator(English);
        typing.Type(sentence, meant: Greek);
        Assert.Equal(sentence, typing.Text);
        Assert.Equal(Greek, typing.Active); // and the keyboard is now Greek
    }

    [Theory]
    [InlineData("θα σε δω αύριο στο γραφείο. ")]
    [InlineData("το σπίτι μου είναι κοντά ")]
    [InlineData("τι ώρα θα έρθεις; ")]
    public void WithoutSwitchingTheKeyboardEveryWordIsFixed(string sentence)
    {
        LayoutSimulator typing = _fixture.Simulator(English, switchKeyboard: false);
        typing.Type(sentence, meant: Greek);
        Assert.Equal(sentence, typing.Text);
        Assert.Equal(English, typing.Active);
    }

    [Theory]
    [InlineData("hello ")]
    [InlineData("the meeting is at five, ok? ")]
    [InlineData("can you send me the file ")]
    [InlineData("to be or not to be ")]
    [InlineData("I'll see you tomorrow. ")]
    [InlineData("thanks for the update! ")]
    public void EnglishTypedOnTheGreekKeyboardIsFixed(string sentence)
    {
        LayoutSimulator typing = _fixture.Simulator(Greek);
        typing.Type(sentence, meant: English);
        Assert.Equal(sentence, typing.Text);
        Assert.Equal(English, typing.Active);
    }

    [Theory]
    [InlineData("the meeting is at five, ok? ")]
    [InlineData("to be or not to be ")]
    [InlineData("send me the den set top an to me ")]
    [InlineData("hello; world ")]
    [InlineData("password123 abc ")]
    [InlineData("Kostas and Maria ")]
    [InlineData("With Will Wilson ")]                         // Shift+W is the ΅ accent key on the Greek layout
    [InlineData("I don't think it's ok, I'm sure you'll see ")]
    [InlineData("mail me at nikos@site.com or see www.site.gr/page ")]
    [InlineData("the PM and the CEO of AP ")]
    [InlineData("The den of the house ")]
    [InlineData("as is, tow it, ski on ")]                    // ασ, τος, σκι: σ at the end, ς inside, are not Greek typing
    public void EnglishOnTheEnglishKeyboardIsLeftAlone(string sentence)
    {
        LayoutSimulator typing = _fixture.Simulator(English);
        typing.Type(sentence, meant: English);
        Assert.Equal(sentence, typing.Text);
        Assert.Equal(0, typing.Fixes);
    }

    [Theory]
    [InlineData("καλημέρα σε όλους ")]
    [InlineData("το σετ με τα εργαλεία ")]
    [InlineData("μια φορά κι έναν καιρό ")]
    [InlineData("η ΕΕ και οι ΗΠΑ ")]
    [InlineData("ναι μεν αλλά ")]
    [InlineData("ο Μιτ και ο Αλ ")]
    [InlineData("στις 3:48 το πρωί ")]
    public void GreekOnTheGreekKeyboardIsLeftAlone(string sentence)
    {
        LayoutSimulator typing = _fixture.Simulator(Greek);
        typing.Type(sentence, meant: Greek);
        Assert.Equal(sentence, typing.Text);
        Assert.Equal(0, typing.Fixes);
    }

    [Theory]
    [InlineData("I'm sure it's fine ")]
    [InlineData("To be honest, I don't know ")]
    [InlineData("An apple a day ")]
    [InlineData("Email: hello ")]                              // the colon is an accent key on the Greek layout
    [InlineData("PM me ")]
    public void EnglishOnTheGreekKeyboardIsFixed(string sentence)
    {
        LayoutSimulator typing = _fixture.Simulator(Greek);
        typing.Type(sentence, meant: English);
        Assert.Equal(sentence, typing.Text);
        Assert.Equal(English, typing.Active);
    }

    [Fact]
    public void AGuessIsTakenBackWhenTheNextWordSaysOtherwise()
    {
        LayoutSimulator typing = _fixture.Simulator(English);
        typing.Type("San ", meant: English);
        Assert.Equal("Σαν ", typing.Text);                      // σαν is far more common than "san"
        typing.Type("Francisco is nice ", meant: English);
        Assert.Equal("San Francisco is nice ", typing.Text);
        Assert.Equal(English, typing.Active);
    }

    [Fact]
    public void ATimeOnTheGreekKeyboardGetsItsColon()
    {
        LayoutSimulator typing = _fixture.Simulator(Greek);
        typing.Type("03:48 ", meant: English);
        Assert.Equal("03:48 ", typing.Text);
    }

    [Theory]
    [InlineData("Στείλε μου το report μέχρι αύριο. ")]
    [InlineData("Το email το έστειλα στον Νίκο. ")]
    [InlineData("Κλείσε ένα slot για demo την Τρίτη. ")]
    [InlineData("Ok, thanks, τα λέμε αύριο. ")]
    public void GreekWithEnglishWordsComesOutRightWhicheverKeyboardIsOn(string sentence)
    {
        foreach (KeyboardLanguage start in new[] { English, Greek })
        {
            LayoutSimulator typing = _fixture.Simulator(start);
            typing.TypeMixed(sentence);
            Assert.Equal(sentence, typing.Text);
        }
    }

    [Fact]
    public void AddressesAreLeftAsTyped()
    {
        LayoutSimulator typing = _fixture.Simulator(English);
        typing.Type("kalhm;era ", meant: English);           // fixed, and the keyboard is now Greek
        typing.Type("nikos@site.gr ", meant: English);       // typed on Greek: an address is never changed
        Assert.Equal("καλημέρα νικοσ@σιτε.γρ ", typing.Text);
    }

    [Fact]
    public void BackspaceTwiceUndoesAndRemembers()
    {
        LayoutFixer fixer = new LayoutFixer(_fixture.Lexicon, GreekKeyboard.Standard);
        string? kept = null;
        fixer.WordKeptAsTyped += word => kept = word;
        LayoutSimulator typing = _fixture.Simulator(English, fixer: fixer);

        typing.Type("kalhm;era ", meant: English);
        Assert.Equal("καλημέρα ", typing.Text);
        typing.Type("\b\b", meant: English);
        Assert.Equal("kalhm;era", typing.Text);
        Assert.Equal(English, typing.Active);
        Assert.Equal("kalhm;era", kept);

        typing.Type(" ", meant: English);
        Assert.Equal("kalhm;era ", typing.Text); // left as typed now
    }

    [Fact]
    public void DoubleShiftSwapsAWordNothingElseCaught()
    {
        LayoutSimulator typing = _fixture.Simulator(English);
        typing.Type("Tsasakow ", meant: English); // Τσασακος, a rare name without its accent: not recognised
        Assert.Equal("Tsasakow ", typing.Text);
        typing.SwapLastWord();
        Assert.Equal("Τσασακος ", typing.Text);
        Assert.Equal(Greek, typing.Active);
    }

    [Fact]
    public void EditingAWordBeforeFinishingItStillWorks()
    {
        LayoutSimulator typing = _fixture.Simulator(English);
        typing.Type("kalhm;erx\ba ", meant: English);
        Assert.Equal("καλημέρα ", typing.Text);
    }
}
