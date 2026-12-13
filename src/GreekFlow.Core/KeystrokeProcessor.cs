using System.Text;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core
{
    public enum KeyType
    {
        /// <summary>A letter or digit that can be part of a word. Set <see cref="KeyPress.Char"/>.</summary>
        WordChar,
        Backspace,
        Space,
        Enter,
        /// <summary>Punctuation that ends a word. Set <see cref="KeyPress.Char"/>.</summary>
        Punctuation,
        /// <summary>
        /// Another key that ends a word: ) ( " ' - [ ] Tab and the like. GreekFlow doesn't type it itself;
        /// after converting the word it sends the same key again, so every keyboard layout keeps its own character.
        /// </summary>
        WordEnd,
        /// <summary>Shift, Caps Lock, or another key that changes nothing on its own.</summary>
        Modifier,
        /// <summary>Anything else: arrows, Tab, Delete, function keys…</summary>
        Other,
    }

    /// <summary>
    /// One key press, as the keyboard hook saw it.
    /// <paramref name="WithShortcutModifier"/> is true while Ctrl, Alt or Windows is held (Ctrl+V, Alt+Tab…).
    /// </summary>
    public readonly record struct KeyPress(KeyType Type, char Char = '\0', bool WithShortcutModifier = false);

    /// <summary>
    /// What the hook should do with a key press.
    /// If <see cref="Swallow"/> is false, the key goes through to the application unchanged.
    /// Otherwise the hook blocks it, sends <see cref="Backspaces"/> backspaces, types <see cref="Text"/>,
    /// and then presses Enter if <see cref="PressEnter"/> is set.
    /// </summary>
    /// <param name="ReplayKey">After the text, send the key that was pressed (for <see cref="KeyType.WordEnd"/>).</param>
    public readonly record struct KeyAction(bool Swallow, int Backspaces = 0, string Text = "", bool PressEnter = false, bool ReplayKey = false)
    {
        public static readonly KeyAction PassThrough = new KeyAction(false);
    }

    /// <summary>
    /// Tracks the word being typed and decides when to replace it. Contains no Windows code,
    /// so the keyboard behaviour is unit-tested; Program.cs only translates key codes and sends input.
    /// </summary>
    /// <remarks>
    /// Undo: after a word is converted, the first Backspace deletes the space or punctuation that
    /// ended it, as usual. A Backspace with the caret right after the converted word then puts back
    /// what was typed. If that restored word is finished again unchanged, it is left as typed and
    /// <see cref="WordKeptAsTyped"/> is raised, so GreekFlow can remember it.
    /// </remarks>
    public sealed class KeystrokeProcessor
    {
        private readonly Func<string, Conversion?> _convert;
        private readonly StringBuilder _word = new StringBuilder();

        /// <summary>
        /// Raised when the user undoes a conversion and then finishes the restored word unchanged,
        /// with the word as typed. GreekFlow uses it to learn words the user wants left alone.
        /// </summary>
        public event Action<string>? WordKeptAsTyped;

        // The last replacement, while Backspace can still undo it. Boundary is the space or
        // punctuation still after it ("" once a Backspace has deleted it).
        private (string Typed, string Output, string Boundary)? _undo;

        // The word was restored by an undo and not edited since: don't convert it again when it is finished.
        private bool _keepCurrentWord;

        public KeystrokeProcessor(GreeklishConverter converter) : this(converter.Convert) { }

        public KeystrokeProcessor(Func<string, Conversion?> convert)
        {
            _convert = convert;
        }

        /// <summary>The word typed so far (for diagnostics and tests).</summary>
        public string CurrentWord => _word.ToString();

        /// <summary>Type the Greek question mark (;) instead of ? after a word that became Greek.</summary>
        public bool GreekQuestionMark { get; set; }

        /// <summary>Backspace twice right after a conversion puts back what was typed (see the remarks). Off: Backspace only deletes.</summary>
        public bool UndoAndKeepWords { get; set; } = true;

        /// <summary>Short words cut before an apostrophe: "s'agapw" → σ'αγαπώ, "m'aresei" → μ'αρέσει.</summary>
        private static readonly Dictionary<string, string> Elisions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["s"] = "σ", ["m"] = "μ", ["t"] = "τ", ["th"] = "θ", ["8"] = "θ", ["n"] = "ν", ["ap"] = "απ", ["g"] = "γ",
        };

        /// <summary>
        /// Forget the current word: call when the caret may have moved without a key press
        /// (mouse click, focus change) or when GreekFlow is switched off.
        /// </summary>
        public void Reset()
        {
            _word.Clear();
            _undo = null;
            _keepCurrentWord = false;
        }

        public KeyAction Process(KeyPress key)
        {
            if (key.Type == KeyType.Modifier) return KeyAction.PassThrough;

            // Shortcuts (Ctrl+V, Ctrl+A, Alt+Tab…) can change the text or move the caret.
            if (key.WithShortcutModifier)
            {
                Reset();
                return KeyAction.PassThrough;
            }

            switch (key.Type)
            {
                case KeyType.WordChar:
                    _undo = null;
                    _keepCurrentWord = false;
                    _word.Append(key.Char);
                    return KeyAction.PassThrough;

                case KeyType.Backspace:
                    return Backspace();

                case KeyType.Space:
                    return EndWord(" ", pressEnter: false);

                case KeyType.Enter:
                    return EndWord("", pressEnter: true);

                case KeyType.Punctuation:
                    return EndWord(key.Char.ToString(), pressEnter: false);

                case KeyType.WordEnd:
                    return EndWord("", pressEnter: false, replayed: key.Char == '\0' ? '\u0001' : key.Char);

                default:
                    Reset();
                    return KeyAction.PassThrough;
            }
        }

        private KeyAction Backspace()
        {
            if (UndoAndKeepWords && _undo is var (typed, output, boundary))
            {
                if (boundary.Length > 0)
                {
                    // An ordinary Backspace: delete the space or punctuation (e.g. to add a comma).
                    // The caret is now right after the converted word, so undo stays possible.
                    _undo = (typed, output, "");
                    return KeyAction.PassThrough;
                }

                // Caret right after the converted word: put back what was typed.
                _undo = null;
                _word.Clear().Append(typed);
                _keepCurrentWord = true;
                return new KeyAction(true, output.Length, typed);
            }

            _keepCurrentWord = false;
            if (_word.Length > 0) _word.Length--;
            return KeyAction.PassThrough;
        }

        /// <param name="replayed">For <see cref="KeyType.WordEnd"/>: the key's character if known, otherwise \u0001.</param>
        private KeyAction EndWord(string boundary, bool pressEnter, char replayed = '\0')
        {
            string typed = _word.ToString();
            bool keep = _keepCurrentWord;
            Reset();

            if (typed.Length == 0) return KeyAction.PassThrough;
            if (keep)
            {
                // The user undid the conversion and finished the word as typed: they mean it.
                WordKeptAsTyped?.Invoke(typed);
                return KeyAction.PassThrough;
            }

            bool replay = replayed != '\0';
            string? output = replayed == '\'' && Elisions.TryGetValue(typed, out string? elided)
                ? GreekText.ApplyCasing(typed, elided)
                : _convert(typed)?.Text;
            if (output is null) return KeyAction.PassThrough;

            if (boundary == "?" && GreekQuestionMark) boundary = ";";
            // After Enter the text may already have been sent (chat apps), so undo only after space or punctuation.
            // A replayed key counts as one character typed after the word.
            if (!pressEnter) _undo = (typed, output, replay ? replayed.ToString() : boundary);
            return new KeyAction(true, typed.Length, output + boundary, pressEnter, replay);
        }
    }
}
