// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>The words in the welcome and Help window.</summary>
    internal static class HelpContent
    {
        public static string Version => Updater.Current.ToString();

        /// <param name="welcome">The first launch: says it's ready and asks a few choices.</param>
        public static DialogContent Help(bool welcome = false) => new DialogContent(
            Title: welcome ? "GreekFlow is ready" : "How to use GreekFlow",
            Subtitle: welcome ? "Type Greeklish, get Greek." : $"Version {Version}",
            Paragraphs: new[]
            {
                "Keep your keyboard on English and type. Each word turns Greek when you press Space, Enter or punctuation.",
            },
            Shortcuts: new[]
            {
                ("Shift + Space", "Turn on or off"),
                ("Backspace × 2", "Undo a word and keep it as typed"),
                ("Alt + Shift", "Greek keyboard (GreekFlow pauses)"),
            },
            Footnote: (welcome ? "Can't see the α in the tray? Windows may hide it under ^ by the clock: drag it onto the taskbar to keep it in view.\n\n" : "") +
                      "English words and names are left alone. Your typing never leaves your PC.\n" +
                      "Settings: click the α in the tray.",
            Choices: welcome ? WelcomeChoices : null);

        /// <summary>Help → About GreekFlow: version, credits and license.</summary>
        public static DialogContent About() => new DialogContent(
            Title: "GreekFlow",
            Subtitle: $"Version {Version}",
            Paragraphs: new[]
            {
                "Greeklish in, Greek out: turns Greeklish into Greek as you type, right on your PC.",
            },
            Footnote: "Made by Joji228, building on GreekFlow by Efstathios Tsasakos.\n" +
                      "Word frequencies: FrequencyWords by Hermit Dave (CC BY-SA 4.0).\n\n" +
                      "© 2026 Efstathios Tsasakos and contributors.\n" +
                      "Free software under the GNU GPL v3. It comes with no warranty.",
            Links: new[]
            {
                ("Project page", Updater.ProjectUrl),
                ("What's new", Updater.ReleasesUrl),
                ("License", Updater.ProjectUrl + "/blob/main/LICENSE"),
            },
            ButtonText: "Close");

        /// <summary>Asked once, in the welcome window. Everything can be changed later under Settings.</summary>
        public static readonly (string Text, bool Checked)[] WelcomeChoices =
        {
            ("Start with Windows", false),       // GreekFlow is a portable exe; it may be in Downloads or on a USB stick
            ("Play a sound when switching on or off", true),
            ("Greek question mark: type ? and get ;", false),
            ("Check for updates once a day", true),
        };
    }
}
