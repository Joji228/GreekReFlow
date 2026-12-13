using GreekFlow.Core;

namespace GreekFlow.Tests;

public class KeystrokeProcessorTests
{
    // A tiny stand-in for the converter, so these tests are about keyboard behaviour only.
    private static Conversion? FakeConvert(string word) => word switch
    {
        "kali" => new Conversion("καλή", ConversionSource.Dictionary),
        "nai" => new Conversion("ναι", ConversionSource.Dictionary),
        "Kalimera" => new Conversion("Καλημέρα", ConversionSource.Dictionary),
        _ => null,
    };

    private readonly KeystrokeProcessor _processor = new KeystrokeProcessor(FakeConvert);

    private void Type(string text, bool withShortcutModifier = false)
    {
        foreach (char c in text)
            Assert.Equal(KeyAction.PassThrough, _processor.Process(new KeyPress(KeyType.WordChar, c, withShortcutModifier)));
    }

    private KeyAction Press(KeyType type, char c = '\0', bool withShortcutModifier = false) =>
        _processor.Process(new KeyPress(type, c, withShortcutModifier));

    [Fact]
    public void SpaceReplacesTheWordAndRetypesTheSpace()
    {
        Type("kali");
        Assert.Equal(new KeyAction(true, 4, "καλή "), Press(KeyType.Space));
        Assert.Equal("", _processor.CurrentWord);
    }

    [Fact]
    public void EnterReplacesTheWordThenPressesEnter()
    {
        Type("nai");
        Assert.Equal(new KeyAction(true, 3, "ναι", PressEnter: true), Press(KeyType.Enter));
    }

    [Fact]
    public void OtherWordEndingKeysConvertTheWordThenReplayTheKey()
    {
        // "(kali)": the ) key is replayed rather than typed, so any keyboard layout gives its own character.
        Type("kali");
        Assert.Equal(new KeyAction(true, 4, "καλή", ReplayKey: true), Press(KeyType.WordEnd, ')'));

        Type("nai");
        Assert.Equal(new KeyAction(true, 3, "ναι", ReplayKey: true), Press(KeyType.WordEnd)); // Tab: no character
    }

    [Fact]
    public void AReplayedKeyIsDeletedByTheFirstBackspaceOfAnUndo()
    {
        Type("kali");
        Press(KeyType.WordEnd, '-');
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Backspace));                // deletes the -
        Assert.Equal(new KeyAction(true, 4, "kali"), Press(KeyType.Backspace));      // undoes the word
    }

    [Theory]
    [InlineData("s", "σ")]
    [InlineData("M", "Μ")]
    [InlineData("8", "θ")]
    [InlineData("ap", "απ")]
    public void ElisionsBeforeAnApostropheBecomeGreek(string typed, string expected)
    {
        Type(typed);
        Assert.Equal(new KeyAction(true, typed.Length, expected, ReplayKey: true), Press(KeyType.WordEnd, '\''));
    }

    [Fact]
    public void GreekQuestionMarkIsOptional()
    {
        Type("nai");
        Assert.Equal(new KeyAction(true, 3, "ναι?"), Press(KeyType.Punctuation, '?'));

        _processor.GreekQuestionMark = true;
        Type("nai");
        Assert.Equal(new KeyAction(true, 3, "ναι;"), Press(KeyType.Punctuation, '?'));

        Type("ok"); // not converted: the ? stays
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Punctuation, '?'));
    }

    [Fact]
    public void PunctuationIsSwallowedAndTypedAfterTheReplacement()
    {
        // Letting the original '.' through would put it before the injected backspaces,
        // which would then delete it and part of the word.
        Type("kali");
        Assert.Equal(new KeyAction(true, 4, "καλή."), Press(KeyType.Punctuation, '.'));
    }

    [Fact]
    public void WordsWithoutAConversionPassThrough()
    {
        Type("hello");
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Space));
    }

    [Fact]
    public void KeepsTheTypedCase()
    {
        Type("Kalimera");
        Assert.Equal(new KeyAction(true, 8, "Καλημέρα "), Press(KeyType.Space));
    }

    [Fact]
    public void BackspaceEditsTheCurrentWord()
    {
        Type("kalii");
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Backspace));
        Assert.Equal("kali", _processor.CurrentWord);
        Assert.Equal(new KeyAction(true, 4, "καλή "), Press(KeyType.Space));
    }

    [Fact]
    public void ShortcutsResetTheWord()
    {
        // Ctrl+V pastes text the hook never sees, so the letter count would be wrong.
        Type("ka");
        Press(KeyType.WordChar, 'v', withShortcutModifier: true);
        Type("li");
        Assert.Equal("li", _processor.CurrentWord);
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Space));
    }

    [Fact]
    public void ResetForgetsTheWord()
    {
        Type("kali");
        _processor.Reset(); // e.g. a mouse click moved the caret
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Space));
    }

    [Fact]
    public void NavigationKeysResetTheWord()
    {
        Type("kali");
        Press(KeyType.Other); // e.g. Left arrow
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Space));
    }

    [Fact]
    public void ModifierKeysDoNotResetTheWord()
    {
        Type("kal");
        Press(KeyType.Modifier); // Shift on its own
        Type("i");
        Assert.Equal(new KeyAction(true, 4, "καλή "), Press(KeyType.Space));
    }

    [Fact]
    public void FirstBackspaceAfterAConversionOnlyDeletesTheSpace()
    {
        // e.g. "geia " then Backspace to add a comma: must give "γεια," not undo the word.
        Type("kali");
        Press(KeyType.Space);                                            // screen: "καλή "
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Backspace));   // screen: "καλή"
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Punctuation, ',')); // screen: "καλή,"
    }

    [Fact]
    public void SecondBackspaceRestoresWhatWasTyped()
    {
        Type("kali");
        Press(KeyType.Space);                                            // screen: "καλή "
        Press(KeyType.Backspace);                                        // screen: "καλή"
        Assert.Equal(new KeyAction(true, 4, "kali"), Press(KeyType.Backspace)); // screen: "kali"
        Assert.Equal("kali", _processor.CurrentWord);

        // Finishing the restored word again leaves it as typed.
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Space));
    }

    [Fact]
    public void UndoWorksTheSameAfterPunctuation()
    {
        Type("kali");
        Press(KeyType.Punctuation, '?');                                 // screen: "καλή?"
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Backspace));   // screen: "καλή"
        Assert.Equal(new KeyAction(true, 4, "kali"), Press(KeyType.Backspace));
    }

    [Fact]
    public void EditingARestoredWordMakesItConvertibleAgain()
    {
        Type("kali");
        Press(KeyType.Space);
        Press(KeyType.Backspace);              // delete the space
        Press(KeyType.Backspace);              // undo → "kali"
        Press(KeyType.Backspace);              // "kal"
        Type("i");                             // "kali", edited
        Assert.Equal(new KeyAction(true, 4, "καλή "), Press(KeyType.Space));
    }

    [Fact]
    public void UndoIsOnlyAvailableImmediately()
    {
        Type("kali");
        Press(KeyType.Space);
        Type("x");
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Backspace));
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Backspace));
        Assert.Equal("", _processor.CurrentWord);
    }

    [Fact]
    public void NoUndoAfterEnter()
    {
        // In chat apps Enter may already have sent the message.
        Type("nai");
        Press(KeyType.Enter);
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Backspace));
        Assert.Equal(KeyAction.PassThrough, Press(KeyType.Backspace));
    }

    [Fact]
    public void WorksWithTheRealConverter()
    {
        KeystrokeProcessor processor = new KeystrokeProcessor(GreeklishConverter.LoadEmbedded());
        foreach (char c in "loipon") processor.Process(new KeyPress(KeyType.WordChar, c));
        Assert.Equal(new KeyAction(true, 6, "λοιπόν "), processor.Process(new KeyPress(KeyType.Space)));
    }
}
