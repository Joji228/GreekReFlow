using System.Text;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core
{
    /// <summary>
    /// A user-editable list in a plain text file: one entry per line, lines starting with # are comments.
    /// Used for the words to keep as typed and the apps where GreekFlow is off.
    /// </summary>
    public static class UserListFile
    {
        public const string KeptWordsHeader =
            "# Words GreekReFlow leaves as typed, one per line.\n" +
            "# GreekReFlow adds a word here when you press Backspace right after it was converted.\n" +
            "# Delete a line to let GreekReFlow convert that word again.\n";

        public const string ExcludedAppsHeader =
            "# Apps where GreekReFlow stays off, one program name per line (with or without .exe).\n" +
            "# You can also use \"Keep off in…\" in the tray menu. Changes apply when you switch apps. For example:\n" +
            "# WindowsTerminal\n" +
            "# Code\n" +
            "# KeePassXC\n";

        public static IEnumerable<string> Read(string path)
        {
            if (!File.Exists(path)) yield break;
            foreach (string line in File.ReadLines(path, Encoding.UTF8))
            {
                string entry = line.Trim();
                if (entry.Length > 0 && !entry.StartsWith('#')) yield return entry;
            }
        }

        public static void Append(string path, string entry, string header)
        {
            EnsureExists(path, header);
            File.AppendAllText(path, entry.Trim() + "\n", Encoding.UTF8);
        }

        /// <summary>Deletes every line that is this entry (ignoring case and a trailing .exe), keeping comments and the rest.</summary>
        public static void Remove(string path, string entry)
        {
            if (!File.Exists(path)) return;
            string target = Normalize(entry);
            string[] kept = File.ReadAllLines(path, Encoding.UTF8)
                .Where(line => line.TrimStart().StartsWith('#') || Normalize(line) != target)
                .ToArray();
            File.WriteAllText(path, string.Join("\n", kept) + "\n", Encoding.UTF8);
        }

        private static string Normalize(string entry)
        {
            entry = entry.Trim();
            if (entry.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) entry = entry[..^4];
            return entry.ToLowerInvariant();
        }

        /// <summary>Creates the file with its explanatory header if it does not exist yet.</summary>
        public static void EnsureExists(string path, string header)
        {
            string? folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            if (!File.Exists(path)) File.WriteAllText(path, header, Encoding.UTF8);
        }
    }

    /// <summary>The apps where GreekFlow is off, re-read when the file changes.</summary>
    public sealed class ExcludedApps
    {
        private readonly string _path;
        private HashSet<string> _names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private DateTime _lastWrite = DateTime.MinValue;

        public ExcludedApps(string path) => _path = path;

        /// <param name="processName">The program name, e.g. "WindowsTerminal" or "Code.exe".</param>
        public bool Contains(string processName)
        {
            ReloadIfChanged();
            return _names.Contains(WithoutExe(processName));
        }

        private void ReloadIfChanged()
        {
            DateTime lastWrite;
            try { lastWrite = File.Exists(_path) ? File.GetLastWriteTimeUtc(_path) : DateTime.MinValue; }
            catch { return; }
            if (lastWrite == _lastWrite) return;

            _lastWrite = lastWrite;
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string entry in UserListFile.Read(_path)) names.Add(WithoutExe(entry));
            }
            catch { /* unreadable: keep no exclusions */ }
            _names = names;
        }

        private static string WithoutExe(string name)
        {
            name = name.Trim();
            return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
        }
    }
}
