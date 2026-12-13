<p align="center">
  <img src="docs/logo.svg" width="88" alt="">
</p>

<h1 align="center">GreekFlow</h1>

<p align="center">
  <b>Greeklish in. Greek out.</b><br>
  <sub>Offline · Instant · No install · Open source</sub>
</p>

<p align="center">
  <img src="docs/hero.svg" width="720" alt="Kalimera ti kaneis turns into Καλημέρα τι κάνεις as you type">
</p>

## Get it

Download **GreekFlow-win-x64.zip** from [Releases](../../releases/latest), unzip, and run **GreekFlow.exe**. No installer, no account, nothing to set up.

<sub>Windows may warn about an unknown publisher because the exe isn't code-signed. Click <b>More info → Run anyway</b>.</sub>

## Use it

Keep your keyboard on English and type. Each word turns Greek the moment you finish it.

| Shortcut | What it does |
| --- | --- |
| <kbd>Shift</kbd> + <kbd>Space</kbd> | On / off |
| <kbd>Backspace</kbd> × 2 | Undo a word. GreekFlow remembers and leaves it alone. |
| Click the **α** in the tray | Settings, help, updates. Greek question mark: `?` becomes `;` |

## Why it feels right

- **Real accents.** `tyxh` → τύχη, `loipon` → λοιπόν. It picks the word Greeks actually write.
- **English stays English.** `email`, `meeting`, `Google`, `lol` pass straight through.
- **Names too.** `Maria` → Μαρία, `Giorgos` → Γιώργος.
- **Punctuation-aware.** `(kala)` → (καλά), `s'agapw` → σ'αγαπώ.
- **Private by design.** Your typing never leaves your PC and nothing is logged. The only thing it goes online for is a daily look for a new version, which you can turn off.
- **Updates itself.** When a new version is out, click the α and choose **Update**.
- **Light.** One exe in the tray, idle when you aren't typing.

## Build

```powershell
dotnet publish GreekFlow.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

The engine has no Windows code, so `dotnet test GreekFlow.Tests` runs anywhere. It includes a benchmark: **91%** of the 3,000 most common Greek words come back exactly right from phonetic Greeklish, **96%** from spelling-style Greeklish.

## License

[GPLv3](LICENSE). Based on the original GreekFlow by Efstathios Tsasakos. Word frequencies from [FrequencyWords](https://github.com/hermitdave/FrequencyWords) (CC BY-SA 4.0). Icon letter from [Inter](https://rsms.me/inter/) (OFL).
