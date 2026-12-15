using System.Text;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core.Layouts
{
    /// <summary>The keyboard language active when a key was pressed.</summary>
    public enum KeyboardLanguage { English, Greek }

    public enum LayoutKeyType
    {
        /// <summary>A key that types something: letters, digits, accent keys, punctuation. Set <see cref="LayoutKeyPress.Key"/>.</summary>
        Key,
        Space,
        Enter,
        Tab,
        Backspace,
        /// <summary>Shift, Ctrl, Alt, Caps Lock, Windows: changes nothing by itself.</summary>
        Modifier,
        /// <summary>Arrows, Home, Delete and the like: the caret may have moved, so start over.</summary>
        Other,
        /// <summary>The user asked to swap the last word to the other language (double Shift).</summary>
        SwapLastWord,
    }

    public readonly record struct LayoutKeyPress(LayoutKeyType Type, KeyboardLanguage Language, PhysicalKey Key = default, bool WithShortcutModifier = false);

    /// <summary>
    /// What to do with a key. If <see cref="Swallow"/> is false it goes through unchanged. Otherwise, first send
    /// the same key if <see cref="SendKeyFirst"/> (it completes an accent key waiting in Windows, so that what is
    /// on screen is known), then erase <see cref="Backspaces"/> characters, type <see cref="Text"/>, then press
    /// Enter or the same key again if asked, and switch the window's keyboard to <see cref="SwitchTo"/> if set.
    /// </summary>
    public readonly record struct LayoutAction(bool Swallow, int Backspaces = 0, string Text = "", bool PressEnter = false, bool ReplayKey = false, KeyboardLanguage? SwitchTo = null, bool SendKeyFirst = false)
    {
        public static readonly LayoutAction PassThrough = new LayoutAction(false);
    }

    /// <summary>
    /// Fixes words typed with the wrong keyboard language: Greek typed while the keyboard was on English
    /// ("kal;hm;era" → καλημέρα), and English typed while it was on Greek ("ηελλο" → hello).
    /// </summary>
    /// <remarks>
    /// Each word is judged when it ends. A word that is clearly the other language is retyped as that
    /// layout would have typed it, along with the words just before it that are real in both languages
    /// ("to" in "to sp;iti" → το σπίτι), and the keyboard is switched so the rest comes out right.
    /// Undo, when <see cref="UndoAndKeepWords"/> is on, is the same as in Greeklish mode: Backspace removes the
    /// space, a second Backspace puts back what was typed and remembers it.
    /// </remarks>
    public sealed class LayoutFixer
    {
        private const int MaxWordsFixedBefore = 4;
        private const int MaxHistory = 8;
        private const int MaxWordLength = 48;

        private sealed class Word
        {
            public required List<PhysicalKey> Keys;
            public KeyboardLanguage Language;   // the layout its text is shown in now
            public KeyboardLanguage TypedIn;    // the layout it was typed in
            public required string Screen;
            public bool Pending;                // real in both languages, not decided yet
            public bool Undecided;              // pending with nothing before it to go by (not kept by the words around it)
            public bool Guessed;                // converted only because it is likelier in the other language (San → Σαν)
            public string Separator = "";       // what was typed after it: " ", ", "…
            public bool SeparatorPortable = true; // the separator is the same in both layouts
            public KeyboardLanguage? HeldFor;   // left as typed in case it is a password; fixed into this at the next Space
        }

        private sealed class Undo
        {
            public required string Original;
            public required string Converted;
            public required string Boundary;
            public KeyboardLanguage SwitchBack;
            public required List<PhysicalKey> WordKeys;
            public required string WordScreen;
        }

        private readonly LayoutLexicon _lexicon;
        private readonly GreekKeyboard _greek;
        private readonly HashSet<string> _keptWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private readonly List<PhysicalKey> _keys = new List<PhysicalKey>();
        private KeyboardLanguage _wordLanguage;
        private bool _wordInvalid;
        private bool _keepWord;
        private bool _inAddress;
        // Nothing typed yet in this box: a lone word ended by Enter or Tab may be a password (login boxes).
        private bool _freshField = true;
        private readonly List<Word> _history = new List<Word>();
        private KeyboardLanguage? _context;
        private Undo? _undo;

        public LayoutFixer(LayoutLexicon lexicon, GreekKeyboard greek)
        {
            _lexicon = lexicon;
            _greek = greek;
        }

        /// <summary>Switch the window's keyboard after a fix, so the next words come out right by themselves.</summary>
        public bool SwitchKeyboard { get; set; } = true;

        /// <summary>
        /// Backspace twice right after a fix puts back what was typed, and a word put back (that way, or by double
        /// Shift) is remembered and left alone from then on. Off: Backspace only deletes, and nothing is remembered.
        /// </summary>
        public bool UndoAndKeepWords { get; set; } = true;

        /// <summary>Raised when the user undoes a fix, with the word as typed, so GreekFlow can leave it alone from now on.</summary>
        public event Action<string>? WordKeptAsTyped;

        public void KeepAsTyped(string word)
        {
            if (!string.IsNullOrWhiteSpace(word)) _keptWords.Add(word.Trim());
        }

        public void ReplaceKeptWords(IEnumerable<string> words)
        {
            _keptWords.Clear();
            foreach (string word in words) KeepAsTyped(word);
        }

        public void Reset()
        {
            _keys.Clear();
            _wordInvalid = false;
            _keepWord = false;
            _inAddress = false;
            _freshField = true;
            _history.Clear();
            _context = null;
            _undo = null;
        }

        public LayoutAction Process(LayoutKeyPress key)
        {
            if (key.Type == LayoutKeyType.Modifier) return LayoutAction.PassThrough;
            if (key.WithShortcutModifier || key.Type == LayoutKeyType.Other)
            {
                Reset(); // Ctrl+V, arrows, clicks… the text or the caret may have changed
                return LayoutAction.PassThrough;
            }

            switch (key.Type)
            {
                case LayoutKeyType.Backspace:
                    return Backspace();
                case LayoutKeyType.SwapLastWord:
                    return SwapLastWord();
                case LayoutKeyType.Key when IsWordKey(key.Key):
                    if (_keys.Count == 0)
                    {
                        _wordLanguage = key.Language;
                        _wordInvalid = false;
                    }
                    else if (key.Language != _wordLanguage) _wordInvalid = true; // switched mid-word
                    if (_keys.Count >= MaxWordLength) _wordInvalid = true;
                    else _keys.Add(key.Key);
                    _undo = null;
                    return LayoutAction.PassThrough;
                default:
                    return EndWord(key);
            }
        }

        /// <summary>Only in addresses: from here to the next space nothing is changed.</summary>
        private static bool Address(string separator) => separator is "@" or "/" or "\\" or "_";

        /// <summary>Joins two words in a name or address (site.com, C:\\): if a word follows right away, it is left alone.</summary>
        private static bool Joiner(string separator) => separator is "." or ":";

        /// <summary>Letters, digits and accent keys make up words; any other key ends one.</summary>
        private bool IsWordKey(PhysicalKey key) =>
            key.IsLetter || (key.IsDigit && !key.Shift) || _greek.IsDeadKey(key) || _greek.IsDeadKey(key with { Shift = !key.Shift });

        private LayoutAction EndWord(LayoutKeyPress boundary)
        {
            // What the boundary key typed, and whether it types the same in both layouts.
            string separator;
            bool portable;
            switch (boundary.Type)
            {
                case LayoutKeyType.Space: separator = " "; portable = true; break;
                case LayoutKeyType.Key:
                    string english = EnglishKeyboard.Char(boundary.Key)?.ToString() ?? "";
                    string greek = _greek.Type(new[] { boundary.Key }) ?? "";
                    separator = boundary.Language == KeyboardLanguage.English ? english : greek;
                    portable = english == greek && separator.Length == 1;
                    break;
                default: separator = ""; portable = false; break; // Enter, Tab
            }
            bool lineEnds = boundary.Type == LayoutKeyType.Enter;

            // A box just clicked or tabbed into stays "fresh" until a Space: a password has none. Tab moves to the next box.
            bool fresh = _freshField;
            if (boundary.Type == LayoutKeyType.Tab) _freshField = true;
            else if (boundary.Type == LayoutKeyType.Space) _freshField = false;

            bool inAddress = _inAddress;
            if (boundary.Type != LayoutKeyType.Key) _inAddress = false;
            else if (Address(separator) || (_keys.Count > 0 && Joiner(separator))) _inAddress = true;

            if (_keys.Count == 0)
            {
                if (_undo != null) _undo = null;
                if (fresh && boundary.Type == LayoutKeyType.Space && _history.Count > 0 && _history[^1].HeldFor is KeyboardLanguage heldTarget
                    && _history[^1].SeparatorPortable)
                {
                    // "kalhm;era! ": a Space after it, so not a password after all.
                    Word held = _history[^1];
                    _history.RemoveAt(_history.Count - 1);
                    held.HeldFor = null;
                    return Convert(held, heldTarget, boundary, " ", portable, lineEnds, trailing: held.Separator);
                }
                if (lineEnds || separator.Length == 0) ClearHistory();
                else if (_history.Count > 0)
                {
                    _history[^1].Separator += separator;
                    _history[^1].SeparatorPortable &= portable;
                }
                return LayoutAction.PassThrough;
            }

            List<PhysicalKey> keys = new List<PhysicalKey>(_keys);
            KeyboardLanguage typedIn = _wordLanguage;
            // E-mail addresses, web addresses, file names: "name@mail.com", "site.gr/page" are left as typed.
            // Words ended by Enter or Tab before any Space in the box: perhaps a password, left alone.
            bool maybePassword = fresh && boundary.Type is LayoutKeyType.Enter or LayoutKeyType.Tab;
            // Ended by a symbol before any Space ("kalhm;era!2"): perhaps the start of a password. It waits, and is
            // fixed along with the next word once a Space shows this is text ("kal;hspera, ti k;aneiw").
            bool maybePasswordStart = fresh && boundary.Type == LayoutKeyType.Key && separator != "'";
            bool keep = _keepWord || inAddress || Address(separator) || maybePassword;
            bool invalid = _wordInvalid;
            _keys.Clear();
            _keepWord = false;
            _undo = null;

            string? screen = Type(keys, typedIn);
            int? accentWaiting = null; // characters the boundary key adds once it completes a waiting accent key
            if (!invalid && screen != null && keys.TrueForAll(k => k.IsDigit) && _history.Count > 0 && !lineEnds)
            {
                // A number types the same in both layouts: the words on either side still belong together ("To 1806 to").
                _history[^1].Separator += screen + separator;
                _history[^1].SeparatorPortable &= portable;
                return LayoutAction.PassThrough;
            }
            if (screen == null && !invalid && typedIn == KeyboardLanguage.Greek && keys.Count >= 2 && _greek.IsDeadKey(keys[^1])
                && boundary.Type is LayoutKeyType.Space or LayoutKeyType.Key)
            {
                // "Email:" on the Greek keyboard: the colon is an accent key there, and the space after it
                // turns it into ¨ (the space itself is not typed). Shown as Εμαιλ¨.
                string? head = _greek.Type(keys.GetRange(0, keys.Count - 1));
                if (head != null)
                {
                    screen = head + _greek.AccentAlone(keys[^1]);
                    // A fix sends this key first, so the accent is on screen before it is erased.
                    accentWaiting = boundary.Type == LayoutKeyType.Space ? 0 : separator.Length;
                    if (boundary.Type == LayoutKeyType.Space) separator = "";
                }
            }
            if (invalid || screen == null)
            {
                ClearHistory(); // we no longer know what is on screen
                return LayoutAction.PassThrough;
            }

            KeyboardLanguage? target = null;
            bool pending = false, undecided = false, clearlyEnglish = false, guessed = false, overwhelmingGuess = false;
            KeyboardLanguage? heldFor = null;
            if (!keep && !_keptWords.Contains(screen))
            {
                Judgement judged = Judge(keys);
                WordKind kind = judged.Kind;
                Dominance dominance = judged.Dominance;
                bool overwhelming = _lexicon.IsOverwhelming(judged.Greek, judged.Latin);
                clearlyEnglish = kind == WordKind.English || (kind == WordKind.Ambiguous && dominance == Dominance.English);
                // Next to an apostrophe a short word is an elision or a contraction (σ'αγαπώ, don't, I'm):
                // it goes with the words around it.
                bool afterApostrophe = _history.Count > 0 && _history[^1].Separator == "'";
                if (kind != WordKind.Invalid && keys.Count <= 2 && (afterApostrophe || separator == "'"))
                    (kind, dominance) = (WordKind.Ambiguous, Dominance.Even);
                switch (kind)
                {
                    case WordKind.Greek: target = KeyboardLanguage.Greek; break;
                    case WordKind.English: target = KeyboardLanguage.English; break;
                    case WordKind.Ambiguous:
                        // A word far more common in one language goes there ("kai", "the"); otherwise the words around decide.
                        // In the middle of the other language only if overwhelmingly so ("για" yes, "μεν" no).
                        KeyboardLanguage? likelier = dominance == Dominance.Greek ? KeyboardLanguage.Greek
                            : dominance == Dominance.English ? KeyboardLanguage.English : null;
                        // Greek without accents and no English word at all ("mexri"), in a line that has Greek in it:
                        // an English word just before ("το report mexri") doesn't make the line English.
                        bool greekLine = likelier == KeyboardLanguage.Greek && typedIn == KeyboardLanguage.English
                            && !KnownAsTyped(judged, typedIn)
                            && _history.Exists(w => w.Language == KeyboardLanguage.Greek && !w.Pending && w.Screen.Any(char.IsLetter));
                        if (likelier != null && (_context == null || _context == likelier || overwhelming || greekLine))
                        {
                            target = likelier;
                            guessed = true;
                            // In a line that already has Greek in it ("Θέλω Excel και Word"), a word overwhelmingly
                            // Greek stays Greek even if English follows; in an English line ("a toy, etc.") it goes back.
                            overwhelmingGuess = overwhelming && likelier == KeyboardLanguage.Greek
                                && _history.Exists(w => w.Language == KeyboardLanguage.Greek && !w.Pending);
                        }
                        else if (_context != null) target = _context;
                        else pending = undecided = true;
                        break;
                }

                // In the middle of English, a word that is also some English word stays English unless an accent says
                // otherwise or it is far more likely Greek ("San", "re" stay; "sta", "gia" go). After "the", "a", "my"…
                // it stays English whatever it is ("the den"). The same for Greek ("μεν"). If a clearly converted
                // word follows, it is fixed along with it.
                if (target != null && target != typedIn && _context == typedIn && !judged.Accented && KnownAsTyped(judged, typedIn)
                    && (dominance != DominanceOf(target.Value) || !overwhelming || AfterEnglishDeterminer(typedIn) || (_history.Count > 0 && IsName(screen))))
                {
                    target = null;
                    pending = true;
                }
                // A time or score on the Greek keyboard: 03¨48 was meant as 03:48 (Greek has its own colon, on Q).
                if (typedIn == KeyboardLanguage.Greek && !keys.Exists(k => k.IsLetter) && keys.Exists(k => k.IsDigit) && keys.Exists(_greek.IsDeadKey))
                    target = KeyboardLanguage.English;
                // A word real in both languages that stays as typed can still be fixed along with the next word.
                if (kind == WordKind.Ambiguous && target == typedIn) pending = true;
                if (maybePasswordStart && target != null && target != typedIn)
                {
                    heldFor = target;
                    target = null;
                    pending = true;
                }
            }

            Word word = new Word { Keys = keys, Language = typedIn, TypedIn = typedIn, Screen = screen, Pending = pending, Undecided = undecided, HeldFor = heldFor };

            // On the Greek keyboard, a Greek word ended with σ (S pressed as in Greeklish, "μαλακασ"): written with ς.
            if (typedIn == KeyboardLanguage.Greek && (target == null || target == KeyboardLanguage.Greek) && heldFor == null
                && !keep && !_keptWords.Contains(screen) && Retype(keys, KeyboardLanguage.Greek, separator) is string withFinalSigma
                && withFinalSigma != screen && _lexicon.IsGreekWord(TrimEnd(withFinalSigma)))
                return Convert(word, KeyboardLanguage.Greek, boundary, separator, portable, lineEnds, accentWaiting);

            // "An apple a": a second plain English word after the first settles the word the line started with.
            if (target == KeyboardLanguage.English && typedIn == KeyboardLanguage.English && clearlyEnglish
                && _history.Count == 2 && StartsUndecided(KeyboardLanguage.English) && _history[1].Language == KeyboardLanguage.English
                && _history[1].SeparatorPortable && _history[1].Separator.Length > 0)
                return Convert(word, KeyboardLanguage.English, boundary, separator, portable, lineEnds, accentWaiting);

            if (target == null || target == typedIn)
            {
                if (target != null) _context = target;
                AddToHistory(word, separator, portable, lineEnds);
                return LayoutAction.PassThrough;
            }

            LayoutAction fixedWord = Convert(word, target.Value, boundary, separator, portable, lineEnds, accentWaiting);
            // A guess stays open: if the next word turns out to be in the language it was typed in, it goes back
            // with it ("San Francisco": Σαν, then Francisco is English, so San again).
            // Not a word overwhelmingly of its language, though: "Excel και Word" keeps its και.
            if (guessed && !overwhelmingGuess && word.Language == target) word.Pending = word.Guessed = true;
            return fixedWord;
        }

        /// <summary>Retypes the word, and the undecided words just before it, as the other layout types them.</summary>
        private LayoutAction Convert(Word word, KeyboardLanguage target, LayoutKeyPress boundary, string separator, bool portable, bool lineEnds, int? accentWaiting = null, string trailing = "")
        {
            // The undecided words right before it, typed in the same layout and joined by plain separators.
            int first = _history.Count;
            while (first > 0 && _history.Count - first < MaxWordsFixedBefore)
            {
                Word before = _history[first - 1];
                if (!before.Pending || before.Language != word.Language || !before.SeparatorPortable || before.Separator.Length == 0) break;
                // Greek puts its own little words before English ones ("το report", "για demo"): those stay Greek,
                // unless the sentence starts with them and goes on in plain English ("To be honest", "Me and…").
                // A guess goes back with English after it ("San Francisco"), unless it is no English word at all
                // ("Exv meeting": Εχω meeting).
                if (target == KeyboardLanguage.English && before.Language == KeyboardLanguage.Greek
                    && (!before.Guessed || !_lexicon.IsEnglishWord(TrimEnd(EnglishKeyboard.Type(before.Keys)))) && GreekReading(before.Keys)
                    && !(before.Undecided && _lexicon.IsCommonEnglishWord(EnglishKeyboard.Type(word.Keys)))
                    && !EnglishContractionEnd(first - 1))
                    break;
                first--;
            }

            // A line that starts with a word real in both languages, then one word that stays as it is:
            // "Το deadline είναι", "An apple a day". The first word goes with the language the line turns out in.
            int kept = -1;
            if (first == 2 && StartsUndecided(target) && _history[1].Language == (target == KeyboardLanguage.Greek ? KeyboardLanguage.English : target))
            {
                first = 0;
                kept = 1;
            }

            StringBuilder original = new StringBuilder();
            StringBuilder converted = new StringBuilder();
            for (int i = first; i < _history.Count; i++)
            {
                Word before = _history[i];
                string? text = i == kept || before.Language == target ? before.Screen : Retype(before.Keys, target, before.Separator);
                if (text == null) { first = i + 1; kept = -1; original.Clear(); converted.Clear(); continue; }
                original.Append(before.Screen).Append(before.Separator);
                converted.Append(text).Append(before.Separator);
            }
            string? wordText = Retype(word.Keys, target, separator);
            if (wordText == null)
            {
                AddToHistory(word, separator, portable, lineEnds);
                return LayoutAction.PassThrough;
            }
            string typedScreen = word.Screen;
            original.Append(word.Screen).Append(trailing);
            converted.Append(wordText).Append(trailing);

            for (int i = first; i < _history.Count; i++)
            {
                if (i == kept || _history[i].Language == target) continue;
                _history[i].Screen = Retype(_history[i].Keys, target, _history[i].Separator)!;
                _history[i].Language = target;
                _history[i].Pending = _history[i].Undecided = _history[i].Guessed = false;
            }

            // The key that ended the word, as the right layout types it.
            string boundaryText = "";
            bool replay = false;
            switch (boundary.Type)
            {
                case LayoutKeyType.Space: boundaryText = " "; break;
                case LayoutKeyType.Tab: replay = true; break;
                case LayoutKeyType.Key:
                    string? text = target == KeyboardLanguage.Greek ? _greek.Type(new[] { boundary.Key }) : EnglishKeyboard.Char(boundary.Key)?.ToString();
                    if (string.IsNullOrEmpty(text)) replay = true; else boundaryText = text;
                    break;
            }

            word.Screen = wordText;
            word.Language = target;
            word.Pending = false;
            _context = target;

            LayoutAction action = new LayoutAction(true, original.Length + (accentWaiting ?? 0), converted + boundaryText,
                PressEnter: lineEnds, ReplayKey: replay, SwitchTo: SwitchKeyboard ? target : null, SendKeyFirst: accentWaiting != null);

            AddToHistory(word, trailing + boundaryText, portable, lineEnds);
            if (!lineEnds && !replay)
            {
                _undo = new Undo
                {
                    Original = original.ToString(),
                    Converted = converted.ToString(),
                    Boundary = boundaryText,
                    SwitchBack = word.TypedIn,
                    WordKeys = word.Keys,
                    WordScreen = typedScreen,
                };
            }
            return action;
        }

        private LayoutAction Backspace()
        {
            if (_keys.Count > 0)
            {
                RemoveLastCharacter();
                _undo = null;
                return LayoutAction.PassThrough;
            }

            if (_undo != null && UndoAndKeepWords)
            {
                if (_undo.Boundary.Length > 0)
                {
                    // An ordinary Backspace: delete the space. Undo is still one Backspace away.
                    _undo.Boundary = "";
                    if (_history.Count > 0) _history[^1].Separator = "";
                    return LayoutAction.PassThrough;
                }

                Undo undo = _undo;
                Reset();
                _keys.AddRange(undo.WordKeys);
                _wordLanguage = undo.SwitchBack;
                _keepWord = true;
                KeepAsTyped(undo.WordScreen);
                WordKeptAsTyped?.Invoke(undo.WordScreen);
                return new LayoutAction(true, undo.Converted.Length, undo.Original, SwitchTo: SwitchKeyboard ? undo.SwitchBack : null);
            }

            if (_history.Count > 0)
            {
                Word last = _history[^1];
                if (last.Separator.Length > 0)
                {
                    last.Separator = last.Separator[..^1];
                    return LayoutAction.PassThrough;
                }
                // Back into the previous word: keep following it.
                _history.RemoveAt(_history.Count - 1);
                _keys.AddRange(last.Keys);
                _wordLanguage = last.Language;
                _wordInvalid = false;
                RemoveLastCharacter();
            }
            return LayoutAction.PassThrough;
        }

        private void RemoveLastCharacter()
        {
            if (_wordLanguage == KeyboardLanguage.Greek)
            {
                if (_greek.IsDeadKey(_keys[^1])) { _wordInvalid = true; return; } // an accent waiting for its letter
                if (_keys.Count >= 2 && _greek.IsDeadKey(_keys[^2]))
                {
                    // Accent and letter are one character (ά) if they joined; otherwise we lose track.
                    if (_greek.Type(new[] { _keys[^2], _keys[^1] })?.Length != 1) { _wordInvalid = true; return; }
                    _keys.RemoveAt(_keys.Count - 1);
                }
            }
            _keys.RemoveAt(_keys.Count - 1);
        }

        /// <summary>Double Shift: retype the word being typed, or the last one, in the other language.</summary>
        private LayoutAction SwapLastWord()
        {
            _undo = null;
            if (_keys.Count > 0)
            {
                if (_wordInvalid) return LayoutAction.PassThrough;
                KeyboardLanguage other = Other(_wordLanguage);
                string? screen = Type(_keys, _wordLanguage);
                string? swapped = Type(_keys, other); // the word goes on: no final ς yet
                if (screen == null || swapped == null) return LayoutAction.PassThrough;
                _wordLanguage = other;
                _keepWord = true;
                _context = other;
                return new LayoutAction(true, screen.Length, swapped, SwitchTo: SwitchKeyboard ? other : null);
            }

            if (_history.Count > 0)
            {
                Word last = _history[^1];
                KeyboardLanguage other = Other(last.Language);
                // Back to what was typed is exactly that; to the other language, as a fix would write it.
                string? swapped = other == last.TypedIn ? Type(last.Keys, other) : Retype(last.Keys, other, last.Separator);
                if (swapped == null || !last.SeparatorPortable) return LayoutAction.PassThrough;
                if (other == last.TypedIn && UndoAndKeepWords)
                {
                    // Putting back what was typed: remember it, as with undo.
                    KeepAsTyped(swapped);
                    WordKeptAsTyped?.Invoke(swapped);
                }
                LayoutAction action = new LayoutAction(true, last.Screen.Length + last.Separator.Length, swapped + last.Separator, SwitchTo: SwitchKeyboard ? other : null);
                last.Screen = swapped;
                last.Language = other;
                last.Pending = false;
                _context = other;
                return action;
            }
            return LayoutAction.PassThrough;
        }

        private readonly record struct Judgement(WordKind Kind, Dominance Dominance, bool Accented, string? Greek, string? Latin);

        private Judgement Judge(List<PhysicalKey> keys)
        {
            string? greek = _greek.Type(keys);
            string? greekCore = greek == null ? null : TrimEnd(greek);
            bool accented = false;
            for (int i = 0; i + 1 < keys.Count && !accented; i++) accented = _greek.IsAccentedLetter(keys, i);

            string latin = EnglishKeyboard.Type(keys);
            string latinCore = TrimEnd(latin);
            string? latinWord = latinCore.Length > 0 && latinCore.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z') ? latinCore : null;

            (WordKind kind, Dominance dominance) = _lexicon.Judge(greekCore, latinWord, accented);
            return new Judgement(kind, dominance, accented, greekCore, latinWord);
        }

        private static Dominance DominanceOf(KeyboardLanguage language) =>
            language == KeyboardLanguage.Greek ? Dominance.Greek : Dominance.English;

        private static readonly HashSet<string> EnglishDeterminers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "a", "an", "my", "your", "his", "her", "its", "our", "their", "this", "that", "these", "those", "some", "any", "no", "every",
        };

        /// <summary>Whether the last word was "the", "my"… typed and left in English, with a space before this one.</summary>
        private bool AfterEnglishDeterminer(KeyboardLanguage typedIn) =>
            typedIn == KeyboardLanguage.English && _history.Count > 0 && _history[^1] is { Language: KeyboardLanguage.English, Separator: " " } last
            && EnglishDeterminers.Contains(last.Screen);

        /// <summary>Whether the line starts with a word real in both languages, still undecided and not yet in <paramref name="target"/>.</summary>
        private bool StartsUndecided(KeyboardLanguage target) =>
            _history.Count > 0 && _history[0] is { Pending: true, Undecided: true } start && start.Language != target
            && start.SeparatorPortable && start.Separator.Length > 0;

        /// <summary>The 's of "It's", the 'm of "I'm": no Greek word follows an apostrophe that way.</summary>
        private bool EnglishContractionEnd(int index) =>
            index > 0 && _history[index - 1].Separator == "'"
            && EnglishKeyboard.Type(_history[index].Keys).ToLowerInvariant() is "s" or "t" or "m" or "d" or "ll" or "re" or "ve";

        /// <summary>Capitalized and not all capitals: in the middle of a sentence, a name (San Francisco, Μαρκ).</summary>
        private static bool IsName(string word) =>
            word.Length >= 2 && char.IsUpper(word[0]) && word.Skip(1).Any(char.IsLower);

        /// <summary>Whether the keys type a Greek word on the Greek keyboard.</summary>
        private bool GreekReading(List<PhysicalKey> keys)
        {
            string? greek = _greek.Type(keys);
            return greek != null && greek.Length > 0 && greek.All(char.IsLetter) && _lexicon.IsGreekWord(greek);
        }

        /// <summary>Whether the word is a word at all, however rare, in the language it was typed in.</summary>
        private bool KnownAsTyped(Judgement judged, KeyboardLanguage typedIn) => typedIn == KeyboardLanguage.English
            ? judged.Latin != null && _lexicon.IsEnglishWord(judged.Latin)
            : judged.Greek != null && judged.Greek.Length > 0 && judged.Greek.All(char.IsLetter) && _lexicon.IsGreekWord(judged.Greek);

        /// <summary>Drops punctuation at the end: the Greek question mark (the Q key), a colon…</summary>
        private static string TrimEnd(string text)
        {
            int end = text.Length;
            while (end > 0 && !char.IsLetterOrDigit(text[end - 1])) end--;
            return text[..end];
        }

        private string? Type(List<PhysicalKey> keys, KeyboardLanguage language) =>
            language == KeyboardLanguage.English ? EnglishKeyboard.Type(keys) : _greek.Type(keys);

        /// <summary>
        /// The keys as the other layout types them, for a fix: in Greek a σ that ends the word becomes ς ("malakas",
        /// typed with S as in Greeklish, comes out μαλακας, not μαλακασ). No Greek word ends in σ.
        /// </summary>
        /// <param name="after">What follows the word: before a period, abbreviations keep their σ ("δισ.").</param>
        private string? Retype(List<PhysicalKey> keys, KeyboardLanguage language, string after = "")
        {
            string? text = Type(keys, language);
            if (language != KeyboardLanguage.Greek || text == null) return text;
            int last = text.Length - 1;
            while (last >= 0 && !char.IsLetter(text[last])) last--;
            string rest = text[(last + 1)..] + after;
            if (rest.StartsWith('.')) return text;
            return last >= 1 && text[last] == 'σ' && char.IsLetter(text[last - 1]) ? text[..last] + "ς" + text[(last + 1)..] : text;
        }

        private static KeyboardLanguage Other(KeyboardLanguage language) =>
            language == KeyboardLanguage.English ? KeyboardLanguage.Greek : KeyboardLanguage.English;

        private void AddToHistory(Word word, string separator, bool portable, bool lineEnds)
        {
            if (lineEnds)
            {
                ClearHistory();
                return;
            }
            word.Separator = separator;
            word.SeparatorPortable = portable;
            _history.Add(word);
            if (_history.Count > MaxHistory) _history.RemoveAt(0);
        }

        private void ClearHistory()
        {
            _history.Clear();
            _context = null;
        }
    }
}
