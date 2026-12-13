**Greek typing, fixed as you go.** Type Greeklish on an English keyboard and every word turns into proper Greek, with accents. Or type Greek on the Greek keyboard, and words typed while Windows was on the wrong language are fixed for you.

### Download
1. Download **GreekReFlow-win-x64.zip** below.
2. Unzip it and double-click **GreekReFlow.exe**. No installer.
3. If Windows says *"Windows protected your PC"*, click **More info → Run anyway**. The exe isn't code-signed yet, so Windows doesn't recognize the publisher.

Windows 10 or 11, 64-bit. Nothing else to install.

### What's new in 1.2.4
- **Fixed in Chrome's and Edge's address bar.** A fixed word no longer keeps its first letter there (`ti` gave `tτι`): the grey suggestion after what you type is cleared first.
- **A shorter right-click menu**, with no submenus: on/off, keep off in an app, Settings…, How to use, About, Exit. Every setting is in the settings window.
- **Double Shift is shown in the settings window:** missed a word? Press Shift twice to swap it.

### What's new in 1.2.3
- **Light look by default**, with Dark or Like Windows under Settings → Look.
- **A clearer on/off pill**, a quarter bigger and near the top of the screen: the logo, GreekReFlow and an ON or OFF badge.

### What's new in 1.2.2
- **All settings in one window.** Click the α in the tray and every setting is there, in groups: on/off, what it does, typing, general, and your word lists. Changes apply at once.
- **Pick your own on/off shortcut.** Shift+Space is still the default; click **Change** in the settings window and press another, such as Ctrl+Alt+G or F8.
- **Right-click the α** for the quick menu, the same as before. It also has **All settings…** under Settings.

### What's new in 1.2.1
- **"Keep off in…" names the right app at once.** Click into an app, then the α: it offers that app straight away, without typing there first, and names it correctly (the Claude app and Claude Code are no longer mixed up).
- **Backspace just deletes.** Undoing a fix with Backspace twice is now an option under Settings, off by default, so deleting text never adds words to your list of words to leave alone.
- **About GreekReFlow** is now in the main menu, just above Exit, with a **Check for updates** button.

### What's new in 1.2
- **New name: GreekReFlow.** Your settings and word lists come along by themselves.
- **Fix the keyboard language.** The new main mode, first in the welcome window (Greeklish is still there, one click away): type Greek on the Greek keyboard, and when Windows was on the wrong language the word is retyped right (`kalhm;era` → καλημέρα, `ηελλο` → hello) and the keyboard switches for you. Accents, capitals and the Greek question mark are typed as on screen.
- **Shift, Shift** swaps the last word to the other language.
- **Careful with passwords.** What you type into an empty box and end with Enter or Tab is left alone.
- **Light.** The keyboard fix mode needs about a quarter of the memory of the Greeklish mode.

### What's new in 1.1
- **More words right.** Better accents, punctuation-aware (`(kala)` → (καλά)), elisions (`s'agapw` → σ'αγαπώ), and fewer English words turned Greek by mistake.
- **New look.** New icon, a small on/off pill, light and dark mode, and a tray menu with settings: start with Windows, sounds, Greek question mark (`?` becomes `;`), words to keep, apps to skip.
- **Undo a word** with Backspace twice. It's remembered.
- **A third of the memory** of 1.0.1.
- **Updates itself.** When a new version is out, click the α and choose **Update**. It's checked against its checksum before it replaces the old exe.
- **Start with Windows** is now off by default. Turn it on in the first window or from the tray.

### Safe to run
Your typing never leaves your PC and nothing is logged. The only thing GreekReFlow goes online for is a daily look at this repo's releases for a new version (turn it off under Settings). It listens to the keyboard because that's how it sees what you type, which is also why some antivirus tools may flag it as a false positive. The full source is in this repo, and the exe is built from it by GitHub Actions (see the SHA-256 checksums below).
