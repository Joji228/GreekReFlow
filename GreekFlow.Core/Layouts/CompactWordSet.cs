// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.Layouts
{
    /// <summary>
    /// A read-only set of words that takes about a byte per letter: every word is stored once, one byte per
    /// character, in a single array, found through an open-addressing hash table of offsets.
    /// 830,000 Greek words take about 13 MB, where a HashSet&lt;string&gt; would take over 60 MB.
    /// </summary>
    public sealed class CompactWordSet
    {
        private readonly char[] _alphabet = new char[256];   // byte → character (0 ends a word)
        private readonly byte[] _codes = new byte[char.MaxValue + 1]; // character → byte (0: not in the alphabet)
        private int _alphabetSize = 1;

        private byte[] _blob = new byte[1 << 16];
        private int _blobLength = 1; // offset 0 means "empty slot"
        private int[] _slots = new int[1 << 12];
        private int _count;

        public int Count => _count;

        /// <summary>Bytes used, for the benchmark.</summary>
        public long MemoryBytes => _blob.Length + (long)_slots.Length * sizeof(int) + _codes.Length + _alphabet.Length * sizeof(char);

        /// <summary>Adds a word. Words with more than 255 different characters among them are skipped.</summary>
        public bool Add(ReadOnlySpan<char> word)
        {
            if (word.IsEmpty || word.Length > 64) return false;
            Span<byte> encoded = stackalloc byte[word.Length];
            for (int i = 0; i < word.Length; i++)
            {
                byte code = _codes[word[i]];
                if (code == 0)
                {
                    if (_alphabetSize == 256) return false;
                    code = (byte)_alphabetSize++;
                    _codes[word[i]] = code;
                    _alphabet[code] = word[i];
                }
                encoded[i] = code;
            }

            if ((_count + 1) * 5 > _slots.Length * 4) Grow(); // keep the table at most 80% full
            uint hash = Hash(encoded);
            int mask = _slots.Length - 1;
            for (int slot = (int)(hash & mask); ; slot = (slot + 1) & mask)
            {
                int offset = _slots[slot];
                if (offset == 0)
                {
                    _slots[slot] = Append(encoded);
                    _count++;
                    return true;
                }
                if (Equals(offset, encoded)) return false; // already there
            }
        }

        public bool Contains(ReadOnlySpan<char> word)
        {
            if (word.IsEmpty || word.Length > 64) return false;
            Span<byte> encoded = stackalloc byte[word.Length];
            for (int i = 0; i < word.Length; i++)
            {
                byte code = _codes[word[i]];
                if (code == 0) return false;
                encoded[i] = code;
            }

            int mask = _slots.Length - 1;
            for (int slot = (int)(Hash(encoded) & mask); ; slot = (slot + 1) & mask)
            {
                int offset = _slots[slot];
                if (offset == 0) return false;
                if (Equals(offset, encoded)) return true;
            }
        }

        /// <summary>Gives back the spare room left by growing, once all words are in.</summary>
        public void TrimExcess()
        {
            if (_blob.Length > _blobLength) Array.Resize(ref _blob, _blobLength);
        }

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
            int[] old = _slots;
            _slots = new int[old.Length * 2];
            int mask = _slots.Length - 1;
            foreach (int offset in old)
            {
                if (offset == 0) continue;
                int end = Array.IndexOf(_blob, (byte)0, offset);
                int slot = (int)(Hash(_blob.AsSpan(offset, end - offset)) & mask);
                while (_slots[slot] != 0) slot = (slot + 1) & mask;
                _slots[slot] = offset;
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
