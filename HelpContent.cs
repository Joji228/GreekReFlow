using System.Reflection;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>The words in the welcome and Help window.</summary>
    internal static class HelpContent
    {
        public static string Version
        {
            get
            {
                Version? v = Assembly.GetExecutingAssembly().GetName().Version;
                return v == null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
            }
        }

        /// <param name="welcome">The first launch: says it's ready and offers to start with Windows.</param>
        public static DialogContent Help(bool welcome = false) => new DialogContent(
            Title: welcome ? "GreekFlow is ready" : "GreekFlow",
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
                      "English words and names are handled for you. Everything stays on your PC.\n" +
                      "Settings: click the α in the tray.\n\n" +
                      "© 2026 Efstathios Tsasakos and contributors · GPLv3",
            Choices: welcome ? WelcomeChoices : null);

        /// <summary>Asked once, in the welcome window. Everything can be changed later under Settings.</summary>
        public static readonly (string Text, bool Checked)[] WelcomeChoices =
        {
            ("Start with Windows", false),       // GreekFlow is a portable exe; it may be in Downloads or on a USB stick
            ("Play a sound when switching on or off", true),
            ("Use the Greek question mark ( ; )", false),
        };
    }
}
