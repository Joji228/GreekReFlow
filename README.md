<p align="center">
  <img src="docs/logo.svg" width="88" alt="">
</p>

<h1 align="center">GreekReFlow</h1>

<p align="center">
  <b>Typed with the keyboard on the wrong language? Fixed as you go.</b><br>
  <sub>Offline · Instant · No install · Open source</sub>
</p>

<p align="center">
  <a href="https://github.com/Joji228/GreekReFlow/releases/latest/download/GreekReFlow-win-x64.zip"><img src="https://img.shields.io/github/v/release/Joji228/GreekReFlow?style=for-the-badge&logo=windows&logoColor=white&label=Download%20for%20Windows&color=2563eb" alt="Download GreekReFlow for Windows"></a>
</p>

<p align="center">
  <img src="docs/hero.svg" width="720" alt="Kalhm;era saw, typed with the keyboard left on English, turns into Καλημέρα σας as you type">
</p>

## Get it

Click **Download for Windows** above to get **GreekReFlow-win-x64.zip** (it's also on the [Releases](../../releases/latest) page), unzip it, and run **GreekReFlow.exe**. No installer, no account, nothing to set up.

<sub>Windows may warn about an unknown publisher because the exe isn't code-signed. Click <b>More info → Run anyway</b>.</sub>

## What it does

You type Greek on the Greek keyboard, but Windows was still on English, or the other way round. GreekReFlow notices the moment you finish the word, retypes it in the right language and switches the keyboard for you, in both directions.

| Keyboard left on | You type | You get |
| --- | --- | --- |
| English | `Kalhm;era saw` | Καλημέρα σας |
| Greek | `Τηε ρεπορτ ισ ρεαδυ` | The report is ready |
| English | `Ta l;eme sto meeting` | Τα λέμε στο meeting |

Accents, capitals, the Greek question mark and the 220 and 319 Greek keyboards are all typed as you meant them. English words inside Greek, like `meeting`, stay English.

**Or type Greeklish.** Prefer to keep the keyboard on English and write Greeklish? Choose it in the first window, or later from the tray (click the **α**). Each word turns Greek the moment you finish it: `Me ektimisi` → Με εκτίμηση.

## Shortcuts

| Shortcut | What it does |
| --- | --- |
| <kbd>Shift</kbd> + <kbd>Space</kbd> | On / off (you can pick another shortcut in the settings window) |
| <kbd>Backspace</kbd> × 2 | Optional, turn it on under **Settings**: undo a fix and leave that word alone from then on. |
| <kbd>Shift</kbd>, <kbd>Shift</kbd> | Swap the last word to the other language (keyboard fix) |
| Click the **α** in the tray | All settings in one window |
| Right-click the **α** | Quick menu: on/off, keep off in an app, settings, help, exit |

## Why it feels right

- **Accurate.** On 2,221 real Greek sentences typed with the keyboard left on English, 99.98% of words come back right, and 99.97% of English typed on the right keyboard is left alone.
- **English stays English.** `email`, `meeting`, `Google`, `report` pass straight through, even in the middle of Greek.
- **Greeklish with real accents.** `tyxh` → τύχη, `loipon` → λοιπόν, `Maria` → Μαρία.
- **Careful with passwords.** What you type into an empty box and end with Enter or Tab is left alone, and so are words with numbers and e-mail or web addresses.
- **Private by design.** Your typing never leaves your PC and nothing is logged. The only thing it goes online for is a daily look for a new version, which you can turn off.
- **Updates itself.** When a new version is out, click the α and choose **Update**.
- **Light.** One exe in the tray, idle when you aren't typing.

## Build

```powershell
dotnet publish src/GreekReFlow -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

The engine has no Windows code, so `dotnet test tests/GreekFlow.Tests` runs anywhere. It includes benchmarks: **91%** of the 3,000 most common Greek words come back exactly right from phonetic Greeklish, **96%** from spelling-style Greeklish, and with the keyboard on the wrong language, **99.98%** of Greek words and **99.2%** of English words come back right (measured on the Universal Dependencies Greek and English treebanks).

## License

[GPLv3](LICENSE). Word frequencies from [FrequencyWords](https://github.com/hermitdave/FrequencyWords) (CC BY-SA 4.0). Icon letter from [Inter](https://rsms.me/inter/) (OFL).

## Credits

GreekReFlow is built on [**GreekFlow**](https://github.com/Tsasa2002/GreekFlow) by **Efstathios Tsasakos**, who created the original app and its Greeklish engine. Thank you for making it and sharing it as open source.
