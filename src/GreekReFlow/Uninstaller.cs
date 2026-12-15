using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Win32;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// Removes GreekReFlow from this PC: its settings, the "Start with Windows" entry, the word lists, update leftovers
    /// and, once it has closed, the exe itself (and the folder it came in, if that folder is GreekReFlow's own).
    /// Only ever started by the user, after a confirmation (see SettingsWindow).
    /// </summary>
    internal static class Uninstaller
    {
        private const string AppName = "GreekReFlow", OldName = "GreekFlow";
        private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupApprovedKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        /// <summary>Removes everything it can now. Then the app must close: <see cref="RemoveExeAfterExit"/> does the rest.</summary>
        public static void RemoveData()
        {
            Try(() => Registry.CurrentUser.DeleteSubKeyTree(@"SOFTWARE\" + AppName, false));
            Try(() => Registry.CurrentUser.DeleteSubKeyTree(@"SOFTWARE\" + OldName, false)); // the name up to 1.1
            foreach (string key in new[] { RunKey, StartupApprovedKey })
            {
                Try(() =>
                {
                    using RegistryKey? run = Registry.CurrentUser.OpenSubKey(key, true);
                    run?.DeleteValue(AppName, false);
                });
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            foreach (string folder in new[] { Path.Combine(appData, AppName), Path.Combine(appData, OldName), Path.Combine(Path.GetTempPath(), AppName + "-update") })
                Try(() => { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); });

            string? exe = Environment.ProcessPath;
            if (exe != null)
                foreach (string leftover in new[] { exe + ".old", exe + ".new" })
                    Try(() => { if (File.Exists(leftover)) File.Delete(leftover); });
        }

        /// <summary>
        /// A running exe can't be deleted: a small hidden command waits for this one to close, then deletes it, the
        /// README and LICENSE that came with it, and its folder if that is GreekReFlow's own and now empty. It also
        /// clears the settings again, in case anything was written while closing.
        /// </summary>
        public static void RemoveExeAfterExit()
        {
            string? exe = Environment.ProcessPath;
            if (exe == null || !Path.GetFileName(exe).StartsWith(AppName, StringComparison.OrdinalIgnoreCase)) return;
            string folder = Path.GetDirectoryName(exe) ?? "";
            // cmd would read %, " and ^ in a path as its own: leave such an exe for the user to delete.
            if (exe.IndexOfAny(new[] { '%', '"', '^' }) >= 0) return;

            StringBuilder script = new StringBuilder();
            // Up to about 20 tries a second apart: the app is closing meanwhile.
            script.Append($"for /l %i in (1,1,20) do (if exist \"{exe}\" (del /f /q \"{exe}\" >nul 2>&1 & if exist \"{exe}\" ping -n 2 127.0.0.1 >nul))");
            script.Append(" & reg delete \"HKCU\\Software\\" + AppName + "\" /f >nul 2>&1");
            script.Append(" & rmdir /s /q \"" + Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName) + "\" >nul 2>&1");
            // Only a folder of GreekReFlow's own (as unzipped, "GreekReFlow-1.3.3"): never Downloads or the Desktop.
            if (Path.GetFileName(folder).StartsWith(AppName, StringComparison.OrdinalIgnoreCase) && folder.IndexOfAny(new[] { '%', '"', '^' }) < 0)
            {
                foreach (string file in new[] { "README.txt", "LICENSE.txt" })
                    script.Append($" & del /f /q \"{Path.Combine(folder, file)}\" >nul 2>&1");
                script.Append($" & rmdir \"{folder}\" >nul 2>&1"); // only if now empty
                string? parent = Path.GetDirectoryName(folder);
                if (parent != null && Path.GetFileName(parent).StartsWith(AppName, StringComparison.OrdinalIgnoreCase))
                    script.Append($" & rmdir \"{parent}\" >nul 2>&1"); // "GreekReFlow-1.3.3-win-x64", if Windows made it and it is empty
            }

            ProcessStartInfo start = new ProcessStartInfo("cmd.exe", "/d /s /c \"" + script + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = Path.GetTempPath(), // not the exe's folder, so it can be removed
            };
            Try(() => Process.Start(start)?.Dispose());
        }

        private static void Try(Action action)
        {
            try { action(); }
            catch { /* already gone, or not ours to change: go on with the rest */ }
        }
    }
}
