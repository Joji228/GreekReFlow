using System.Reflection;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>The words in the Getting Started and About windows.</summary>
    internal static class HelpContent
    {
        public const string Copyright = "© 2026 Efstathios Tsasakos and contributors · GPLv3";

        public static string Version
        {
            get
            {
                Version? v = Assembly.GetExecutingAssembly().GetName().Version;
                return v == null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
            }
        }

        public static DialogContent GettingStarted(bool firstRun = false) => new DialogContent(
            Title: firstRun ? "GreekFlow is ready" : "How to use GreekFlow",
            Subtitle: "Type Greeklish, get Greek.",
            Paragraphs: new[]
            {
                "Keep your keyboard on English and type as usual. Each word turns into Greek when you press Space, Enter or punctuation.",
            },
            Shortcuts: new[]
            {
                ("Shift + Space", "Turn GreekFlow on or off"),
                ("Backspace × 2", "Undo the word you just finished. GreekFlow remembers it and won't change it again."),
                ("Alt + Shift", "Switch to the Greek keyboard. GreekFlow pauses until you switch back."),
            },
            Footnote: "English words like email or Google stay as they are, and names come out right with a capital letter (Maria). " +
                      "GreekFlow lives in the tray: right-click its icon for options. Nothing you type leaves your PC.",
            CheckBoxText: firstRun ? "Start with Windows" : null);

        public static DialogContent About() => new DialogContent(
            Title: "GreekFlow",
            Subtitle: $"Version {Version} · Greeklish to Greek as you type",
            Paragraphs: new[]
            {
                "Runs entirely on your PC. No internet, no account, and nothing you type is stored or sent anywhere.",
                "It picks each word by how it sounds and how common it is, so now and then it guesses wrong. " +
                "Press Backspace twice to undo, and it won't make that mistake again.",
            },
            Footnote: Copyright + "\nWord frequencies: FrequencyWords (OpenSubtitles 2018), CC BY-SA 4.0");
    }
}
