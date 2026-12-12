<p align="center">
  <img width="125" height="125" alt="Untitled-1" src="https://github.com/user-attachments/assets/5f9697dd-87aa-4cdc-806e-ae09481698a9" />
</p>

# GreekFlow
GreekFlow is a zero-latency, 100% offline, real-time Greeklish-to-Greek input translation daemon for Windows.
Built on low-level Win32 keyboard hooks and in-memory lexical lookup tables, it intercepts Latin keystrokes at word boundaries (Space, Enter, punctuation) and replaces them with properly accented Greek characters—consuming 0% CPU at idle and requiring zero cloud roundtrips.
<p align="center">
  <img width="400" height="225" alt="2026-12-12 14-45-11 - Trim" src="https://github.com/user-attachments/assets/75861c5e-f561-4c32-be23-2250881ec558" />
</p>

# Design Philosophy
* Zero Latency: Input processing happens entirely in RAM. There are no network requests, no external API calls, and no perceptible delay between keystroke and output.
* Privacy by Architecture: Your keystrokes stay on your machine. GreekFlow has no telemetry, no analytics, and no network stack.
* Context-Aware Preservation: Common English terminology (e.g., commit, email, meeting, server) and proper nouns are automatically identified and preserved, eliminating the constant Alt + Shift context-switching tax.
* Get Out of the Way: No bloated Electron wrappers or intrusive windows. GreekFlow lives quietly in the Windows System Tray and stays out of your workflow until needed.


# Installation Instructions

1. Navigate to the Releases tab and download the latest standalone binary (GreekFlow.exe).
2. Ensure your active Windows input layout is set to English (US).
3. Execute GreekFlow.exe.

Note on Windows SmartScreen: Because this binary is self-published without a commercial EV code-signing certificate, Windows Defender SmartScreen will display an unrecognized publisher warning on initial launch. Select More info -> Run anyway.


# Building from Source

-> Prerequisites:
* Windows 10 / 11 (x64)
* .NET 8.0 SDK

-> Compile Standalone Binary:
On a Powershell Terminal, enter the following commands :

git clone https://github.com/YOUR_USERNAME/GreekFlow.git
cd GreekFlow
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

* The compiled single-file executable will be output to bin\Release\net8.0-windows\win-x64\publish\GreekFlow.exe.

# Author & License

Designed, Engineered and Developed by Efstathios Tsasakos.
Distributed under the GNU General Public License v3.0 (GPLv3). See LICENSE for full terms.
