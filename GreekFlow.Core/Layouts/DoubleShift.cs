// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.Layouts
{
    /// <summary>
    /// Pressing Shift twice on its own, quickly: the "swap the last word" key. A tap is a Shift press and
    /// release with no other key in between; Alt+Shift, Ctrl+Shift and Shift+letter don't count.
    /// </summary>
    public sealed class DoubleShift
    {
        public const int MaxTapMilliseconds = 300;
        public const int MaxGapMilliseconds = 400;

        private long _downAt = -1;     // when Shift went down, while it is down and nothing else was pressed
        private long _lastTapAt = -1;  // when the last clean tap ended

        /// <summary>Call for every key going down, with the time in milliseconds.</summary>
        public void KeyDown(bool isShift, long now)
        {
            if (isShift)
            {
                if (_downAt < 0) _downAt = now; // a held key repeats: keep the first press
                return;
            }
            _downAt = _lastTapAt = -1; // anything else breaks the pattern
        }

        /// <summary>Call for every key going up; true when this completes a double tap.</summary>
        public bool KeyUp(bool isShift, long now)
        {
            if (!isShift || _downAt < 0) return false;
            bool tap = now - _downAt <= MaxTapMilliseconds;
            _downAt = -1;
            if (!tap)
            {
                _lastTapAt = -1;
                return false;
            }
            if (_lastTapAt >= 0 && now - _lastTapAt <= MaxGapMilliseconds)
            {
                _lastTapAt = -1;
                return true;
            }
            _lastTapAt = now;
            return false;
        }

        /// <summary>A click or anything else that starts over.</summary>
        public void Reset() => _downAt = _lastTapAt = -1;
    }
}
