// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>The words in the How to use and About windows, in the language in use (see <see cref="L"/>).</summary>
    internal static class HelpContent
    {
        public static string Version => Updater.Current.ToString();

        /// <summary>How to use, for the mode in use.</summary>
        public static DialogContent Help(Mode mode)
        {
            string onOff = Hotkey.ToText(Hotkey.Current);
            // With no shortcut, the on/off row says where to do it instead of showing a key called "None".
            List<(string Keys, string Action)> shortcuts = new List<(string, string)> { (Hotkey.IsSet ? onOff : L.HelpClickAlpha, L.ShortcutToggleTitle) };
            if (Settings.UndoWithBackspace) shortcuts.Add((ShortcutsGuide.UndoKeys, L.ShortcutUndoTitle));
            if (mode == Mode.KeyboardFix && Settings.DoubleShift) shortcuts.Add((ShortcutsGuide.DoubleShiftKeys, L.ShortcutSwapTitle));
            if (mode == Mode.Greeklish) shortcuts.Add(("Alt+Shift", L.HelpGreekKeyboard));
            return new DialogContent(
                Title: L.HelpTitle,
                Subtitle: L.HelpSubtitle(Version, mode == Mode.KeyboardFix),
                Paragraphs: new[] { mode == Mode.KeyboardFix ? L.HelpKeyboardFix : L.HelpGreeklish },
                Shortcuts: shortcuts.ToArray(),
                Footnote: mode == Mode.KeyboardFix ? L.HelpKeyboardFixNote(Hotkey.IsSet ? onOff : null) : L.HelpGreeklishNote,
                ButtonText: L.GotIt);
        }

        /// <summary>About GreekReFlow: version, credits and license.</summary>
        /// <param name="checkForUpdates">Run by the window's "Check for updates" button, after the window closes.</param>
        public static DialogContent About(Action checkForUpdates) => new DialogContent(
            Title: "GreekReFlow",
            Subtitle: L.VersionLine(Version),
            Paragraphs: new[] { L.AboutWhat },
            Footnote: L.AboutCredits,
            Links: new[]
            {
                (L.AboutProjectPage, Updater.ProjectUrl),
                (L.AboutWhatsNew, Updater.ReleasesUrl),
                (L.AboutLicense, Updater.ProjectUrl + "/blob/main/LICENSE"),
            },
            ButtonText: L.Close,
            SecondButton: (L.MenuCheckUpdates, checkForUpdates));
    }
}
