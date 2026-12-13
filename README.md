<p align="center">
  <img src="docs/logo.png" width="96" alt="GreekFlow logo">
</p>

<h1 align="center">GreekFlow</h1>

<p align="center">
  <b>Type Greeklish. Get Greek.</b><br>
  Real-time Greeklish → Greek for Windows. Offline, instant, invisible.
</p>

<p align="center">
  <code>Kalimera ti kaneis</code> &nbsp;→&nbsp; <b>Καλημέρα τι κάνεις</b><br>
  <code>8elw na se dw avrio</code> &nbsp;→&nbsp; <b>θέλω να σε δω αύριο</b>
</p>

<p align="center">
  <img width="400" alt="GreekFlow in action" src="https://github.com/user-attachments/assets/75861c5e-f561-4c32-be23-2250881ec558" />
</p>

## Why it's nice

- **Instant.** Each word turns Greek the moment you press Space. No lag, no cloud.
- **Private.** Runs 100% on your PC. Your keystrokes never leave it.
- **Gets the accents right.** Picks the word Greeks actually use: `tyxh` → τύχη, `loipon` → λοιπόν.
- **Leaves English alone.** `email`, `Google`, `lol`, `github` stay as typed.
- **Forgiving.** Wrong word? Backspace twice and it's back, and GreekFlow remembers.
- **Tiny.** Lives in the tray and sits at 0% CPU while you're not typing.

## Get started

1. Download **GreekFlow.exe** from [Releases](../../releases).
2. Keep your Windows keyboard on English.
3. Run it, and start typing.

> Windows may say "Windows protected your PC" because the app isn't code-signed. Click **More info → Run anyway**.

| Shortcut | What it does |
| --- | --- |
| <kbd>Shift</kbd> + <kbd>Space</kbd> | Turn GreekFlow on or off |
| <kbd>Backspace</kbd> × 2 | Undo the last word and keep it as typed |
| <kbd>Alt</kbd> + <kbd>Shift</kbd> | Switch to the Greek keyboard (GreekFlow pauses) |

Right-click the tray icon to start with Windows, turn GreekFlow off in a specific app, or edit the words it keeps as typed.

## Build it

```powershell
dotnet publish GreekFlow.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

The engine and its tests run anywhere: `dotnet test GreekFlow.Tests`. Every push is tested and built by GitHub Actions, and a `v*` tag publishes a release.

<details>
<summary><b>How it picks words</b></summary>
<br>

Greeklish is ambiguous: `tyxh` could be τύχη or τείχη. GreekFlow finds every dictionary word that *sounds* like what you typed, then scores each one by how common it is, minus a penalty for every letter that differs from your spelling. On the 3,000 most common Greek words it gets **91%** right when typed phonetically and **96%** with spelling-style Greeklish.

| Folder | What's inside |
| --- | --- |
| `/` | The Windows tray app and keyboard hook |
| `GreekFlow.Core` | The conversion engine and dictionaries (no Windows code) |
| `GreekFlow.Tests` | Unit tests and the accuracy benchmark |

</details>

## License

[GPLv3](LICENSE). Based on GreekFlow by Efstathios Tsasakos. Word frequencies from [FrequencyWords](https://github.com/hermitdave/FrequencyWords) (OpenSubtitles 2018, CC BY-SA 4.0).
