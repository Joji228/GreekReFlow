<p align="center">
  <img src="docs/logo.svg" width="88" alt="">
</p>

<h1 align="center">GreekReFlow</h1>

<p align="center">
  <b>Greek typing, fixed as you go.</b><br>
  <sub>Offline · Instant · No install · Open source</sub>
</p>

<p align="center">
  <img src="docs/hero.svg" width="720" alt="Kalimera sas turns into Καλημέρα σας as you type">
</p>

## Get it

Download **GreekReFlow-win-x64.zip** from [Releases](../../releases/latest), unzip, and run **GreekReFlow.exe**. No installer, no account, nothing to set up.

<sub>Windows may warn about an unknown publisher because the exe isn't code-signed. Click <b>More info → Run anyway</b>.</sub>

## Two ways to use it

Pick one in the first window. You can switch any time from the tray: click the **α**, then **Settings**.

**Greeklish → Greek.** Keep the keyboard on English and type Greeklish. Each word turns Greek the moment you finish it.

| You type | You get |
| --- | --- |
| `Kalimera sas` | Καλημέρα σας |
| `ta leme sto meeting` | τα λέμε στο meeting |
| `Tha sas enimeroso avrio` | Θα σας ενημερώσω αύριο |

**Fix the keyboard language.** Type Greek on the Greek keyboard as usual. If Windows was still on the other language, the word is retyped right and the keyboard switches for you, in both directions.

| Keyboard on | You type | You get |
| --- | --- | --- |
| English | `kalhm;era` | καλημέρα |
| Greek | `ηελλο` | hello |

## Shortcuts

| Shortcut | What it does |
| --- | --- |
| <kbd>Shift</kbd> + <kbd>Space</kbd> | On / off |
| <kbd>Backspace</kbd> × 2 | Undo a word. GreekReFlow remembers and leaves it alone. |
| <kbd>Shift</kbd>, <kbd>Shift</kbd> | Keyboard fix: swap the last word to the other language |
| Click the **α** in the tray | Settings, help, updates |

## Why it feels right

- **Real accents.** `tyxh` → τύχη, `loipon` → λοιπόν. It picks the word Greeks actually write.
- **English stays English.** `email`, `meeting`, `Google`, `report` pass straight through, even in the middle of Greek.
- **Names too.** `Maria` → Μαρία, `Giorgos` → Γιώργος.
- **Careful with passwords.** What you type into an empty box and end with Enter or Tab is left alone, and so are words with numbers and e-mail or web addresses.
- **Private by design.** Your typing never leaves your PC and nothing is logged. The only thing it goes online for is a daily look for a new version, which you can turn off.
- **Updates itself.** When a new version is out, click the α and choose **Update**.
- **Light.** One exe in the tray, idle when you aren't typing.

## Build

```powershell
dotnet publish GreekFlow.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

The engine has no Windows code, so `dotnet test GreekFlow.Tests` runs anywhere. It includes benchmarks: **91%** of the 3,000 most common Greek words come back exactly right from phonetic Greeklish, **96%** from spelling-style Greeklish, and with the keyboard on the wrong language, **99.98%** of Greek words and **99.2%** of English words come back right (measured on the Universal Dependencies Greek and English treebanks).

## License

[GPLv3](LICENSE). Word frequencies from [FrequencyWords](https://github.com/hermitdave/FrequencyWords) (CC BY-SA 4.0). Icon letter from [Inter](https://rsms.me/inter/) (OFL).

## Credits

GreekReFlow is built on [**GreekFlow**](https://github.com/Tsasa2002/GreekFlow) by **Efstathios Tsasakos**, who created the original app and its Greeklish engine. Thank you for making it and sharing it as open source.
