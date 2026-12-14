// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.Layouts
{
    /// <summary>
    /// Pressing Shift twice on its own, quickly: the "swap the last word" key. A tap is a Shift press and
    /// release with no other key in between; Alt+Shift, Ctrl+Shift and Shift+letter don't count.
    /// </summary>
    /// <remarks>
    /// Times are the key events' own time stamps (Windows' millisecond count, which wraps every 49.7 days), not
    /// the time the app got round to them: a busy PC delivers key events late and bunched together, which made
    /// two slow taps look quick, or two quick ones slow.
    /// </remarks>
    public sealed class DoubleShift
    {
        /// <summary>The longest a tap may hold Shift down.</summary>
        public const int MaxTapMilliseconds = 300;
        /// <summary>The longest pause between letting go of the first tap and pressing the second.</summary>
        public const int MaxGapMilliseconds = 400;

        private long? _downAt;     // when Shift went down, while it is down and nothing else was pressed
        private long? _lastTapAt;  // when the last clean tap ended
        private bool _second;      // this press came soon enough after a tap to make a pair

        /// <summary>Call for every key going down, with the event's time in milliseconds.</summary>
        /// <param name="otherModifierHeld">
        /// Ctrl, Alt or Win is held: Shift is then part of a shortcut, such as Alt+Shift pressed twice to switch the
        /// keyboard, and never a tap.
        /// </param>
        public void KeyDown(bool isShift, long now, bool otherModifierHeld = false)
        {
            if (!isShift || otherModifierHeld)
            {
                Reset(); // anything else breaks the pattern
                return;
            }
            if (_downAt != null) return; // a held key repeats: keep the first press
            _downAt = now;
            _second = _lastTapAt is long tapAt && Elapsed(tapAt, now) <= MaxGapMilliseconds;
        }

        /// <summary>Call for every key going up; true when this completes a double tap.</summary>
        public bool KeyUp(bool isShift, long now, bool otherModifierHeld = false)
        {
            if (isShift && otherModifierHeld)
            {
                Reset();
                return false;
            }
            if (!isShift || _downAt is not long downAt) return false;
            bool tap = Elapsed(downAt, now) <= MaxTapMilliseconds;
            _downAt = null;
            if (!tap)
            {
                _lastTapAt = null;
                _second = false;
                return false;
            }
            if (_second)
            {
                _lastTapAt = null;
                _second = false;
                return true;
            }
            _lastTapAt = now;
            return false;
        }

        /// <summary>A click or anything else that starts over.</summary>
        public void Reset()
        {
            _downAt = _lastTapAt = null;
            _second = false;
        }

        // The count wraps around at 2^32: the difference, taken as 32 bits, is still right across the wrap.
        private static long Elapsed(long from, long to) => unchecked((uint)(to - from));
    }
}
