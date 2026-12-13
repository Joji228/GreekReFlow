// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>The words in the welcome and Help window.</summary>
    internal static class HelpContent
    {
        public static string Version => Updater.Current.ToString();

        /// <summary>The first launch: says it's ready, asks how the user types Greek and a few choices.</summary>
        public static DialogContent Welcome() => new DialogContent(
            Title: "GreekReFlow is ready",
            Subtitle: "Greek typing, fixed as you go.",
            Paragraphs: new[] { "How do you type Greek?" },
            Options: ModeOptions,
            SelectedOption: 0,
            Shortcuts: new[]
            {
                (Hotkey.ToText(Hotkey.Current, spaced: true), "Turn on or off"),
            },
            Footnote: "Can't see the α in the tray? Windows may hide it under ^ by the clock: drag it onto the taskbar to keep it in view.\n\n" +
                      "Your typing never leaves your PC. Everything here can be changed later: click the α in the tray.",
            Choices: WelcomeChoices);

        /// <summary>The two ways GreekReFlow can work, as offered in the welcome window: the keyboard fix first.</summary>
        public static readonly Mode[] ModeOrder = { Mode.KeyboardFix, Mode.Greeklish };

        /// <summary>The words for each of <see cref="ModeOrder"/>.</summary>
        public static readonly (string Text, string Detail)[] ModeOptions =
        {
            ("Greek keyboard, but I forget to switch it", "Typed with the wrong language on? kalhm;era becomes καλημέρα, ηελλο becomes hello, and the keyboard switches for you."),
            ("Greeklish on the English keyboard", "Type kalimera, get καλημέρα."),
        };

        /// <summary>Help → How to use, for the mode in use.</summary>
        public static DialogContent Help(Mode mode) => mode == Mode.KeyboardFix
            ? new DialogContent(
                Title: "How to use GreekReFlow",
                Subtitle: $"Version {Version} · fixing the keyboard language",
                Paragraphs: new[]
                {
                    "Type in Greek or English as usual. If the keyboard was on the other language, the word is retyped right when you press Space, Enter or punctuation, and the keyboard is switched for you.",
                },
                Shortcuts: WithUndo(
                    (Hotkey.ToText(Hotkey.Current, spaced: true), "Turn on or off"),
                    ("Shift, Shift", "Swap the last word to the other language")),
                Footnote: "Passwords: what you type into an empty box and end with Enter or Tab is left alone, and so are words with numbers and e-mail or web addresses. To be sure, press " + Hotkey.ToText(Hotkey.Current, spaced: true) + " first.\n" +
                          "Your typing never leaves your PC. Settings: click the α in the tray.")
            : new DialogContent(
                Title: "How to use GreekReFlow",
                Subtitle: $"Version {Version} · Greeklish",
                Paragraphs: new[]
                {
                    "Keep your keyboard on English and type. Each word turns Greek when you press Space, Enter or punctuation.",
                },
                Shortcuts: WithUndo(
                    (Hotkey.ToText(Hotkey.Current, spaced: true), "Turn on or off"),
                    ("Alt + Shift", "Greek keyboard (GreekReFlow pauses)")),
                Footnote: "English words and names are left alone. Your typing never leaves your PC.\n" +
                          "Settings: click the α in the tray.");

        /// <summary>The shortcuts, with Backspace × 2 second when it's turned on under Settings.</summary>
        private static (string Keys, string Action)[] WithUndo(params (string Keys, string Action)[] shortcuts) =>
            Settings.UndoWithBackspace
                ? shortcuts.Take(1).Append(("Backspace × 2", "Undo a fix and keep the word as typed")).Concat(shortcuts.Skip(1)).ToArray()
                : shortcuts;

        /// <summary>Help → About GreekReFlow: version, credits and license.</summary>
        /// <param name="checkForUpdates">Run by the window's "Check for updates" button, after the window closes.</param>
        public static DialogContent About(Action checkForUpdates) => new DialogContent(
            Title: "GreekReFlow",
            Subtitle: $"Version {Version}",
            Paragraphs: new[]
            {
                "Fixes words typed with the keyboard on the wrong language (Greek or English), and can turn Greeklish into Greek. Everything happens on your PC.",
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
            ButtonText: "Close",
            SecondButton: ("Check for updates", checkForUpdates));

        /// <summary>Asked once, in the welcome window. Everything can be changed later under Settings.</summary>
        public static readonly (string Text, bool Checked)[] WelcomeChoices =
        {
            ("Start with Windows", false),       // GreekFlow is a portable exe; it may be in Downloads or on a USB stick
            ("Play a sound when switching on or off", true),
            ("Greeklish: type ? and get the Greek question mark ;", false),
            ("Check for updates once a day", true),
        };
    }
}
