using GreekFlow.Core;

namespace GreekFlow.Tests;

public class KeptWordsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "greekflow-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_folder, "kept-words.txt");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void KeptWordsAreLeftAsTyped()
    {
        GreeklishConverter converter = GreeklishConverter.LoadEmbedded();
        Assert.Equal("καλημέρα", converter.Convert("kalimera")?.Text);

        converter.KeepAsTyped("kalimera");

        Assert.Null(converter.Convert("kalimera"));
        Assert.Null(converter.Convert("Kalimera")); // case-insensitive
        Assert.Equal("λοιπόν", converter.Convert("loipon")?.Text);
    }

    private static (KeystrokeProcessor Processor, List<string> Kept) NewProcessor()
    {
        List<string> kept = new List<string>();
        KeystrokeProcessor processor = new KeystrokeProcessor(w => w == "kali" ? new Conversion("καλή", ConversionSource.Dictionary) : null);
        processor.WordKeptAsTyped += kept.Add;
        return (processor, kept);
    }

    private static void Keys(KeystrokeProcessor processor, string text)
    {
        // '_' stands for Space, '<' for Backspace, ',' for a comma; letters are typed.
        foreach (char c in text)
        {
            KeyPress key = c switch
            {
                '_' => new KeyPress(KeyType.Space, ' '),
                '<' => new KeyPress(KeyType.Backspace),
                ',' => new KeyPress(KeyType.Punctuation, ','),
                _ => new KeyPress(KeyType.WordChar, c),
            };
            processor.Process(key);
        }
    }

    [Fact]
    public void AWordIsRememberedWhenTheRestoredWordIsFinishedUnchanged()
    {
        var (processor, kept) = NewProcessor();
        Keys(processor, "kali_<<_");   // convert, delete space, undo, finish as typed
        Assert.Equal(new[] { "kali" }, kept);
    }

    [Fact]
    public void WithUndoOffBackspaceOnlyDeletesAndNothingIsRemembered()
    {
        var (processor, kept) = NewProcessor();
        processor.UndoAndKeepWords = false;
        Keys(processor, "kali_<");                                          // convert, delete the space
        Assert.False(processor.Process(new KeyPress(KeyType.Backspace)).Swallow); // an ordinary Backspace
        Keys(processor, "_");
        Assert.Empty(kept);
    }

    [Theory]
    [InlineData("kali_<,")]       // deleted the space to add a comma
    [InlineData("kali_<<")]       // undid, but did not finish the word yet
    [InlineData("kali_<<<i_")]    // undid, then edited the word
    [InlineData("kali_")]         // no undo at all
    public void NothingIsRememberedWithoutAClearUndo(string keys)
    {
        var (processor, kept) = NewProcessor();
        Keys(processor, keys);
        Assert.Empty(kept);
    }

    [Fact]
    public void FileRoundTripsWordsAndIgnoresComments()
    {
        Assert.Empty(UserListFile.Read(FilePath)); // missing file

        UserListFile.Append(FilePath, "kali", UserListFile.KeptWordsHeader);
        UserListFile.Append(FilePath, " logo ", UserListFile.KeptWordsHeader);
        File.AppendAllText(FilePath, "\n# a note\n\n");

        Assert.Equal(new[] { "kali", "logo" }, UserListFile.Read(FilePath));
        Assert.StartsWith("#", File.ReadAllText(FilePath));
    }

    [Fact]
    public void ExcludedAppsMatchWithOrWithoutExeAndReloadWhenEdited()
    {
        ExcludedApps apps = new ExcludedApps(FilePath);
        Assert.False(apps.Contains("Code")); // no file yet

        UserListFile.EnsureExists(FilePath, UserListFile.ExcludedAppsHeader);
        Assert.False(apps.Contains("WindowsTerminal")); // header examples are comments

        File.AppendAllText(FilePath, "code.exe\nKeePassXC\n");
        File.SetLastWriteTimeUtc(FilePath, DateTime.UtcNow.AddSeconds(5));
        Assert.True(apps.Contains("Code"));
        Assert.True(apps.Contains("keepassxc.exe"));
        Assert.False(apps.Contains("notepad"));
    }

    [Fact]
    public void RemovingAnAppKeepsCommentsAndOtherApps()
    {
        UserListFile.EnsureExists(FilePath, UserListFile.ExcludedAppsHeader);
        UserListFile.Append(FilePath, "Code.exe", UserListFile.ExcludedAppsHeader);
        UserListFile.Append(FilePath, "KeePassXC", UserListFile.ExcludedAppsHeader);

        UserListFile.Remove(FilePath, "code");

        Assert.Equal(new[] { "KeePassXC" }, UserListFile.Read(FilePath));
        Assert.StartsWith("#", File.ReadAllText(FilePath));
    }

    [Fact]
    public void EditedKeptWordsReplaceTheOldOnes()
    {
        GreeklishConverter converter = GreeklishConverter.LoadEmbedded();
        converter.KeepAsTyped("kalimera");
        Assert.Null(converter.Convert("kalimera"));

        converter.ReplaceKeptWords(new[] { "nai" });

        Assert.Equal("καλημέρα", converter.Convert("kalimera")?.Text);
        Assert.Null(converter.Convert("nai"));
    }
}
