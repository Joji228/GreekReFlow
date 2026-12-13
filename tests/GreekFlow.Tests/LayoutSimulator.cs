using System.Text;
using GreekFlow.Core.Layouts;

namespace GreekFlow.Tests;

/// <summary>
/// A person typing into a text box: they press the keys for what they mean to write, on the layout they
/// think is on; the layout that really is on decides what appears; and GreekFlow's fixes and keyboard
/// switches are applied as the app applies them.
/// </summary>
public sealed class LayoutSimulator
{
    private readonly LayoutFixer _fixer;
    private readonly GreekKeyboard _greek;
    private readonly Dictionary<char, PhysicalKey[]> _greekKeysFor;
    private readonly StringBuilder _text = new StringBuilder();
    private PhysicalKey? _pendingDead;

    public LayoutSimulator(LayoutFixer fixer, GreekKeyboard greek, KeyboardLanguage active)
    {
        _fixer = fixer;
        _greek = greek;
        Active = active;
        _greekKeysFor = BuildGreekKeys(greek);
    }

    /// <summary>The keyboard language that is really on.</summary>
    public KeyboardLanguage Active { get; private set; }
    public string Text => _text.ToString();
    public int Fixes { get; private set; }

    /// <summary>Types <paramref name="text"/> as someone who believes the keyboard is on <paramref name="meant"/>.</summary>
    public void Type(string text, KeyboardLanguage meant)
    {
        foreach (char c in text)
        {
            switch (c)
            {
                case ' ': Press(new LayoutKeyPress(LayoutKeyType.Space, Active)); break;
                case '\n': Press(new LayoutKeyPress(LayoutKeyType.Enter, Active)); break;
                case '\t': Press(new LayoutKeyPress(LayoutKeyType.Tab, Active)); break;
                case '\b': Press(new LayoutKeyPress(LayoutKeyType.Backspace, Active)); break;
                default:
                    PhysicalKey[]? keys = KeysFor(c, meant) ?? throw new ArgumentException($"Can't type '{c}' on the {meant} keyboard.");
                    foreach (PhysicalKey key in keys) Press(new LayoutKeyPress(LayoutKeyType.Key, Active, key));
                    break;
            }
        }
    }

    /// <summary>
    /// Types text that mixes the two languages, as someone who knows which language each word is in but
    /// not which keyboard is on: Greek words on what they think is Greek, the rest on what they think is English.
    /// </summary>
    public void TypeMixed(string text)
    {
        KeyboardLanguage meant = KeyboardLanguage.Greek;
        foreach (string token in SplitKeepingSpaces(text))
        {
            if (token.Any(IsGreekLetter)) meant = KeyboardLanguage.Greek;
            else if (token.Any(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z')) meant = KeyboardLanguage.English;
            Type(token, meant);
        }
    }

    /// <summary>Whether every word can be typed on the keyboard of its language.</summary>
    public bool CanTypeMixed(string text) => SplitKeepingSpaces(text).All(token =>
        CanType(token, token.Any(IsGreekLetter) ? KeyboardLanguage.Greek : KeyboardLanguage.English));

    public static bool IsGreekLetter(char c) => c is >= 'Ά' and <= 'ώ';

    private static IEnumerable<string> SplitKeepingSpaces(string text)
    {
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] is not (' ' or '\n')) continue;
            if (i > start) yield return text[start..i];
            yield return text[i].ToString();
            start = i + 1;
        }
        if (start < text.Length) yield return text[start..];
    }

    public void SwapLastWord() => Press(new LayoutKeyPress(LayoutKeyType.SwapLastWord, Active));

    /// <summary>Presses one key as it is, on the layout that is on (for random typing).</summary>
    public void PressRaw(LayoutKeyPress press) => Press(press);

    /// <summary>A click or an arrow key: the text stays, but GreekFlow starts over.</summary>
    public void Click() => Press(new LayoutKeyPress(LayoutKeyType.Other, Active));

    /// <summary>Whether every character can be typed on that keyboard.</summary>
    public bool CanType(string text, KeyboardLanguage meant) => text.All(c => c is ' ' or '\n' || KeysFor(c, meant) != null);

    private void Press(LayoutKeyPress press)
    {
        press = press with { Language = Active };
        LayoutAction action = _fixer.Process(press);
        if (!action.Swallow)
        {
            Apply(press);
            return;
        }

        Fixes++;
        if (action.SendKeyFirst) Apply(press);
        _pendingDead = null;
        if (action.Backspaces > _text.Length)
            throw new InvalidOperationException($"Asked to erase {action.Backspaces} characters with only {_text.Length} typed.");
        _text.Length -= action.Backspaces;
        _text.Append(action.Text);
        if (action.PressEnter) _text.Append('\n');
        if (action.ReplayKey) Apply(press);
        if (action.SwitchTo != null) Active = action.SwitchTo.Value;
    }

    /// <summary>What the key does in the text box, on the layout that is on.</summary>
    private void Apply(LayoutKeyPress press)
    {
        if (_pendingDead != null && press.Type is LayoutKeyType.Space or LayoutKeyType.Enter or LayoutKeyType.Tab)
        {
            // Windows: an accent key then Space types the accent alone and no space; before Enter or Tab, the accent and the key.
            _text.Append(_greek.AccentAlone(_pendingDead.Value));
            _pendingDead = null;
            if (press.Type == LayoutKeyType.Space) return;
        }
        switch (press.Type)
        {
            case LayoutKeyType.Space: _text.Append(' '); return;
            case LayoutKeyType.Enter: _text.Append('\n'); return;
            case LayoutKeyType.Tab: _text.Append('\t'); return;
            case LayoutKeyType.Backspace: if (_text.Length > 0) _text.Length--; return;
            case LayoutKeyType.Key: break;
            default: return;
        }

        if (Active == KeyboardLanguage.English)
        {
            _text.Append(EnglishKeyboard.Char(press.Key));
            return;
        }
        if (_greek.IsDeadKey(press.Key) && _pendingDead == null)
        {
            _pendingDead = press.Key;
            return;
        }
        PhysicalKey[] keys = _pendingDead != null ? new[] { _pendingDead.Value, press.Key } : new[] { press.Key };
        _pendingDead = null;
        _text.Append(_greek.Type(keys) ?? "?");
    }

    private PhysicalKey[]? KeysFor(char c, KeyboardLanguage meant)
    {
        if (meant == KeyboardLanguage.Greek) return _greekKeysFor.GetValueOrDefault(c);
        for (char code = (char)32; code < 127; code++)
            foreach (bool shift in new[] { false, true })
                if (EnglishKeyboard.Char(new PhysicalKey(code, shift)) == c) return new[] { new PhysicalKey(code, shift) };
        return null;
    }

    /// <summary>For each character the Greek layout can type, the keys that type it (΄ + α for ά).</summary>
    private static Dictionary<char, PhysicalKey[]> BuildGreekKeys(GreekKeyboard greek)
    {
        Dictionary<char, PhysicalKey[]> keys = new Dictionary<char, PhysicalKey[]>();
        List<PhysicalKey> all = new List<PhysicalKey>();
        for (char code = (char)32; code < 127; code++)
            foreach (bool shift in new[] { false, true })
                if (greek.Knows(new PhysicalKey(code, shift))) all.Add(new PhysicalKey(code, shift));

        foreach (PhysicalKey key in all.Where(k => !greek.IsDeadKey(k)))
            if (greek.Type(new[] { key }) is { Length: 1 } s) keys.TryAdd(s[0], new[] { key });
        foreach (PhysicalKey dead in all.Where(greek.IsDeadKey))
            foreach (PhysicalKey key in all.Where(k => !greek.IsDeadKey(k)))
                if (greek.Type(new[] { dead, key }) is { Length: 1 } s) keys.TryAdd(s[0], new[] { dead, key });
        return keys;
    }
}
