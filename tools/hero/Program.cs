using System.Globalization;
using System.Reflection;
using System.Security;
using System.Text;
using GreekFlow.Core.Layouts;
using GreekFlow.Tests;

// Draws docs/hero.svg: mixed Greek and English sentences typed key by key with the keyboard on the wrong
// language, and what GreekReFlow's real engine makes of each key press. Every frame is the engine's own
// output, so the animation can't promise more than the app does. Run from the repository root:
//   dotnet run --project tools/hero
// It prints, for the README's table, what each sentence looks like without GreekReFlow. Keep the two in step.

const KeyboardLanguage English = KeyboardLanguage.English, Greek = KeyboardLanguage.Greek;
(string Text, KeyboardLanguage Start)[] examples =
{
    ("Βάλε το laptop στη φόρτιση και κάνε restart.", English),
    ("Κάνε merge στο branch και στείλε μου το link.", Greek),
    ("Είδες το νέο post στο Instagram; Έχει ήδη 500 likes!", English),
    ("The meeting is moved to Friday, θα σας ενημερώσω.", Greek),
    ("Στείλε μου το report μέχρι την Παρασκευή, please.", English),
};
const double KeySeconds = 0.07, HoldSeconds = 2.0, BlankSeconds = 0.4;

LayoutLexicon lexicon = LayoutLexicon.LoadEmbedded();
MethodInfo keysFor = typeof(LayoutSimulator).GetMethod("KeysFor", BindingFlags.NonPublic | BindingFlags.Instance)!;

List<(double Start, double End, string Text, string Final, KeyboardLanguage Keyboard, int Example)> frames = new();
double time = 0;
for (int e = 0; e < examples.Length; e++)
{
    (string text, KeyboardLanguage start) = examples[e];
    LayoutSimulator typing = new LayoutSimulator(new LayoutFixer(lexicon, GreekKeyboard.Standard), GreekKeyboard.Standard, start);
    KeyboardLanguage meant = Greek;
    frames.Add((time, time += BlankSeconds, "", text, typing.Active, e));
    foreach (char c in text + " ")
    {
        // As TypeMixed: each word on the keyboard of its language, as the writer thinks it is.
        typing.Type(c.ToString(), MeantFor(c, ref meant));
        frames.Add((time, time += KeySeconds, typing.Text.TrimEnd(), text, typing.Active, e));
    }
    if (typing.Text.TrimEnd() != text) throw new Exception($"The engine gave \"{typing.Text}\" for \"{text}\"");
    var last = frames[^1];
    frames[^1] = (last.Start, time += HoldSeconds, last.Text, last.Final, last.Keyboard, e);
    Console.WriteLine($"{(start == English ? "EN" : "ΕΛ")} | {Raw(text, start)} | {text}");
}
double total = time;

// The language of the word a character belongs to, from the whole sentence: Greek letters mean Greek.
static KeyboardLanguage MeantFor(char c, ref KeyboardLanguage meant)
{
    if (c == ' ') return meant;
    if (char.IsLetter(c)) meant = c is >= 'Ά' and <= 'ώ' ? KeyboardLanguage.Greek : KeyboardLanguage.English;
    return meant;
}

// What the sentence looks like if the keyboard stays where it was and nothing fixes it.
string Raw(string text, KeyboardLanguage keyboard)
{
    LayoutSimulator dummy = new LayoutSimulator(new LayoutFixer(lexicon, GreekKeyboard.Standard), GreekKeyboard.Standard, keyboard);
    StringBuilder raw = new StringBuilder();
    KeyboardLanguage meant = Greek;
    List<PhysicalKey> pending = new();
    foreach (char c in text)
    {
        if (c == ' ') { raw.Append(' '); continue; }
        if (char.IsLetter(c)) meant = c is >= 'Ά' and <= 'ώ' ? Greek : English;
        PhysicalKey[] keys = (PhysicalKey[])keysFor.Invoke(dummy, new object[] { c, meant })!;
        raw.Append(keyboard == English ? string.Concat(keys.Select(k => EnglishKeyboard.Char(k))) : GreekKeyboard.Standard.Type(keys));
    }
    return raw.ToString();
}

string svgPath = Path.Combine("docs", "hero.svg");
StringBuilder svg = new StringBuilder();
string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
string Esc(string s) => SecurityElement.Escape(s);
const int W = 820, H = 250;
svg.Append($$"""
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {{W}} {{H}}" width="{{W}}" height="{{H}}" role="img" aria-label="Μικτά ελληνικά και αγγλικά, γραμμένα με το πληκτρολόγιο στη λάθος γλώσσα, διορθώνονται καθώς γράφονται: {{Esc(string.Join(" / ", examples.Select(x => x.Text)))}}">
  <defs>
    <linearGradient id="card" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#0E1A3A"/><stop offset="1" stop-color="#0A1024"/></linearGradient>
    <radialGradient id="glow" cx=".5" cy="0" r=".8"><stop offset="0" stop-color="#3D8BFF" stop-opacity=".30"/><stop offset="1" stop-color="#3D8BFF" stop-opacity="0"/></radialGradient>
  </defs>
  <style>
    text { font-family: "Segoe UI", -apple-system, BlinkMacSystemFont, Inter, Roboto, "Noto Sans", sans-serif; }
    .label { font-size: 13px; font-weight: 600; letter-spacing: 1.5px; fill: #3D8BFF; }
    .line { font-size: 27px; fill: #FFFFFF; }
    .wrong { fill: #FFB547; }
    .caret { fill: #3D8BFF; }
    .raw { font-family: ui-monospace, "Cascadia Code", Consolas, Menlo, monospace; font-size: 15px; fill: #6F82A8; }
    .chip { font-size: 13px; font-weight: 700; fill: #FFFFFF; text-anchor: middle; }
    .f { opacity: 0; animation: {{F(total)}}s step-end infinite both; }
    @media (prefers-reduced-motion: reduce) { .f { animation: none; } .still { opacity: 1; } }

""");
void Keyframes(string name, double start, double end) =>
    svg.Append($"    @keyframes {name} {{ 0% {{ opacity: 0 }} {F(start / total * 100)}% {{ opacity: 1 }} {F(end / total * 100)}% {{ opacity: 0 }} }}\n");
for (int i = 0; i < frames.Count; i++) Keyframes($"k{i}", frames[i].Start, frames[i].End);
for (int e = 0; e < examples.Length; e++) Keyframes($"e{e}", frames.First(f => f.Example == e).Start, frames.Last(f => f.Example == e).End);
svg.Append($"""
  </style>
  <rect width="{W}" height="{H}" rx="20" fill="url(#card)"/>
  <rect width="{W}" height="{H}" rx="20" fill="url(#glow)"/>
  <rect x=".5" y=".5" width="{W - 1}" height="{H - 1}" rx="19.5" fill="none" stroke="#FFFFFF" stroke-opacity=".08"/>

""");
int stillFrame = frames.FindIndex(f => f.Example == 0 && f.Text == examples[0].Text);
// What stays during a sentence: which keyboard it was typed on, and what it would look like without GreekReFlow.
for (int e = 0; e < examples.Length; e++)
{
    string label = examples[e].Start == English ? "ΤΟ ΠΛΗΚΤΡΟΛΟΓΙΟ ΕΜΕΙΝΕ ΣΤΑ ΑΓΓΛΙΚΑ" : "ΤΟ ΠΛΗΚΤΡΟΛΟΓΙΟ ΕΜΕΙΝΕ ΣΤΑ ΕΛΛΗΝΙΚΑ";
    svg.Append($"""  <g class="f{(e == 0 ? " still" : "")}" style="animation-name:e{e}"><text class="label" x="48" y="58">{label}</text>""");
    svg.Append($"""<text class="raw" x="48" y="206" xml:space="preserve">χωρίς το GreekReFlow: {Esc(Raw(examples[e].Text, examples[e].Start))}</text></g>""" + "\n");
}
// Each key press: the line as the engine leaves it, and the keyboard's language.
for (int i = 0; i < frames.Count; i++)
{
    var f = frames[i];
    string final = f.Final;
    int same = 0;
    while (same < f.Text.Length && same < final.Length && f.Text[same] == final[same]) same++;
    string right = f.Text[..same], wrong = f.Text[same..];
    bool greekKeyboard = f.Keyboard == Greek;
    svg.Append($"""  <g class="f{(i == stillFrame ? " still" : "")}" style="animation-name:k{i}">""");
    svg.Append($"""<rect x="{W - 112}" y="38" width="64" height="28" rx="14" fill="{(greekKeyboard ? "#1F6FEB" : "#2A3657")}"/><text class="chip" x="{W - 80}" y="57">{(greekKeyboard ? "ΕΛ" : "EN")}</text>""");
    svg.Append($"""<text class="line" x="48" y="140" xml:space="preserve">{Esc(right)}<tspan class="wrong">{Esc(wrong)}</tspan><tspan class="caret">|</tspan></text>""");
    svg.Append("</g>\n");
}
svg.Append("</svg>\n");
File.WriteAllText(svgPath, svg.ToString(), new UTF8Encoding(false));
Console.WriteLine($"{svgPath}: {frames.Count} frames, {F(total)} s, {new FileInfo(svgPath).Length / 1024} KB");
