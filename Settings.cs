using System;
using Microsoft.Win32;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>The user's choices, kept under HKEY_CURRENT_USER\Software\GreekFlow.</summary>
    internal static class Settings
    {
        private const string KeyPath = @"SOFTWARE\GreekFlow";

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
