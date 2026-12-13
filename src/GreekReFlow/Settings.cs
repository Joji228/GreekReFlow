using System;
using System.IO;
using Microsoft.Win32;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>What GreekFlow does with typing.</summary>
    internal enum Mode
    {
        /// <summary>Greeklish typed on the English keyboard becomes Greek.</summary>
        Greeklish,
        /// <summary>Words typed with the keyboard on the wrong language are retyped in the right one.</summary>
        KeyboardFix,
    }

    /// <summary>The colors of the windows, the tray menu and the on/off pill.</summary>
    internal enum Appearance
    {
        Light,
        Dark,
        /// <summary>Light or dark, as Windows is set for apps.</summary>
        LikeWindows,
    }

    /// <summary>The user's choices, kept under HKEY_CURRENT_USER\Software\GreekReFlow.</summary>
    internal static class Settings
    {
        private const string KeyPath = @"SOFTWARE\GreekReFlow";

        public static Mode Mode
        {
            get => ReadText("Mode") == "KeyboardFix" ? Mode.KeyboardFix : Mode.Greeklish;
            set => WriteText("Mode", value.ToString());
        }

        /// <summary>Light unless the user picks Dark or "Like Windows" in the settings window.</summary>
        public static Appearance Appearance
        {
            get => Enum.TryParse(ReadText("Appearance"), out Appearance value) && Enum.IsDefined(value) ? value : Appearance.Light;
            set => WriteText("Appearance", value.ToString());
        }

        /// <summary>Keyboard fix: after fixing a word, switch the keyboard to its language.</summary>
        public static bool SwitchKeyboard
        {
            get => Read("SwitchKeyboard", true);
            set => Write("SwitchKeyboard", value);
        }

        /// <summary>
        /// Backspace twice right after a fix undoes it and adds the word to kept-words.txt. Off by default:
        /// people often press Backspace twice just to delete, and words then piled up in the list unnoticed.
        /// </summary>
        public static bool UndoWithBackspace
        {
            get => Read("UndoWithBackspace", false);
            set => Write("UndoWithBackspace", value);
        }

        /// <summary>The on/off shortcut (see <see cref="Hotkey"/>); Shift+Space unless the user picked another.</summary>
        public static System.Windows.Forms.Keys ToggleHotkey
        {
            get
            {
                try
                {
                    using RegistryKey? key = Registry.CurrentUser.OpenSubKey(KeyPath, false);
                    return key?.GetValue("ToggleHotkey") is int value ? (System.Windows.Forms.Keys)value : Hotkey.Default;
                }
                catch
                {
                    return Hotkey.Default;
                }
            }
            set
            {
                try
                {
                    using RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath);
                    key.SetValue("ToggleHotkey", (int)value, RegistryValueKind.DWord);
                }
                catch { /* no registry access: the choice can't be saved */ }
            }
        }

        /// <summary>A short chime when GreekFlow turns on or off.</summary>
        public static bool Sounds
        {
            get => Read("Sounds", true);
            set => Write("Sounds", value);
        }

        /// <summary>Type ; (the Greek question mark) instead of ? after a word that became Greek.</summary>
        public static bool GreekQuestionMark
        {
            get => Read("GreekQuestionMark", false);
            set => Write("GreekQuestionMark", value);
        }

        /// <summary>Look for a new version on GitHub once a day.</summary>
        public static bool CheckForUpdates
        {
            get => Read("CheckForUpdates", true);
            set => Write("CheckForUpdates", value);
        }

        /// <summary>When GitHub was last asked for a new version.</summary>
        public static DateTime LastUpdateCheck
        {
            get => DateTime.TryParse(ReadText("LastUpdateCheck"), null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime when) ? when : DateTime.MinValue;
            set => WriteText("LastUpdateCheck", value.ToString("o"));
        }

        /// <summary>The newest version the user has already been told about, so they hear about it once.</summary>
        public static string AnnouncedVersion
        {
            get => ReadText("AnnouncedVersion") ?? "";
            set => WriteText("AnnouncedVersion", value);
        }

        /// <summary>True until the welcome window has been shown once.</summary>
        public static bool IsFirstRun => !Read("GettingStartedShown", false);

        public static void MarkFirstRunDone() => Write("GettingStartedShown", true);

        /// <summary>
        /// Up to version 1.1 the app was called GreekFlow. Once, at the first start under the new name: copy its
        /// settings and word lists, and move its "Start with Windows" entry if it starts this same exe.
        /// </summary>
        public static void BringOverFromOldName()
        {
            const string OldName = "GreekFlow", NewName = "GreekReFlow";
            try
            {
                using RegistryKey? old = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\" + OldName, false);
                using RegistryKey? current = Registry.CurrentUser.OpenSubKey(KeyPath, false);
                if (old != null && current == null)
                {
                    using RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath);
                    foreach (string name in old.GetValueNames())
                        if (old.GetValue(name) is object value) key.SetValue(name, value, old.GetValueKind(name));
                }
            }
            catch { /* start with the defaults */ }

            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string oldFolder = Path.Combine(appData, OldName), newFolder = Path.Combine(appData, NewName);
                if (Directory.Exists(oldFolder) && !Directory.Exists(newFolder))
                {
                    Directory.CreateDirectory(newFolder);
                    foreach (string file in new[] { "kept-words.txt", "excluded-apps.txt" })
                        if (File.Exists(Path.Combine(oldFolder, file)))
                            File.Copy(Path.Combine(oldFolder, file), Path.Combine(newFolder, file));
                }
            }
            catch { /* start with empty lists */ }

            try
            {
                using RegistryKey? run = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);
                string? exe = Environment.ProcessPath;
                if (run?.GetValue(OldName) is string command && exe != null && command.Contains(exe, StringComparison.OrdinalIgnoreCase))
                {
                    run.SetValue(NewName, command);
                    run.DeleteValue(OldName, false);
                }
            }
            catch { /* the user can turn it on again in Settings */ }
        }

        private static bool Read(string name, bool fallback)
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(KeyPath, false);
                return key?.GetValue(name) is int value ? value != 0 : fallback;
            }
            catch
            {
                return fallback;
            }
        }

        private static string? ReadText(string name)
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(KeyPath, false);
                return key?.GetValue(name) as string;
            }
            catch
            {
                return null;
            }
        }

        private static void WriteText(string name, string value)
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath);
                key.SetValue(name, value, RegistryValueKind.String);
            }
            catch { /* no registry access: nothing is remembered */ }
        }

        private static void Write(string name, bool value)
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath);
                key.SetValue(name, value ? 1 : 0, RegistryValueKind.DWord);
            }
            catch { /* no registry access: the choice can't be saved */ }
        }
    }
}
