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

    [Fact]
    public void UndoingAConversionReportsTheTypedWord()
    {
        List<string> undone = new List<string>();
        KeystrokeProcessor processor = new KeystrokeProcessor(w => w == "kali" ? new Conversion("καλή", ConversionSource.Dictionary) : null);
        processor.ConversionUndone += undone.Add;

        foreach (char c in "kali") processor.Process(new KeyPress(KeyType.WordChar, c));
        processor.Process(new KeyPress(KeyType.Space));
        processor.Process(new KeyPress(KeyType.Backspace));

        Assert.Equal(new[] { "kali" }, undone);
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
}
