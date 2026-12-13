using System.Diagnostics;
using System.Text;
using GreekFlow.Core;
using Xunit.Abstractions;

namespace GreekFlow.Tests;

/// <summary>
/// Takes the most common Greek words, writes each one in Greeklish, and checks that GreekFlow
/// turns it back into the same word, accents included.
/// </summary>
/// <remarks>
/// 100% is impossible: some words are written identically in Greeklish (πότε/ποτέ, πως/πώς),
/// and in the phonetic style η, ι, υ, ει and οι all become "i". The thresholds guard against
/// regressions; run with "--logger console;verbosity=detailed" to see the numbers and misses.
/// </remarks>
public class AccuracyBenchmark : IClassFixture<ConverterFixture>
{
    private const int WordCount = 3000;

    private readonly ConverterFixture _fixture;
    private readonly ITestOutputHelper _output;

    public AccuracyBenchmark(ConverterFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    [Theory]
    [InlineData(GreeklishWriter.Style.Phonetic, 0.89)]      // 90.9% at the time of writing (76.6% before frequency ranking)
    [InlineData(GreeklishWriter.Style.Orthographic, 0.94)]  // 95.6% at the time of writing (77.8% before frequency ranking)
    public void MostCommonWordsRoundTrip(GreeklishWriter.Style style, double minimumAccuracy)
    {
        int total = 0, correct = 0;
        List<string> misses = new List<string>();
        Stopwatch stopwatch = Stopwatch.StartNew();

        foreach (string word in MostCommonWords(WordCount, _fixture.Converter))
        {
            string? typed = GreeklishWriter.Write(word, style);
            if (typed == null) continue;

            total++;
            string? result = _fixture.Convert(typed);
            if (result == word) correct++;
            else misses.Add($"{typed} → {result ?? "(left as typed)"}, expected {word}");
        }

        stopwatch.Stop();
        double accuracy = (double)correct / total;
        _output.WriteLine($"{style}: {correct}/{total} = {accuracy:P1}, {stopwatch.Elapsed.TotalMilliseconds / total:F3} ms per word");
        foreach (string miss in misses.Take(60)) _output.WriteLine("  " + miss);

        Assert.True(accuracy >= minimumAccuracy, $"{style} accuracy {accuracy:P1} is below {minimumAccuracy:P0}");
    }

    [Fact]
    public void ConversionIsFastEnoughForAKeyboardHook()
    {
        // Windows silently removes a low-level keyboard hook that takes too long (about 300 ms by default
        // on Windows 10+), so a single word must convert in a few milliseconds even in the worst case.
        string[] slowInputs = { "vvvvvvvvvvvvvvvvvvvv", "xdbuxdbuxdbuxdbuxdbu", "panepisthmiakoterwn", "kalhmera" };
        foreach (string input in slowInputs)
        {
            _fixture.Convert(input); // warm up
            // Best of five, so a garbage collection or other tests running in parallel can't fail it.
            double best = double.MaxValue;
            for (int run = 0; run < 5; run++)
            {
                Stopwatch stopwatch = Stopwatch.StartNew();
                _fixture.Convert(input);
                best = Math.Min(best, stopwatch.Elapsed.TotalMilliseconds);
            }
            _output.WriteLine($"{input}: {best:F2} ms");
            Assert.True(best < 50, $"{input} took {best} ms");
        }
    }

    // Names and other capitalized words ("Τζακ", "Αθήνα") are left out: their counts are only there to rank them.
    private static IEnumerable<string> MostCommonWords(int count, GreeklishConverter converter)
    {
        using Stream stream = typeof(GreeklishConverter).Assembly.GetManifestResourceStream("GreekFlow.Core.el_freq.txt")!;
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
        string? line;
        int returned = 0;
        while (returned < count && (line = reader.ReadLine()) != null)
        {
            string word = line.Split(' ')[0];
            if (word.Length < 2 || !converter.IsDictionaryWord(word)) continue;
            returned++;
            yield return word;
        }
    }
}
