<p align="center">
  <img width="125" height="125" alt="Untitled-1" src="https://github.com/user-attachments/assets/5f9697dd-87aa-4cdc-806e-ae09481698a9" />
</p>

# GreekFlow
GreekFlow is a zero-latency, 100% offline, real-time Greeklish-to-Greek input translation daemon for Windows.
Built on low-level Win32 keyboard hooks and in-memory lexical lookup tables, it intercepts Latin keystrokes at word boundaries (Space, Enter, punctuation) and replaces them with properly accented Greek characters-consuming 0% CPU at idle and requiring zero cloud roundtrips.
<p align="center">
  <img width="400" height="225" alt="2026-12-12 14-45-11 - Trim" src="https://github.com/user-attachments/assets/75861c5e-f561-4c32-be23-2250881ec558" />
</p>

# Design Philosophy
* Zero Latency: Input processing happens entirely in RAM. There are no network requests, no external API calls, and no perceptible delay between keystroke and output.
* Privacy by Architecture: Your keystrokes stay on your machine. GreekFlow has no telemetry, no analytics, and no network stack.
* Context-Aware Preservation: Common English terminology (e.g., commit, email, meeting, server) and proper nouns are automatically identified and preserved, eliminating the constant Alt + Shift context-switching tax.
* Easy to Undo, Learns From It: If a word comes out wrong, press Backspace twice right after it (the first one deletes the space) to get back exactly what you typed. Finish the word with Space and GreekFlow remembers it and leaves it alone from then on. The list lives in %AppData%\GreekFlow\kept-words.txt; open it from the tray menu (Words Kept as Typed…) to remove entries.
* Off Where You Don't Want It: List programs (terminals, code editors, password managers, games) in %AppData%\GreekFlow\excluded-apps.txt, or open it from the tray menu (Apps Where GreekFlow Is Off…), and GreekFlow leaves typing in them alone.
* Get Out of the Way: No bloated Electron wrappers or intrusive windows. GreekFlow lives quietly in the Windows System Tray and stays out of your workflow until needed.


# Installation Instructions

1. Navigate to the Releases tab and download the latest standalone binary (GreekFlow.exe).
2. Ensure your active Windows input layout is an English one (US, UK, US-International…).
3. Execute GreekFlow.exe.

Note on Windows SmartScreen: Because this binary is self-published without a commercial EV code-signing certificate, Windows Defender SmartScreen will display an unrecognized publisher warning on initial launch. Select More info -> Run anyway.


# Building from Source

-> Prerequisites:
* Windows 10 / 11 (x64)
* .NET 10.0 SDK

-> Compile Standalone Binary:
On a Powershell Terminal, enter the following commands :

git clone https://github.com/Tsasa2002/GreekFlow.git
cd GreekFlow
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

* The compiled single-file executable will be output to bin\Release\net10.0-windows\win-x64\publish\GreekFlow.exe.

# Project Layout & Tests

Every push runs the tests and builds GreekFlow.exe with GitHub Actions (.github/workflows/build.yml). Pushing a tag such as v1.1.0 also attaches the executable to a GitHub Release.

* GreekFlow.csproj (repository root): the Windows tray app and keyboard hook.
* GreekFlow.Core: the Greeklish-to-Greek conversion engine, the keyboard logic (when to replace a word, Backspace undo) and the embedded dictionaries. It has no Windows dependencies.
* GreekFlow.Tests: xUnit tests, including an accuracy benchmark that writes the 3,000 most common Greek words in Greeklish and checks they convert back.

The tests run on Windows, macOS or Linux:

dotnet test GreekFlow.Tests

To see the benchmark numbers and the words it gets wrong:

dotnet test GreekFlow.Tests --logger "console;verbosity=detailed"

# How Words Are Chosen

Many Greeklish spellings fit several Greek words (tyxh could be τύχη or τείχη). GreekFlow scores every dictionary word that sounds like what you typed by how common it is, minus a penalty for each letter that differs from your spelling. So tyxh gives τύχη (you typed y and h, and it is the common word), and loipon gives λοιπόν rather than λιπών.

# Dictionary Data

* GreekFlow.Core/Data/el_freq.txt and en.txt are word-frequency lists from [hermitdave/FrequencyWords](https://github.com/hermitdave/FrequencyWords) (OpenSubtitles 2018), licensed [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). el_freq.txt keeps only the words also found in el.txt; tools/make_el_freq.py rebuilds it.

# Author & License

Designed, Engineered and Developed by Efstathios Tsasakos.
Distributed under the GNU General Public License v3.0 (GPLv3). See LICENSE for full terms.
