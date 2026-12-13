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
        Assert.Empty(KeptWordsFile.Read(FilePath)); // missing file

        KeptWordsFile.Append(FilePath, "kali");
        KeptWordsFile.Append(FilePath, " logo ");
        File.AppendAllText(FilePath, "\n# a note\n\n");

        Assert.Equal(new[] { "kali", "logo" }, KeptWordsFile.Read(FilePath));
        Assert.StartsWith("#", File.ReadAllText(FilePath));
    }
}
