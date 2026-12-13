using System.Text;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core
{
    /// <summary>
    /// The user's list of words to leave as typed: one word per line in a plain text file,
    /// so it can be edited by hand. Lines starting with # are comments.
    /// </summary>
    public static class KeptWordsFile
    {
        private const string Header =
            "# Words GreekFlow leaves as typed, one per line.\n" +
            "# GreekFlow adds a word here when you press Backspace right after it was converted.\n" +
            "# Delete a line to let GreekFlow convert that word again (takes effect after a restart).\n";

        public static IEnumerable<string> Read(string path)
        {
            if (!File.Exists(path)) yield break;
            foreach (string line in File.ReadLines(path, Encoding.UTF8))
            {
                string word = line.Trim();
                if (word.Length > 0 && !word.StartsWith('#')) yield return word;
            }
        }

        public static void Append(string path, string word)
        {
            string? folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            if (!File.Exists(path)) File.WriteAllText(path, Header, Encoding.UTF8);
            File.AppendAllText(path, word.Trim() + "\n", Encoding.UTF8);
        }

        /// <summary>Creates the file with its explanatory header if it does not exist yet.</summary>
        public static void EnsureExists(string path)
        {
            string? folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            if (!File.Exists(path)) File.WriteAllText(path, Header, Encoding.UTF8);
        }
    }
}
