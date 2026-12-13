// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core
{
    /// <summary>
    /// Read-only map from phonetic key to the words with that key, stored compactly.
    /// </summary>
    /// <remarks>
    /// el.txt has about 830,000 words. Holding each word and its key as separate strings in a
    /// Dictionary took about 120 MB. Here all keys and all words are packed into two char arrays,
    /// sorted by key, and looked up by binary search.
    /// </remarks>
    internal sealed class PhoneticIndex
    {
        // Entry i has key _keyChars[_keyStarts[i].._keyStarts[i + 1]] and word _wordChars[_wordStarts[i].._wordStarts[i + 1]].
        // Entries are sorted by key; entries with the same key keep the order the words were added in.
        private readonly char[] _keyChars;
        private readonly int[] _keyStarts;
        private readonly char[] _wordChars;
        private readonly int[] _wordStarts;

        /// <summary>Number of distinct keys.</summary>
        public int KeyCount { get; }

        private PhoneticIndex(char[] keyChars, int[] keyStarts, char[] wordChars, int[] wordStarts, int keyCount)
        {
            _keyChars = keyChars;
            _keyStarts = keyStarts;
            _wordChars = wordChars;
            _wordStarts = wordStarts;
            KeyCount = keyCount;
        }

        /// <summary>Builds the index. For words sharing a key, earlier words come first. Repeated words are dropped.</summary>
        public static PhoneticIndex Build(IReadOnlyList<string> words)
        {
            string[] keys = new string[words.Count];
            Parallel.For(0, words.Count, i => keys[i] = GreekText.ToPhoneticKey(words[i]));

            int[] order = new int[words.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                int byKey = string.CompareOrdinal(keys[a], keys[b]);
                return byKey != 0 ? byKey : a.CompareTo(b); // stable: keep insertion order within a key
            });

            List<int> kept = new List<int>(order.Length);
            int keyCount = 0;
            long keyLength = 0, wordLength = 0;
            int groupStart = 0;
            foreach (int index in order)
            {
                bool newKey = kept.Count == 0 || keys[kept[^1]] != keys[index];
                if (newKey)
                {
                    groupStart = kept.Count;
                    keyCount++;
                }
                else if (IsRepeat(words, kept, groupStart, words[index]))
                {
                    continue;
                }
                kept.Add(index);
                keyLength += keys[index].Length;
                wordLength += words[index].Length;
            }

            char[] keyChars = new char[keyLength];
            char[] wordChars = new char[wordLength];
            int[] keyStarts = new int[kept.Count + 1];
            int[] wordStarts = new int[kept.Count + 1];
            int keyPos = 0, wordPos = 0;
            for (int i = 0; i < kept.Count; i++)
            {
                keyStarts[i] = keyPos;
                wordStarts[i] = wordPos;
                string key = keys[kept[i]], word = words[kept[i]];
                key.CopyTo(0, keyChars, keyPos, key.Length);
                word.CopyTo(0, wordChars, wordPos, word.Length);
                keyPos += key.Length;
                wordPos += word.Length;
            }
            keyStarts[kept.Count] = keyPos;
            wordStarts[kept.Count] = wordPos;

            return new PhoneticIndex(keyChars, keyStarts, wordChars, wordStarts, keyCount);
        }

        private static bool IsRepeat(IReadOnlyList<string> words, List<int> kept, int groupStart, string word)
        {
            for (int i = groupStart; i < kept.Count; i++)
                if (words[kept[i]] == word) return true;
            return false;
        }

        public bool ContainsKey(string key) => FindFirst(key) >= 0;

        /// <summary>The words with this key, in the order they were added.</summary>
        public List<string> WordsFor(string key)
        {
            List<string> result = new List<string>();
            int first = FindFirst(key);
            if (first < 0) return result;
            for (int i = first; i < EntryCount && KeyAt(i).SequenceEqual(key); i++)
                result.Add(new string(_wordChars, _wordStarts[i], _wordStarts[i + 1] - _wordStarts[i]));
            return result;
        }

        private int EntryCount => _keyStarts.Length - 1;

        private ReadOnlySpan<char> KeyAt(int entry) =>
            _keyChars.AsSpan(_keyStarts[entry], _keyStarts[entry + 1] - _keyStarts[entry]);

        /// <summary>Index of the first entry with this key, or -1.</summary>
        private int FindFirst(string key)
        {
            int low = 0, high = EntryCount; // first entry whose key is >= key lies in [low, high]
            while (low < high)
            {
                int mid = (low + high) >>> 1;
                if (KeyAt(mid).SequenceCompareTo(key) < 0) low = mid + 1;
                else high = mid;
            }
            return low < EntryCount && KeyAt(low).SequenceEqual(key) ? low : -1;
        }
    }
}
