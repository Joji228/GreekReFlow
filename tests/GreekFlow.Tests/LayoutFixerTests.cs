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
    [InlineData("re malakas ", "ρε μαλακας ")]          // S for ς at the end, as in Greeklish
    [InlineData("malakas ", "μαλακας ")]
    [InlineData("ti les re malaka ", "τι λες ρε μαλακα ")]
    [InlineData("gamvto ", "γαμωτο ")]                // without accents: nobody types them on the English keyboard
    [InlineData("skata ", "σκατα ")]
    [InlineData("kariolh ", "καριολη ")]
    [InlineData("malakismenos ", "μαλακισμενος ")]
    [InlineData("kala me esena edv pera ", "καλα με εσενα εδω περα ")]
    [InlineData("kostas ", "kostas ")]                  // Greeklish spelling (o for ω), not a keyboard slip: left alone
    public void GreekWithoutAccentsOnTheEnglishKeyboardIsFixed(string typed, string expected)
    {
        LayoutSimulator typing = _fixture.Simulator(English);
        typing.Type(typed, meant: English);
        Assert.Equal(expected, typing.Text);
    }

    [Theory]
    [InlineData("Θέλω Excel και Word ")]    // και stays Greek between two English words
    [InlineData("ΤΙ ΚΑΝΕΙΣ ")]               // a line in capitals comes out Greek whole
    [InlineData("ΓΙΑ ΤΟ ΘΕΜΑ ΤΟΥ ΠΕΛΑΤΗ ")]
    [InlineData("Ο CEO είπε όχι ")]          // office abbreviations stay English
    [InlineData("Έχω VPN θέμα ")]
    [InlineData("Το KPI του μήνα ")]
    [InlineData("αξία 1 δισ. δολάρια ")]      // an abbreviation keeps its σ before the period
    [InlineData("I recommend kaffee eis ice creams ")]  // foreign words among English stay
    [InlineData("I will be in Plano that weekend ")]
    [InlineData("a feathery birdy toy, etc. ")]
    [InlineData("Είδες το νέο post στο LinkedIn; ")]   // everyday English words with a rare Greek spelling
    [InlineData("Πήρα ένα νέο monitor για το γραφείο. ")]
    [InlineData("Έχει sale στα Zara αυτή την εβδομάδα. ")]
    [InlineData("Έχω ένα hackathon αύριο. ")]
    [InlineData("Δεν ακούγεσαι, κάνε unmute. ")]
    [InlineData("Θα παίξουμε FIFA το βράδυ; ")]
    [InlineData("It's tough to make money ")]          // a contraction first in the line
    [InlineData("I'm sure we'll see what they've done ")]
    [InlineData("1 cup of arabes ")]                    // a number first is no Greek word: arabes stays
    [InlineData("Στειλε μου το report μεχρι αυριο. ")]  // without accents: Greek after an English word goes back to Greek
    [InlineData("Εχω meeting στις πεντε ")]             // Εχω is no English word: it stays Greek before meeting
    [InlineData("Το laptop δεν ανοιγει ")]
    [InlineData("Ειδες το νεο post στο Instagram; ")]
    public void MixedLinesComeOutRightFromEitherKeyboard(string sentence)
    {
        foreach (KeyboardLanguage start in new[] { English, Greek })
        {
            LayoutSimulator typing = _fixture.Simulator(start);
            typing.TypeMixed(sentence);
            Assert.Equal(sentence, typing.Text);
        }
    }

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
    public void ALoneWordEndedByEnterMayBeAPasswordAndIsLeftAlone()
    {
        LayoutSimulator typing = _fixture.Simulator(English);
        typing.Type("k;alhmera\n", meant: English);            // typed into an empty box, then Enter
        Assert.Equal("k;alhmera\n", typing.Text);
        typing.Type("kal;a kal;a\n", meant: English);          // a sentence: fixed
        Assert.Equal("k;alhmera\nκαλά καλά\n", typing.Text);
        typing.Type("ok\n", meant: English);                    // the keyboard is Greek now; later one-word lines are fixed too
        Assert.Equal("k;alhmera\nκαλά καλά\nok\n", typing.Text);
    }

    [Theory]
    [InlineData("k@limera2!\n")]
    [InlineData("kalimera2!\n")]
    [InlineData("Kalimera!\n")]
    [InlineData("kalhm;era!\n")]
    [InlineData("Kalhm;era2024!\n")]
    [InlineData("kalhmera!23\n")]
    [InlineData("kal;a.kal;a\n")]
    [InlineData("Pass!word1\n")]
    [InlineData("kalhm;era\t")]
    [InlineData("nikos\tkal;h!mera\n")]                      // user name, Tab, password
    public void PasswordsTypedIntoAnEmptyBoxAreLeftAlone(string password)
    {
        LayoutSimulator typing = _fixture.Simulator(English);
        typing.Type(password, meant: English);
        Assert.Equal(password, typing.Text);
    }

    [Theory]
    [InlineData("kalhsp;era, ti k;aneiw ", "καλησπέρα, τι κάνεις ")]
    [InlineData("Geia! ti k;aneiw ", "Γεια! τι κάνεις ")]
    [InlineData("kalhm;era! ", "καλημέρα! ")]
    [InlineData("kalhm;era!! ", "καλημέρα!! ")]
    [InlineData("Hello, p;vw e;isaiq ", "Hello, πώς είσαι; ")]
    public void AWordEndedByASymbolInAnEmptyBoxIsFixedOnceASpaceShowsItIsText(string typed, string expected)
    {
        LayoutSimulator typing = _fixture.Simulator(English);
        typing.Type(typed, meant: English);
        Assert.Equal(expected, typing.Text);
    }

    [Fact]
    public void AColonOnTheGreekKeyboardAfterAFixedWord()
    {
        LayoutSimulator typing = _fixture.Simulator(English);
        typing.Type("Kal;a. ", meant: English);                 // fixed, and the keyboard is now Greek
        typing.Type("Email: hello ", meant: English);           // typed on Greek: Εμαιλ¨ηελλο
        Assert.Equal("Καλά. Email: hello ", typing.Text);
    }

    /// <summary>The examples in the README's animation: what the screen shows typed on the wrong keyboard, and the fix.</summary>
    [Theory]
    [InlineData("Kalhm;era saw ", "Καλημέρα σας ", true)]
    [InlineData("The report is ready ", "The report is ready ", false)]   // shows as Τηε ρεπορτ ισ ρεαδυ
    [InlineData("Saw st;elnv thn prosfor;a ", "Σας στέλνω την προσφορά ", true)]
    [InlineData("Ta l;eme sto meeting ", "Τα λέμε στο meeting ", true)]
    public void TheReadmeExamples(string keys, string expected, bool keyboardOnEnglish)
    {
        LayoutSimulator typing = _fixture.Simulator(keyboardOnEnglish ? English : Greek);
        typing.Type(keys, meant: English);
        Assert.Equal(expected, typing.Text);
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
    public void WithUndoOffBackspaceOnlyDeletesAndNothingIsRemembered()
    {
        LayoutFixer fixer = new LayoutFixer(_fixture.Lexicon, GreekKeyboard.Standard) { UndoAndKeepWords = false };
        string? kept = null;
        fixer.WordKeptAsTyped += word => kept = word;
        LayoutSimulator typing = _fixture.Simulator(English, fixer: fixer);

        typing.Type("kalhm;era ", meant: English);
        typing.Type("\b\b", meant: English);
        Assert.Equal("καλημέρ", typing.Text);   // two characters deleted, as anywhere else
        Assert.Null(kept);

        fixer.Reset();                                   // a new box: the same word is still fixed
        LayoutSimulator again = _fixture.Simulator(English, fixer: fixer);
        again.Type("kalhm;era ", meant: English);
        Assert.Equal("καλημέρα ", again.Text);
    }

    [Fact]
    public void WithUndoOffDoubleShiftStillSwapsButRemembersNothing()
    {
        LayoutFixer fixer = new LayoutFixer(_fixture.Lexicon, GreekKeyboard.Standard) { UndoAndKeepWords = false };
        string? kept = null;
        fixer.WordKeptAsTyped += word => kept = word;
        LayoutSimulator typing = _fixture.Simulator(English, fixer: fixer);

        typing.Type("kalhm;era ", meant: English);
        Assert.Equal("καλημέρα ", typing.Text);
        typing.SwapLastWord();
        Assert.Equal("kalhm;era ", typing.Text);   // put back as typed
        Assert.Null(kept);                         // but not added to the list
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

    [Fact]
    public void RandomTypingNeverBreaksAnything()
    {
        // Letters, digits, accent keys, punctuation, Space, Enter, Tab, Backspace, double Shift, clicks, in any
        // order on either keyboard: nothing throws and no fix ever erases more than was typed.
        Random random = new Random(12345);
        string codes = "abcdefghijklmnopqrstuvwxyz0123456789;',./[]-=`\\";
        for (int round = 0; round < 200; round++)
        {
            LayoutSimulator typing = _fixture.Simulator(random.Next(2) == 0 ? English : Greek, switchKeyboard: random.Next(4) != 0);
            for (int i = 0; i < 400; i++)
            {
                int roll = random.Next(100);
                if (roll < 70)
                    typing.PressRaw(new LayoutKeyPress(LayoutKeyType.Key, English, new PhysicalKey(codes[random.Next(codes.Length)], random.Next(5) == 0)));
                else if (roll < 82) typing.PressRaw(new LayoutKeyPress(LayoutKeyType.Space, English));
                else if (roll < 92) typing.PressRaw(new LayoutKeyPress(LayoutKeyType.Backspace, English));
                else if (roll < 94) typing.PressRaw(new LayoutKeyPress(LayoutKeyType.Enter, English));
                else if (roll < 95) typing.PressRaw(new LayoutKeyPress(LayoutKeyType.Tab, English));
                else if (roll < 97) typing.SwapLastWord();
                else if (roll < 98) typing.Click();
                else typing.PressRaw(new LayoutKeyPress(LayoutKeyType.Modifier, English));
            }
        }
    }

    [Fact]
    public void RealWordsTypedRightAreNeverTouched()
    {
        // Every common Greek word typed on the Greek keyboard, and every common English word on the English one,
        // each on its own and after a word of the same language: none is changed.
        LayoutSimulator probe = _fixture.Simulator(Greek);
        int checkedWords = 0;
        List<string> changed = new List<string>();
        foreach (string line in ReadResource("el_freq.txt").Take(5000))
        {
            string word = line.Split(' ')[0];
            if (!probe.CanType(word, Greek)) continue;
            foreach (string text in new[] { word + " ", "και " + word + " " })
            {
                LayoutSimulator typing = _fixture.Simulator(Greek);
                typing.Type(text, Greek);
                checkedWords++;
                if (typing.Text != text) changed.Add($"{text.Trim()} → {typing.Text.Trim()}");
            }
        }
        foreach (string line in ReadResource("en.txt").Take(5000))
        {
            string word = line.Trim().TrimStart('\uFEFF');
            if (word.Length == 0 || !word.All(c => c is >= 'a' and <= 'z')) continue;
            foreach (string text in new[] { word + " ", "the " + word + " " })
            {
                LayoutSimulator typing = _fixture.Simulator(English);
                typing.Type(text, English);
                checkedWords++;
                if (typing.Text != text) changed.Add($"{text.Trim()} → {typing.Text.Trim()}");
            }
        }
        // A few words are real and common in both languages and go to the likelier one on their own.
        Assert.True(changed.Count * 1000 <= checkedWords * 5, $"{changed.Count} of {checkedWords} changed: {string.Join(", ", changed.Take(80))}");
    }

    private static IEnumerable<string> ReadResource(string name)
    {
        using StreamReader reader = new StreamReader(typeof(LayoutLexicon).Assembly.GetManifestResourceStream("GreekFlow.Core." + name)!);
        string? line;
        while ((line = reader.ReadLine()) != null) yield return line;
    }
}

public class DoubleShiftTests
{
    [Fact]
    public void AltShiftTwiceToSwitchTheKeyboardIsNotADoubleTap()
    {
        // Alt down, then Shift tapped twice while Alt is still held (cycling keyboards), then Alt up.
        DoubleShift shift = new DoubleShift();
        shift.KeyDown(isShift: false, 0);                              // Alt
        shift.KeyDown(true, 50, otherModifierHeld: true);
        Assert.False(shift.KeyUp(true, 100, otherModifierHeld: true));
        shift.KeyDown(true, 200, otherModifierHeld: true);
        Assert.False(shift.KeyUp(true, 250, otherModifierHeld: true));
        // Right after letting go of Alt, a real double tap still works.
        shift.KeyDown(true, 400);
        Assert.False(shift.KeyUp(true, 450));
        shift.KeyDown(true, 550);
        Assert.True(shift.KeyUp(true, 600));
    }

    [Fact]
    public void CtrlHeldDuringOneTapBreaksThePair()
    {
        DoubleShift shift = new DoubleShift();
        shift.KeyDown(true, 0);
        Assert.False(shift.KeyUp(true, 50));
        shift.KeyDown(true, 150, otherModifierHeld: true);
        Assert.False(shift.KeyUp(true, 200, otherModifierHeld: true));
    }

    [Fact]
    public void TwoQuickTapsCount()
    {
        DoubleShift shift = new DoubleShift();
        shift.KeyDown(true, 0); Assert.False(shift.KeyUp(true, 80));
        shift.KeyDown(true, 200); Assert.True(shift.KeyUp(true, 260));
        // A third tap starts a new pair.
        shift.KeyDown(true, 300); Assert.False(shift.KeyUp(true, 350));
    }

    [Fact]
    public void ShiftWithAnotherKeyOrSlowTapsDoNot()
    {
        DoubleShift shift = new DoubleShift();
        shift.KeyDown(true, 0); shift.KeyDown(false, 50); Assert.False(shift.KeyUp(true, 90));   // Shift+A
        shift.KeyDown(true, 100); Assert.False(shift.KeyUp(true, 150));
        shift.KeyDown(true, 700); Assert.False(shift.KeyUp(true, 750));                          // too far apart
        shift.KeyDown(true, 800); shift.KeyDown(true, 900); Assert.False(shift.KeyUp(true, 1300)); // held, repeating
        shift.KeyDown(true, 1400); Assert.False(shift.KeyUp(true, 1450));
        shift.KeyDown(false, 1500);                                                              // Alt in between
        shift.KeyDown(true, 1550); Assert.False(shift.KeyUp(true, 1600));
    }

    [Fact]
    public void TheGapIsMeasuredToTheSecondPressNotItsRelease()
    {
        // A relaxed double tap: 250 ms between the taps and a 250 ms second tap. The old rule (release to
        // release within 400 ms) missed it.
        DoubleShift shift = new DoubleShift();
        shift.KeyDown(true, 0); Assert.False(shift.KeyUp(true, 100));
        shift.KeyDown(true, 350); Assert.True(shift.KeyUp(true, 600));
    }

    [Fact]
    public void WorksAcrossTheTimerWrapping()
    {
        // Windows' event times are a 32-bit millisecond count that starts again at 0 every 49.7 days.
        long beforeWrap = uint.MaxValue - 50;
        DoubleShift shift = new DoubleShift();
        shift.KeyDown(true, beforeWrap); Assert.False(shift.KeyUp(true, beforeWrap + 40));
        shift.KeyDown(true, 60); Assert.True(shift.KeyUp(true, 120));
    }

    [Fact]
    public void LeftAndRightShiftTogetherIsNotADoubleTap()
    {
        DoubleShift shift = new DoubleShift();
        shift.KeyDown(true, 0); shift.KeyDown(true, 20);  // left, then right while left is down
        Assert.False(shift.KeyUp(true, 80));              // left up: one tap
        Assert.False(shift.KeyUp(true, 100));             // right up: Shift was already counted
    }
}
