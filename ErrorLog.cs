using System;
using System.IO;
using System.Threading.Tasks;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// Notes unexpected errors in %APPDATA%\GreekReFlow\errors.txt, for a bug report. Only the kind of error and
    /// where in the app it happened: never the message, which could quote what was typed.
    /// </summary>
    internal static class ErrorLog
    {
        private const long MaxSize = 64 * 1024;
        private static readonly object FileLock = new object();

        public static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GreekReFlow", "errors.txt");

        /// <summary>Writes in the background (the keyboard hook must not wait), or right away when closing.</summary>
        public static void Write(Exception error, bool wait = false)
        {
            string entry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} GreekReFlow {Updater.Current}: {error.GetType().FullName}{Environment.NewLine}{error.StackTrace}{Environment.NewLine}{Environment.NewLine}";
            if (wait) Append(entry);
            else Task.Run(() => Append(entry));
        }

        private static void Append(string entry)
        {
            try
            {
                lock (FileLock)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                    FileInfo file = new FileInfo(FilePath);
                    if (file.Exists && file.Length > MaxSize) return; // enough to go on; don't fill the disk
                    File.AppendAllText(FilePath, entry);
                }
            }
            catch { /* nowhere to write: nothing more to do */ }
        }
    }
}
