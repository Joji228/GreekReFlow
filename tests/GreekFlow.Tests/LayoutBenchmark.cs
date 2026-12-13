using System.Diagnostics;
using System.Text;
using GreekFlow.Core.Layouts;
using Xunit.Abstractions;

namespace GreekFlow.Tests;

/// <summary>
/// Types whole sentences with the wrong keyboard on (and the right one, to catch false fixes) and
/// counts how many come out exactly right. Run with "--logger console;verbosity=detailed" for numbers.
/// Set GREEKFLOW_CORPUS to a folder with Universal Dependencies .conllu files to also run thousands
/// of real sentences (el_gdt-*, en_ewt-*); they are not in the repository because of their licenses.
/// </summary>
public class LayoutBenchmark : IClassFixture<LayoutFixture>
{
    private const KeyboardLanguage English = KeyboardLanguage.English;
    private const KeyboardLanguage Greek = KeyboardLanguage.Greek;
    private readonly LayoutFixture _fixture;
    private readonly ITestOutputHelper _output;

    public LayoutBenchmark(LayoutFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    public static readonly string[] EverydayGreek =
    {
        "Καλημέρα, τι κάνεις;", "Θα σε πάρω τηλέφωνο σε λίγο.", "Μπορείς να μου στείλεις το αρχείο;",
        "Η συνάντηση μεταφέρθηκε για αύριο το πρωί.", "Ευχαριστώ πολύ, τα λέμε μετά.", "Δεν έχω χρόνο σήμερα, ίσως αύριο.",
        "Πού είσαι; Σε περιμένουμε.", "Έφτασα στο γραφείο.", "Θέλεις να φάμε μαζί το μεσημέρι;",
        "Το πρόγραμμα δεν δουλεύει σωστά.", "Έχουμε πρόβλημα με τον εκτυπωτή.", "Στείλε μου τα στοιχεία του πελάτη.",
        "Η τιμή είναι πολύ καλή.", "Θα το κοιτάξω και θα σου πω.", "Συγγνώμη για την καθυστέρηση.",
        "Όλα καλά, μην ανησυχείς.", "Πότε τελειώνεις τη δουλειά;", "Καλό Σαββατοκύριακο σε όλους!",
        "Χρόνια πολλά και να είσαι πάντα καλά.", "Το αυτοκίνητο είναι στο συνεργείο.", "Μίλησα με τον διευθυντή και συμφώνησε.",
        "Χρειάζομαι βοήθεια με την αναφορά.", "Πόσο κοστίζει η καινούργια έκδοση;", "Δεν μπορώ να ανοίξω τον υπολογιστή.",
        "Η Μαρία είναι σε άδεια αυτή την εβδομάδα.", "Ο Νίκος θα έρθει στις δέκα.", "Να θυμηθείς να πάρεις τα κλειδιά.",
        "Καλή επιτυχία στην παρουσίαση!", "Το τηλέφωνό μου έκλεισε.", "Θα αργήσω λίγο, έχει κίνηση.",
        "Ναι, συμφωνώ απόλυτα.", "Όχι ακόμα, θα σου πω σε λίγο.", "Τι ώρα ξεκινάει η σύσκεψη;",
        "Μου αρέσει πολύ η ιδέα σου.", "Πρέπει να το τελειώσουμε μέχρι την Παρασκευή.", "Έλα να πιούμε έναν καφέ.",
        "Καληνύχτα και καλή ξεκούραση.", "Τα έγγραφα είναι στο ντουλάπι.", "Μην ξεχάσεις την υπογραφή.",
        "Το λογιστήριο ζήτησε τα τιμολόγια.", "Ο πελάτης δεν απάντησε ακόμα.", "Η παραγγελία θα φτάσει την Τρίτη.",
        "Είναι κανείς στο γραφείο;", "Το έκανα όπως μου είπες.", "Σου έστειλα μήνυμα χθες το βράδυ.",
        "Με συγχωρείς, δεν το είδα.", "Πάμε για φαγητό;", "Αύριο έχω ρεπό.",
        "Το διαβατήριό μου λήγει τον Μάιο.", "Τα λέμε τη Δευτέρα.", "Ποιος έχει τα κλειδιά της αποθήκης;",
        "Πρόσεχε, ο δρόμος είναι κλειστός.", "Έχεις δίκιο, έκανα λάθος.", "Θα ήθελα να κλείσω ένα ραντεβού.",
        "Η μητέρα μου είναι στο νοσοκομείο.", "Το παιδί έχει πυρετό σήμερα.", "Να έχεις μια όμορφη μέρα!",
        "Τελικά πήραμε την άδεια.", "Μπράβο, πολύ καλή δουλειά!", "Το σπίτι μας είναι κοντά στη θάλασσα.",
    };

    public static readonly string[] EverydayEnglish =
    {
        "Good morning, how are you?", "I'll call you in a few minutes.", "Can you send me the file?",
        "The meeting was moved to tomorrow morning.", "Thanks a lot, talk to you later.", "I don't have time today, maybe tomorrow.",
        "Where are you? We are waiting.", "The program is not working properly.", "We have a problem with the printer.",
        "Send me the client details please.", "The price is very good.", "I will check it and let you know.",
        "Sorry for the delay.", "Everything is fine, don't worry.", "When do you finish work?",
        "Have a nice weekend everyone!", "I need help with the report.", "How much does the new version cost?",
        "Maria is on leave this week.", "Don't forget to bring the keys.", "Good luck with the presentation!",
        "My phone died.", "I will be a bit late, there is traffic.", "Yes, I totally agree.",
        "Not yet, I will tell you soon.", "What time does the call start?", "I really like your idea.",
        "We must finish it by Friday.", "Let me know if you need anything.", "The invoice is attached to this email.",
        "Please update the spreadsheet before noon.", "The server is down again.", "I set up the new laptop for Nick.",
        "Can we move the call to two?", "To be honest, I am not sure.", "Me and Kostas will be there.",
        "An apple a day keeps the doctor away.", "Top priority for this sprint is the login page.", "The den of the house is very cozy.",
        "Ok, see you at the office.",
    };

    /// <summary>Greek with English work words in it, as people write at work.</summary>
    public static readonly string[] MixedSentences =
    {
        "Στείλε μου το report μέχρι αύριο.", "Έχουμε meeting στις δέκα.", "Το email το έστειλα στον Νίκο.",
        "Κάνε μου ένα forward το αρχείο.", "Ο server έπεσε πάλι.", "Θα σου κάνω share το link.",
        "Το deadline είναι την Παρασκευή.", "Έκανα update στα Windows και κόλλησε.", "Πάτα το OK και μετά Save.",
        "Άνοιξε το Excel και κάνε copy paste τα νούμερα.", "Το laptop δεν ανοίγει.", "Είμαι στο Teams, έλα.",
        "Κάνε restart τον υπολογιστή.", "Το project πάει καλά.", "Έχω call με τον πελάτη στις τρεις.",
        "Ok, thanks, τα λέμε αύριο.", "Θα το ανεβάσω στο Drive.", "Ποιο είναι το username σου;",
        "Ο manager είπε ότι είναι εντάξει.", "Έστειλα το invoice στο λογιστήριο.", "Βάλε με στο cc.",
        "Το Outlook δεν συγχρονίζει.", "Κλείσε ένα slot για demo την Τρίτη.", "Τσέκαρε το ticket που άνοιξα.",
    };

    private sealed record Score(string Name, int Sentences, int Exact, int Words, int WordsRight, List<string> Misses, Dictionary<string, int> WordErrors)
    {
        public double SentenceRate => Sentences == 0 ? 1 : (double)Exact / Sentences;
        public double WordRate => Words == 0 ? 1 : (double)WordsRight / Words;
        public override string ToString() => $"{Name}: {Exact}/{Sentences} sentences exact ({SentenceRate:P1}), words {WordRate:P2}";
    }

    /// <summary>Types each sentence on <paramref name="active"/> meaning <paramref name="meant"/>; the result should be the sentence.</summary>
    private Score Run(string name, IEnumerable<string> sentences, KeyboardLanguage active, KeyboardLanguage meant, bool switchKeyboard = true)
    {
        int count = 0, exact = 0, words = 0, wordsRight = 0;
        List<string> misses = new List<string>();
        Dictionary<string, int> wordErrors = new Dictionary<string, int>();
        LayoutFixer fixer = new LayoutFixer(_fixture.Lexicon, GreekKeyboard.Standard) { SwitchKeyboard = switchKeyboard };
        foreach (string sentence in sentences)
        {
            LayoutSimulator typing = _fixture.Simulator(active, fixer: fixer);
            if (!typing.CanType(sentence, meant)) continue;
            fixer.Reset();
            typing.Type(sentence + " ", meant);
            string got = typing.Text.TrimEnd(' ');
            count++;
            string[] want = sentence.Split(' ');
            string[] have = got.Split(' ');
            words += want.Length;
            for (int i = 0; i < want.Length && i < have.Length; i++)
            {
                if (want[i] == have[i]) wordsRight++;
                else if (want.Length == have.Length)
                {
                    string key = $"{want[i]} → {have[i]}";
                    wordErrors[key] = wordErrors.GetValueOrDefault(key) + 1;
                }
            }
            if (got == sentence) exact++;
            else misses.Add($"{sentence}  →  {got}");
        }
        return new Score(name, count, exact, words, wordsRight, misses, wordErrors);
    }

    /// <summary>Types each sentence word by word in the language of the word, starting on <paramref name="active"/>.</summary>
    private Score RunMixed(string name, IEnumerable<string> sentences, KeyboardLanguage active)
    {
        int count = 0, exact = 0, words = 0, wordsRight = 0;
        List<string> misses = new List<string>();
        Dictionary<string, int> wordErrors = new Dictionary<string, int>();
        LayoutFixer fixer = new LayoutFixer(_fixture.Lexicon, GreekKeyboard.Standard);
        foreach (string sentence in sentences)
        {
            LayoutSimulator typing = _fixture.Simulator(active, fixer: fixer);
            if (!typing.CanTypeMixed(sentence)) continue;
            fixer.Reset();
            typing.TypeMixed(sentence + " ");
            string got = typing.Text.TrimEnd(' ');
            count++;
            string[] want = sentence.Split(' ');
            string[] have = got.Split(' ');
            words += want.Length;
            for (int i = 0; i < want.Length && i < have.Length; i++)
            {
                if (want[i] == have[i]) wordsRight++;
                else if (want.Length == have.Length) wordErrors[$"{want[i]} → {have[i]}"] = wordErrors.GetValueOrDefault($"{want[i]} → {have[i]}") + 1;
            }
            if (got == sentence) exact++;
            else misses.Add($"{sentence}  →  {got}");
        }
        return new Score(name, count, exact, words, wordsRight, misses, wordErrors);
    }

    /// <summary>
    /// A chat: Greek and English messages one after the other, each ended with Enter, typed without ever
    /// switching the keyboard by hand. The keyboard stays wherever the last message left it.
    /// </summary>
    private Score RunConversation(string name, IReadOnlyList<string> greek, IReadOnlyList<string> english, KeyboardLanguage active)
    {
        LayoutFixer fixer = new LayoutFixer(_fixture.Lexicon, GreekKeyboard.Standard);
        LayoutSimulator typing = _fixture.Simulator(active, fixer: fixer);
        List<string> messages = new List<string>();
        Random random = new Random(7);
        int g = 0, e = 0;
        while (g < greek.Count || e < english.Count)
        {
            bool takeGreek = e >= english.Count || (g < greek.Count && random.Next(2) == 0);
            string message = takeGreek ? greek[g++] : english[e++];
            if (!typing.CanTypeMixed(message)) continue;
            messages.Add(message);
            typing.TypeMixed(message + "\n");
        }
        string[] got = typing.Text.Split('\n');
        int exact = 0, words = 0, wordsRight = 0;
        List<string> misses = new List<string>();
        for (int i = 0; i < messages.Count; i++)
        {
            string have = i < got.Length ? got[i] : "";
            string[] wantWords = messages[i].Split(' '), haveWords = have.Split(' ');
            words += wantWords.Length;
            for (int w = 0; w < wantWords.Length && w < haveWords.Length; w++) if (wantWords[w] == haveWords[w]) wordsRight++;
            if (have == messages[i]) exact++;
            else misses.Add($"{messages[i]}  →  {have}");
        }
        return new Score(name, messages.Count, exact, words, wordsRight, misses, new Dictionary<string, int>());
    }

    [Fact]
    public void MixedLanguages()
    {
        Score[] scores =
        {
            RunMixed("Greek with English words, keyboard on English", MixedSentences, English),
            RunMixed("Greek with English words, keyboard on Greek", MixedSentences, Greek),
            RunConversation("Chat in both languages, keyboard on English", EverydayGreek, EverydayEnglish, English),
            RunConversation("Chat in both languages, keyboard on Greek", EverydayGreek, EverydayEnglish, Greek),
        };
        foreach (Score score in scores) Report(score);
        foreach (Score score in scores) Assert.True(score.SentenceRate >= 0.9, score.ToString());
    }

    private void Report(Score score, int show = 15)
    {
        _output.WriteLine(score.ToString());
        foreach (string miss in score.Misses.Take(show)) _output.WriteLine("    " + miss);
        if (score.WordErrors.Count > 0)
            _output.WriteLine("    Most common wrong words: " + string.Join(", ",
                score.WordErrors.OrderByDescending(e => e.Value).Take(show).Select(e => $"{e.Key} ×{e.Value}")));

        string? folder = Environment.GetEnvironmentVariable("GREEKFLOW_REPORT");
        if (folder != null && Directory.Exists(folder))
        {
            string file = Path.Combine(folder, string.Concat(score.Name.Where(char.IsLetterOrDigit)) + ".txt");
            File.WriteAllLines(file, score.Misses.Prepend(score.ToString())
                .Concat(score.WordErrors.OrderByDescending(e => e.Value).Select(e => $"{e.Value}\t{e.Key}")));
        }
    }

    [Fact]
    public void EverydaySentences()
    {
        Score[] scores =
        {
            Run("Greek on the English keyboard", EverydayGreek, English, Greek),
            Run("Greek on the English keyboard, no switching", EverydayGreek, English, Greek, switchKeyboard: false),
            Run("English on the Greek keyboard", EverydayEnglish, Greek, English),
            Run("English on the English keyboard (must stay)", EverydayEnglish, English, English),
            Run("Greek on the Greek keyboard (must stay)", EverydayGreek, Greek, Greek),
        };
        foreach (Score score in scores) Report(score);

        Assert.True(scores[0].SentenceRate >= 0.95, scores[0].ToString());
        Assert.True(scores[1].SentenceRate >= 0.95, scores[1].ToString());
        Assert.True(scores[2].SentenceRate >= 0.90, scores[2].ToString());
        Assert.Equal(1.0, scores[3].SentenceRate); // never touch correct English
        Assert.Equal(1.0, scores[4].SentenceRate); // never touch correct Greek
    }

    [Fact]
    public void RealSentencesFromCorpora()
    {
        string? folder = Environment.GetEnvironmentVariable("GREEKFLOW_CORPUS");
        if (folder == null || !Directory.Exists(folder))
        {
            _output.WriteLine("GREEKFLOW_CORPUS not set: skipped.");
            return;
        }

        List<string> greek = Sentences(folder, "el_gdt-*.conllu");
        List<string> english = Sentences(folder, "en_ewt-*.conllu");
        _output.WriteLine($"{greek.Count} Greek and {english.Count} English sentences");

        Stopwatch timer = Stopwatch.StartNew();
        Report(Run("Corpus: Greek on the English keyboard", greek, English, Greek), 25);
        Report(Run("Corpus: Greek on the English keyboard, no switching", greek, English, Greek, switchKeyboard: false), 25);
        Report(Run("Corpus: English on the Greek keyboard", english, Greek, English), 25);
        Report(Run("Corpus: English on the English keyboard (must stay)", english, English, English), 40);
        Report(Run("Corpus: Greek on the Greek keyboard (must stay)", greek, Greek, Greek), 25);
        _output.WriteLine($"{timer.Elapsed.TotalSeconds:F1} s");
    }

    [Fact]
    public void FastEnoughAndSmall()
    {
        long before = GC.GetTotalMemory(forceFullCollection: true);
        Stopwatch load = Stopwatch.StartNew();
        LayoutLexicon lexicon = LayoutLexicon.LoadEmbedded();
        load.Stop();
        long after = GC.GetTotalMemory(forceFullCollection: true);
        _output.WriteLine($"Load: {load.ElapsedMilliseconds} ms, {lexicon.GreekWordCount:N0} Greek words, {(after - before) / 1048576.0:F1} MB held");

        LayoutFixer fixer = new LayoutFixer(lexicon, GreekKeyboard.Standard);
        LayoutSimulator typing = new LayoutSimulator(fixer, GreekKeyboard.Standard, English);
        string text = string.Join(" ", EverydayGreek) + " ";
        typing.Type(text, Greek); // warm up
        int keys = 0;
        Stopwatch timer = Stopwatch.StartNew();
        for (int i = 0; i < 20; i++)
        {
            fixer.Reset();
            typing = new LayoutSimulator(fixer, GreekKeyboard.Standard, English);
            typing.Type(text, Greek);
            keys += text.Length;
        }
        timer.Stop();
        double perKey = timer.Elapsed.TotalMilliseconds * 1000 / keys;
        _output.WriteLine($"{perKey:F2} µs per key, simulator included");
        GC.KeepAlive(lexicon);
        Assert.True(perKey < 200, $"{perKey} µs per key");
    }

    /// <summary>The "# text =" lines of the .conllu files, with the Greek question mark as the ; key types it.</summary>
    private static List<string> Sentences(string folder, string pattern)
    {
        List<string> sentences = new List<string>();
        foreach (string file in Directory.GetFiles(folder, pattern).OrderBy(f => f))
            foreach (string line in File.ReadLines(file, Encoding.UTF8))
                if (line.StartsWith("# text = "))
                    sentences.Add(line.Substring(9).Trim().Replace(';', ';').Replace("  ", " "));
        return sentences;
    }
}
