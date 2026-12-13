// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.Layouts
{
    /// <summary>
    /// Words with a number each (their frequency rank), in little memory: every word is stored once, one byte
    /// per character, in a single array, found through an open-addressing hash table. 50,000 words take
    /// about 1 MB, where a Dictionary&lt;string, int&gt; would take about 4 MB and 50,000 objects for the GC.
    /// </summary>
    public sealed class CompactWordMap
    {
        private const int MaxWordLength = 64;

        private readonly char[] _alphabet = new char[256];          // byte → character (0 ends a word)
        private readonly Dictionary<char, byte> _codes = new Dictionary<char, byte>(); // character → byte
        private readonly byte[] _asciiAndGreek = new byte[0x400];   // fast path for U+0000–U+03FF

        private byte[] _blob = new byte[1 << 14];
        private int _blobLength = 1; // offset 0 means "empty slot"
        private int[] _slots = new int[1 << 10];
        private int[] _values = new int[1 << 10];
        private int _count;

        public int Count => _count;

        /// <summary>Bytes held, for the benchmark.</summary>
        public long MemoryBytes => _blob.Length + (long)_slots.Length * sizeof(int) * 2 + _asciiAndGreek.Length + _alphabet.Length * sizeof(char) + _codes.Count * 8;

        /// <summary>Adds a word with its value, unless it is already there. Returns whether it was added.</summary>
        public bool TryAdd(ReadOnlySpan<char> word, int value) => Put(word, value, overwrite: false);

        /// <summary>Adds a word or changes its value.</summary>
        public void Set(ReadOnlySpan<char> word, int value) => Put(word, value, overwrite: true);

        public bool Contains(ReadOnlySpan<char> word) => Find(word) >= 0;

        public bool TryGetValue(ReadOnlySpan<char> word, out int value)
        {
            int slot = Find(word);
            value = slot >= 0 ? _values[slot] : 0;
            return slot >= 0;
        }

        /// <summary>The word's value, or <paramref name="missing"/> if it is not there.</summary>
        public int GetValueOrDefault(ReadOnlySpan<char> word, int missing = 0) => TryGetValue(word, out int value) ? value : missing;

        /// <summary>Gives back the spare room left by growing, once all words are in.</summary>
        public void TrimExcess()
        {
            if (_blob.Length > _blobLength) Array.Resize(ref _blob, _blobLength);
        }

        private bool Put(ReadOnlySpan<char> word, int value, bool overwrite)
        {
            if (word.IsEmpty || word.Length > MaxWordLength) return false;
            Span<byte> encoded = stackalloc byte[word.Length];
            for (int i = 0; i < word.Length; i++)
            {
                byte code = Code(word[i]);
                if (code == 0)
                {
                    if (_codes.Count == 255) return false; // more than 255 different characters: not supported
                    code = (byte)(_codes.Count + 1);
                    _codes[word[i]] = code;
                    if (word[i] < _asciiAndGreek.Length) _asciiAndGreek[word[i]] = code;
                    _alphabet[code] = word[i];
                }
                encoded[i] = code;
            }

            if ((_count + 1) * 5 > _slots.Length * 4) Grow(); // keep the table at most 80% full
            int mask = _slots.Length - 1;
            for (int slot = (int)(Hash(encoded) & mask); ; slot = (slot + 1) & mask)
            {
                int offset = _slots[slot];
                if (offset == 0)
                {
                    _slots[slot] = Append(encoded);
                    _values[slot] = value;
                    _count++;
                    return true;
                }
                if (Equals(offset, encoded))
                {
                    if (overwrite) _values[slot] = value;
                    return false;
                }
            }
        }

        /// <summary>The word's slot, or -1.</summary>
        private int Find(ReadOnlySpan<char> word)
        {
            if (word.IsEmpty || word.Length > MaxWordLength) return -1;
            Span<byte> encoded = stackalloc byte[word.Length];
            for (int i = 0; i < word.Length; i++)
            {
                byte code = Code(word[i]);
                if (code == 0) return -1;
                encoded[i] = code;
            }

            int mask = _slots.Length - 1;
            for (int slot = (int)(Hash(encoded) & mask); ; slot = (slot + 1) & mask)
            {
                int offset = _slots[slot];
                if (offset == 0) return -1;
                if (Equals(offset, encoded)) return slot;
            }
        }

        private byte Code(char c) => c < _asciiAndGreek.Length ? _asciiAndGreek[c] : _codes.GetValueOrDefault(c);

        private int Append(ReadOnlySpan<byte> encoded)
        {
            int needed = _blobLength + encoded.Length + 1;
            if (needed > _blob.Length) Array.Resize(ref _blob, Math.Max(needed, _blob.Length * 2));
            int offset = _blobLength;
            encoded.CopyTo(_blob.AsSpan(offset));
            _blob[offset + encoded.Length] = 0;
            _blobLength = needed;
            return offset;
        }

        private bool Equals(int offset, ReadOnlySpan<byte> encoded)
        {
            ReadOnlySpan<byte> stored = _blob.AsSpan(offset, Math.Min(encoded.Length + 1, _blobLength - offset));
            return stored.Length == encoded.Length + 1 && stored[encoded.Length] == 0 && stored.StartsWith(encoded);
        }

        private void Grow()
        {
            int[] oldSlots = _slots, oldValues = _values;
            _slots = new int[oldSlots.Length * 2];
            _values = new int[oldSlots.Length * 2];
            int mask = _slots.Length - 1;
            for (int i = 0; i < oldSlots.Length; i++)
            {
                int offset = oldSlots[i];
                if (offset == 0) continue;
                int end = Array.IndexOf(_blob, (byte)0, offset);
                int slot = (int)(Hash(_blob.AsSpan(offset, end - offset)) & mask);
                while (_slots[slot] != 0) slot = (slot + 1) & mask;
                _slots[slot] = offset;
                _values[slot] = oldValues[i];
            }
        }

        // FNV-1a.
        private static uint Hash(ReadOnlySpan<byte> bytes)
        {
            uint hash = 2166136261;
            foreach (byte b in bytes) hash = (hash ^ b) * 16777619;
            return hash;
        }
    }
}
