using System.Runtime;
using System.Runtime.InteropServices;
using GreekFlow.Core;
using GreekFlow.Core.Layouts;
using static GreekFlow.Mac.Native;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac
{
    /// <summary>
    /// The Mac counterpart of the Windows Program.cs: watches the keyboard through an event tap, hands each key to the
    /// engine (GreekFlow.Core), and carries out what it says: erase, retype, switch the keyboard. Everything runs on
    /// the main thread, in the main run loop.
    /// </summary>
    internal static unsafe class MacApp
    {
        public static readonly MacSettings Settings = MacSettings.Load();
        public static bool Enabled { get; private set; } = true;
        public static bool HasPermission { get; private set; }
        public static bool HasGreekKeyboard { get; private set; } = true;

        public static readonly string KeptWordsPath = Path.Combine(MacSettings.Folder, "kept-words.txt");
        private static readonly object KeptWordsFileLock = new object();
        private static DateTime _keptWordsStamp;

        private static IntPtr _tap;
        private static IntPtr _retryTimer;

        // Greeklish mode
        private static GreeklishConverter? _converter;
        private static KeystrokeProcessor? _processor;

        // Keyboard fix mode
        private static LayoutLexicon? _layoutLexicon;
        private static LayoutFixer? _layoutFixer;
        private static string? _greekId, _englishId; // the keyboards the user uses, to switch back to the same ones
        private static readonly DoubleShift _doubleShift = new DoubleShift();
        private static bool _shiftDown;

        // Right after GreekReFlow switches the keyboard, macOS may still report the old one for a moment.
        private static KeyboardLanguage? _switchedTo;
        private static long _switchedUntil;

        // A switch that waits a moment, so keys already sent are typed with the old keyboard; keys the user types
        // meanwhile are held and replayed once it has switched, so they land in the new language.
        private static KeyboardLanguage? _deferredSwitch;
        private static readonly List<IntPtr> _heldKeys = new List<IntPtr>();
        private static IntPtr _switchTimer;
        private const double SwitchDelaySeconds = 0.06;

        private static int _lastFrontPid;
        private static readonly Dictionary<int, string?> _bundleIds = new Dictionary<int, string?>();

        public static event Action? StateChanged;

        /// <summary>Loads the engine for the chosen mode and starts watching the keyboard (or waits for permission).</summary>
        /// <summary>False if the dictionaries couldn't be loaded (see <see cref="LoadProblem"/>).</summary>
        public static bool Start()
        {
            L.English = Settings.English;
            if (!LoadEngine(Settings.Mode)) return false;
            ReleaseLoadingMemory();
            TryStartTap();
            return true;
        }

        /// <summary>
        /// Asks macOS for what is missing, Accessibility first and then Input Monitoring: its own prompt, and the page of
        /// System Settings where it is turned on. The welcome guide's and the menu's button.
        /// </summary>
        public static void AskForPermission()
        {
            if (!IsTrusted)
            {
                IntPtr key = Global(ApplicationServices, "kAXTrustedCheckOptionPrompt");
                IntPtr value = Global(CoreFoundation, "kCFBooleanTrue");
                IntPtr options = CFDictionaryCreate(IntPtr.Zero, &key, &value, 1,
                    GlobalAddress(CoreFoundation, "kCFTypeDictionaryKeyCallBacks"), GlobalAddress(CoreFoundation, "kCFTypeDictionaryValueCallBacks"));
                AXIsProcessTrustedWithOptions(options); // adds GreekReFlow to the list, under "Recently requested"
                CFRelease(options);
                Native.Open("x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility");
            }
            else if (!CanListen)
            {
                CGRequestListenEventAccess();
                Native.Open("x-apple.systempreferences:com.apple.preference.security?Privacy_ListenEvent");
            }
            TryStartTap();
        }

        /// <summary>Accessibility: needed to change what is typed.</summary>
        public static bool IsTrusted => AXIsProcessTrustedWithOptions(IntPtr.Zero) != 0;

        /// <summary>Input Monitoring: without it macOS quietly hides the keys from the event tap, even with Accessibility.</summary>
        public static bool CanListen => CGPreflightListenEventAccess() != 0;

        /// <summary>Accessibility is granted but Input Monitoring is not (yet).</summary>
        public static bool NeedsInputMonitoring => IsTrusted && !CanListen;

        // A permission was missing when this copy started: macOS only applies it to a fresh start.
        private static bool _startedWithout;
        private static (bool, bool)? _shownState;

        // ---- Permission and the event tap ----

        /// <summary>
        /// Watching and typing keys needs both Accessibility and Input Monitoring. Until the user grants them, look
        /// again every two seconds; once they are, start again by itself, as macOS only applies them to a new start.
        /// </summary>
        private static void TryStartTap()
        {
            if (_tap != IntPtr.Zero) return;
            bool granted = IsTrusted && CanListen;
            if (granted && _startedWithout && Updater.AppBundle is string app)
            {
                // Granted while running: open a fresh copy, which gets the keys.
                Relaunch(app);
                return;
            }

            const ulong mask = (1UL << (int)kCGEventKeyDown) | (1UL << (int)kCGEventKeyUp) | (1UL << (int)kCGEventFlagsChanged)
                | (1UL << (int)kCGEventLeftMouseDown) | (1UL << (int)kCGEventRightMouseDown) | (1UL << (int)kCGEventOtherMouseDown);
            if (granted) _tap = CGEventTapCreate(kCGSessionEventTap, kCGHeadInsertEventTap, kCGEventTapOptionDefault, mask, &OnEvent, IntPtr.Zero);
            HasPermission = _tap != IntPtr.Zero;
            if (!HasPermission)
            {
                if (!granted) _startedWithout = true;
                if (_retryTimer == IntPtr.Zero)
                {
                    _retryTimer = CFRunLoopTimerCreate(IntPtr.Zero, CFAbsoluteTimeGetCurrent() + 2, 2, 0, 0, &OnRetryTimer, IntPtr.Zero);
                    CFRunLoopAddTimer(CFRunLoopGetMain(), _retryTimer, Global(CoreFoundation, "kCFRunLoopCommonModes"));
                }
                // Tell the menu and windows only when something changed, not every two seconds.
                (bool, bool) state = (IsTrusted, CanListen);
                if (state != _shownState)
                {
                    _shownState = state;
                    StateChanged?.Invoke();
                }
                return;
            }

            if (_retryTimer != IntPtr.Zero)
            {
                CFRunLoopTimerInvalidate(_retryTimer);
                CFRelease(_retryTimer);
                _retryTimer = IntPtr.Zero;
            }
            IntPtr source = CFMachPortCreateRunLoopSource(IntPtr.Zero, _tap, 0);
            CFRunLoopAddSource(CFRunLoopGetMain(), source, Global(CoreFoundation, "kCFRunLoopCommonModes"));
            CFRelease(source);
            CGEventTapEnable(_tap, 1);
            StateChanged?.Invoke();
        }

        /// <summary>Raised just before GreekReFlow quits to start again (the app shuts down its windows).</summary>
        public static event Action? Relaunching;

        private static void Relaunch(string app)
        {
            System.Diagnostics.ProcessStartInfo start = new System.Diagnostics.ProcessStartInfo("/bin/sh") { UseShellExecute = false };
            start.ArgumentList.Add("-c");
            start.ArgumentList.Add("sleep 1; /usr/bin/open -n \"$0\"");
            start.ArgumentList.Add(app);
            System.Diagnostics.Process.Start(start)?.Dispose();
            if (Relaunching != null) Relaunching(); else Environment.Exit(0);
        }

        [UnmanagedCallersOnly]
        private static void OnRetryTimer(IntPtr timer, IntPtr info)
        {
            try { TryStartTap(); }
            catch (Exception ex) { ErrorLog.Write(ex); }
        }

        [UnmanagedCallersOnly]
        private static IntPtr OnEvent(IntPtr proxy, uint type, IntPtr evt, IntPtr info)
        {
            try
            {
                return HandleEvent(type, evt) ? IntPtr.Zero : evt;
            }
            catch (Exception ex)
            {
                // Let the key through unchanged and start over; note the error for a bug report.
                try { ResetEngines(); } catch { /* reset on the next word anyway */ }
                ErrorLog.Write(ex);
                return evt;
            }
        }

        /// <summary>True to swallow the event.</summary>
        private static bool HandleEvent(uint type, IntPtr evt)
        {
            if (type is kCGEventTapDisabledByTimeout or kCGEventTapDisabledByUserInput)
            {
                // macOS turns a slow tap off; turn it back on.
                if (_tap != IntPtr.Zero) CGEventTapEnable(_tap, 1);
                ResetEngines();
                return false;
            }
            if (CGEventGetIntegerValueField(evt, kCGEventSourceUserData) == Typer.Marker) return false;

            if (type is kCGEventLeftMouseDown or kCGEventRightMouseDown or kCGEventOtherMouseDown)
            {
                // A click can move the caret: the word typed so far no longer ends at the caret.
                ResetEngines();
                return false;
            }

            if (_deferredSwitch != null)
            {
                _heldKeys.Add(CGEventCreateCopy(evt));
                if (_heldKeys.Count >= 64) FinishDeferredSwitch();
                return true;
            }

            ushort keyCode = (ushort)CGEventGetIntegerValueField(evt, kCGKeyboardEventKeycode);
            ulong flags = CGEventGetFlags(evt);
            bool shift = (flags & kCGEventFlagMaskShift) != 0;
            bool capsLock = (flags & kCGEventFlagMaskAlphaShift) != 0;
            // Cmd, Ctrl and Option: a shortcut, or Option typing a special character. Either way, start over.
            bool otherModifier = (flags & (kCGEventFlagMaskCommand | kCGEventFlagMaskControl | kCGEventFlagMaskAlternate)) != 0;
            long now = (long)(CGEventGetTimestamp(evt) / 1_000_000); // nanoseconds since start-up → milliseconds

            if (type == kCGEventFlagsChanged)
            {
                if (otherModifier) _switchedTo = null; // maybe the user switching the keyboard themselves
                if (keyCode is MacKeys.Shift or MacKeys.RightShift)
                {
                    bool down = shift && !_shiftDown;
                    bool up = !shift && _shiftDown;
                    _shiftDown = shift;
                    if (_layoutFixer != null && Settings.DoubleShift)
                    {
                        if (down) _doubleShift.KeyDown(true, now, otherModifier);
                        else if (up && _doubleShift.KeyUp(true, now, otherModifier)) SwapLastWord();
                    }
                }
                else if (Settings.DoubleShift && keyCode != MacKeys.CapsLock) _doubleShift.KeyDown(false, now);
                return false;
            }

            if (type != kCGEventKeyDown) return false;
            if (Settings.DoubleShift) _doubleShift.KeyDown(false, now); // any other key breaks a double Shift

            // The settings window is waiting for a new shortcut: the key goes to it, and nowhere else.
            if (Hotkey.Recording is { } record)
            {
                ResetEngines();
                if (!MacKeys.IsModifier(keyCode)) record(keyCode, Hotkey.FromFlags(flags));
                return true;
            }

            // The on/off shortcut.
            if (Hotkey.Matches(keyCode, flags))
            {
                if (CGEventGetIntegerValueField(evt, kCGKeyboardEventAutorepeat) == 0) Toggle();
                return true;
            }

            if (!Enabled) return false;
            if (!CheckFrontApp()) return false;

            if (_layoutFixer != null)
            {
                KeyboardLanguage? language = CurrentLanguage();
                if (language == null)
                {
                    _layoutFixer.Reset();
                    return false;
                }
                LayoutAction action = _layoutFixer.Process(MacKeys.ToLayoutPress(keyCode, shift, capsLock, otherModifier, language.Value));
                if (!action.Swallow) return false;
                Perform(action, keyCode, flags);
                return true;
            }

            if (_processor != null)
            {
                if (CurrentLanguage() != KeyboardLanguage.English)
                {
                    _processor.Reset();
                    return false;
                }
                KeyAction action = _processor.Process(MacKeys.ToGreeklishPress(keyCode, shift, capsLock, otherModifier));
                if (!action.Swallow) return false;
                Typer.Replace(action.Backspaces, action.Text, action.PressEnter, null,
                    action.ReplayKey ? (keyCode, flags) : null, FrontBundleId());
                return true;
            }
            return false;
        }

        /// <summary>
        /// Typing in another app: the word so far belongs to the previous one. Returns false if GreekReFlow is kept
        /// off in the app in front.
        /// </summary>
        private static bool CheckFrontApp()
        {
            int pid = FrontPid();
            if (pid != _lastFrontPid)
            {
                _lastFrontPid = pid;
                ResetEngines();
                ReloadKeptWordsIfEdited();
                _frontExcluded = FrontApp() is var (name, bundleId) && (ExcludedApps.Contains(name) || (bundleId != null && ExcludedApps.Contains(bundleId)));
            }
            return !_frontExcluded;
        }

        private static bool _frontExcluded;
        public static readonly string ExcludedAppsPath = Path.Combine(MacSettings.Folder, "excluded-apps.txt");
        public static readonly ExcludedApps ExcludedApps = new ExcludedApps(ExcludedAppsPath);

        /// <summary>The list of apps changed: look again at the app in front on the next key.</summary>
        public static void ExcludedAppsChanged() => _lastFrontPid = -1;

        private static int FrontPid()
        {
            IntPtr workspace = Send(Class("NSWorkspace"), Sel("sharedWorkspace"));
            IntPtr app = Send(workspace, Sel("frontmostApplication"));
            return app == IntPtr.Zero ? 0 : (int)SendNint(app, Sel("processIdentifier"));
        }

        /// <summary>The app in front, other than GreekReFlow itself: its name ("Safari") and bundle id; null if none.</summary>
        public static (string Name, string? BundleId)? FrontApp()
        {
            IntPtr workspace = Send(Class("NSWorkspace"), Sel("sharedWorkspace"));
            IntPtr app = Send(workspace, Sel("frontmostApplication"));
            if (app == IntPtr.Zero || (int)SendNint(app, Sel("processIdentifier")) == Environment.ProcessId) return null;
            string? name = ToStringOrNull(Send(app, Sel("localizedName")));
            string? bundleId = ToStringOrNull(Send(app, Sel("bundleIdentifier")));
            return name == null ? null : (name, bundleId);
        }

        private static string? FrontBundleId()
        {
            int pid = _lastFrontPid;
            if (!_bundleIds.TryGetValue(pid, out string? id))
            {
                IntPtr app = Send(Class("NSRunningApplication"), Sel("runningApplicationWithProcessIdentifier:"), (nint)pid);
                id = app == IntPtr.Zero ? null : ToStringOrNull(Send(app, Sel("bundleIdentifier")));
                if (_bundleIds.Count > 200) _bundleIds.Clear();
                _bundleIds[pid] = id;
            }
            return id;
        }

        /// <summary>The keyboard's language now: Greek, English, or null for another (GreekReFlow then stays out of the way).</summary>
        private static KeyboardLanguage? CurrentLanguage()
        {
            KeyboardLanguage? language = InputSources.Current(out string id);
            if (_switchedTo != null)
            {
                // Just switched: until macOS reports it, trust the switch.
                if (language == _switchedTo || Environment.TickCount64 > _switchedUntil) _switchedTo = null;
                else return _switchedTo;
            }
            if (language == KeyboardLanguage.Greek && id != _greekId) UseGreekLayout(id);
            if (language == KeyboardLanguage.English) _englishId = id;
            return language;
        }

        /// <summary>Double Shift: retype the last word in the other language.</summary>
        private static void SwapLastWord()
        {
            if (!Enabled || _layoutFixer == null) return;
            KeyboardLanguage? language = CurrentLanguage();
            if (language == null || !CheckFrontApp()) return;
            LayoutAction action = _layoutFixer.Process(new LayoutKeyPress(LayoutKeyType.SwapLastWord, language.Value));
            if (action.Swallow) Perform(action, 0, 0);
        }

        /// <summary>Carries out a fix: erase, retype, then switch the keyboard if asked.</summary>
        private static void Perform(LayoutAction action, ushort keyCode, ulong flags)
        {
            Typer.Replace(action.Backspaces, action.Text, action.PressEnter,
                action.SendKeyFirst ? (keyCode, flags) : null, action.ReplayKey ? (keyCode, flags) : null, FrontBundleId());

            if (action.SwitchTo is not KeyboardLanguage target) return;
            _switchedTo = target;
            _switchedUntil = Environment.TickCount64 + 500;
            if (action.SendKeyFirst || action.ReplayKey)
            {
                // Keys just sent are typed by the app with whichever keyboard is on when it reads them: switching now
                // could turn the accent key's completion, or the replayed key, into the other language. Wait a moment.
                FinishDeferredSwitch();
                _deferredSwitch = target;
                _switchedUntil += (long)(SwitchDelaySeconds * 1000);
                _switchTimer = CFRunLoopTimerCreate(IntPtr.Zero, CFAbsoluteTimeGetCurrent() + SwitchDelaySeconds, 0, 0, 0, &OnSwitchTimer, IntPtr.Zero);
                CFRunLoopAddTimer(CFRunLoopGetMain(), _switchTimer, Global(CoreFoundation, "kCFRunLoopCommonModes"));
            }
            else SwitchKeyboard(target);
        }

        private static void SwitchKeyboard(KeyboardLanguage target)
        {
            if (!InputSources.Switch(target, target == KeyboardLanguage.Greek ? _greekId : _englishId)) _switchedTo = null;
        }

        [UnmanagedCallersOnly]
        private static void OnSwitchTimer(IntPtr timer, IntPtr info)
        {
            try { FinishDeferredSwitch(); }
            catch (Exception ex) { ErrorLog.Write(ex); }
        }

        /// <summary>Switches the keyboard that was waiting, then types the keys held meanwhile, in order.</summary>
        private static void FinishDeferredSwitch()
        {
            if (_switchTimer != IntPtr.Zero)
            {
                CFRunLoopTimerInvalidate(_switchTimer);
                CFRelease(_switchTimer);
                _switchTimer = IntPtr.Zero;
            }
            if (_deferredSwitch is not KeyboardLanguage target) return;
            _deferredSwitch = null;
            SwitchKeyboard(target);
            foreach (IntPtr held in _heldKeys) Typer.Repost(held);
            _heldKeys.Clear();
        }

        // ---- Engines ----

        /// <summary>The problem, if the dictionaries couldn't be loaded; shown by the app.</summary>
        public static string? LoadProblem { get; private set; }

        /// <summary>Loads the engine for the mode, and lets go of the other one. False if it couldn't (see <see cref="LoadProblem"/>).</summary>
        private static bool LoadEngine(Mode mode)
        {
            try
            {
                LoadEngineOrThrow(mode);
                LoadProblem = mode == Mode.KeyboardFix
                    ? (_layoutLexicon!.GreekWordCount == 0 || _layoutLexicon.EnglishWordCount == 0 ? L.ErrorEmptyDictionaries : null)
                    : (_converter!.GreekWordCount == 0 || _converter.EnglishWordCount == 0 ? L.ErrorEmptyDictionaries : null);
            }
            catch (Exception ex)
            {
                LoadProblem = ex.Message;
            }
            return LoadProblem == null;
        }

        private static void LoadEngineOrThrow(Mode mode)
        {
            ResetEngines();
            _converter = null;
            _processor = null;
            _layoutLexicon = null;
            _layoutFixer = null;
            _keptWordsStamp = default;

            if (mode == Mode.KeyboardFix)
            {
                _layoutLexicon = LayoutLexicon.LoadEmbedded();
                UseGreekLayout(null);
            }
            else
            {
                _converter = GreeklishConverter.LoadEmbedded();
                _processor = new KeystrokeProcessor(_converter.Convert);
                _processor.WordKeptAsTyped += RememberKeptWord;
            }
            ApplySettings();
            ReloadKeptWordsIfEdited();
        }

        /// <summary>The keys of the Greek keyboard in use, read from macOS; a new fixer that types with them.</summary>
        private static void UseGreekLayout(string? preferredId)
        {
            if (_layoutLexicon == null) return;
            GreekKeyboard keyboard = InputSources.ReadGreekLayout(preferredId, out string id);
            HasGreekKeyboard = id.Length > 0;
            _greekId = id.Length > 0 ? id : preferredId;
            _layoutFixer = new LayoutFixer(_layoutLexicon, keyboard);
            _layoutFixer.WordKeptAsTyped += RememberKeptWord;
            _keptWordsStamp = default;
            ApplySettings();
        }

        public static void ChangeMode(Mode mode)
        {
            if (mode == Settings.Mode) return;
            Mode previous = Settings.Mode;
            Settings.Mode = mode;
            Settings.Save();
            if (!LoadEngine(mode))
            {
                Settings.Mode = previous;
                Settings.Save();
                LoadEngine(previous);
            }
            ReleaseLoadingMemory();
            StateChanged?.Invoke();
        }

        public static void ApplySettings()
        {
            _doubleShift.Reset();
            if (_processor != null)
            {
                _processor.GreekQuestionMark = Settings.GreekQuestionMark;
                _processor.UndoAndKeepWords = Settings.UndoWithBackspace;
            }
            if (_layoutFixer != null)
            {
                _layoutFixer.SwitchKeyboard = Settings.SwitchKeyboard;
                _layoutFixer.UndoAndKeepWords = Settings.UndoWithBackspace;
            }
        }

        /// <summary>Turned on or paused, by the shortcut, the menu or a window: the pill shows it and a chime plays.</summary>
        public static event Action<bool>? Toggled;

        public static void Toggle()
        {
            Enabled = !Enabled;
            ResetEngines();
            StateChanged?.Invoke();
            Toggled?.Invoke(Enabled);
        }

        private static void ResetEngines()
        {
            _processor?.Reset();
            _layoutFixer?.Reset();
            _doubleShift.Reset();
            FinishDeferredSwitch();
            _switchedTo = null;
        }

        /// <summary>
        /// Loading the dictionaries needs a lot of scratch memory that a normal collection frees but keeps reserved.
        /// A compacting collection hands it back to macOS.
        /// </summary>
        private static void ReleaseLoadingMemory()
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }

        // ---- Words kept as typed ----

        /// <summary>Loads kept-words.txt at start, and again whenever the user has edited it.</summary>
        private static void ReloadKeptWordsIfEdited()
        {
            if ((_converter == null && _layoutFixer == null) || !Monitor.TryEnter(KeptWordsFileLock)) return;
            try
            {
                DateTime stamp = File.Exists(KeptWordsPath) ? File.GetLastWriteTimeUtc(KeptWordsPath) : DateTime.MinValue;
                if (stamp == _keptWordsStamp) return;
                _keptWordsStamp = stamp;
                List<string> words = UserListFile.Read(KeptWordsPath).ToList();
                _converter?.ReplaceKeptWords(words);
                _layoutFixer?.ReplaceKeptWords(words);
            }
            catch { /* unreadable: carry on without it */ }
            finally
            {
                Monitor.Exit(KeptWordsFileLock);
            }
        }

        /// <summary>The user undid a conversion and kept the word as typed: leave it alone from now on.</summary>
        private static void RememberKeptWord(string word)
        {
            _converter?.KeepAsTyped(word);
            _layoutFixer?.KeepAsTyped(word);
            string header = L.KeptWordsHeader;
            // Written in the background: the event tap must return quickly.
            Task.Run(() =>
            {
                try
                {
                    lock (KeptWordsFileLock)
                    {
                        Directory.CreateDirectory(MacSettings.Folder);
                        UserListFile.Append(KeptWordsPath, word, header);
                        _keptWordsStamp = File.GetLastWriteTimeUtc(KeptWordsPath);
                    }
                }
                catch { /* read-only folder */ }
            });
        }

        /// <summary>Opens kept-words.txt in TextEdit, creating it first if needed.</summary>
        public static void OpenKeptWords()
        {
            try
            {
                Directory.CreateDirectory(MacSettings.Folder);
                UserListFile.EnsureExists(KeptWordsPath, L.KeptWordsHeader);
                System.Diagnostics.Process.Start("/usr/bin/open", new[] { "-t", KeptWordsPath });
            }
            catch (Exception ex) { ErrorLog.Write(ex); }
        }
    }

    /// <summary>Errors go to ~/Library/Logs/GreekReFlow.log, for bug reports.</summary>
    internal static class ErrorLog
    {
        private static readonly string LogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Logs", "GreekReFlow.log");

        public static void Write(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {ex}\n\n");
            }
            catch { /* nowhere to write */ }
        }
    }
}
