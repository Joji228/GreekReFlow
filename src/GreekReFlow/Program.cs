using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using GreekFlow.Core;
using GreekFlow.Core.Layouts;
using GreekFlow.Core.Updates;
using Microsoft.Win32;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)
// Αυτό το πρόγραμμα γράφτηκε από τον Ευστάθιο Τσασάκο στις 12-12-2026

namespace GreekFlow
{
    static class Program
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WH_MOUSE_LL = 14;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_MBUTTONDOWN = 0x0207;

        // Marks the key events GreekFlow sends itself, so the hook can ignore them.
        private static readonly IntPtr InjectedMarker = new IntPtr(0x47464C57); // "GFLW"

        private static LowLevelKeyboardProc _proc = HookCallback;
        private static LowLevelMouseProc _mouseProc = MouseHookCallback;
        private static IntPtr _hookID = IntPtr.Zero;
        private static IntPtr _mouseHookID = IntPtr.Zero;

        private static bool _isEnabled = true;
        private static KeystrokeProcessor? _processor;
        private static IntPtr _lastForegroundWindow = IntPtr.Zero;

        private static StatusOverlay? _overlay;
        private static TrayManager? _trayManager;

        private static GreeklishConverter? _converter;

        // Keyboard fix mode: only one of the two engines is loaded at a time.
        private static LayoutLexicon? _layoutLexicon;
        private static LayoutFixer? _layoutFixer;
        private static IntPtr _greekLayout;    // the Greek keyboard layout GreekFlow switches to
        private static IntPtr _englishLayout;  // and the English one
        private static readonly DoubleShift _doubleShift = new DoubleShift();
        private static bool _doubleShiftOn; // Settings.DoubleShift, kept here: the hook reads it on every key
        // Right after GreekFlow switches a window's keyboard, Windows may still report the old one for a moment.
        private static KeyboardLanguage? _switchedTo;
        private static uint _switchedThread;
        private static long _switchedUntil;
        // After a word that ended on an accent key, the switch waits a moment (see Perform); keys typed
        // meanwhile are held and replayed once the keyboard has switched, so they land in the new language.
        private static IntPtr _deferredSwitchWindow, _deferredSwitchLayout;
        private static readonly List<KBDLLHOOKSTRUCT> _deferredKeys = new List<KBDLLHOOKSTRUCT>();
        private static System.Windows.Forms.Timer? _switchTimer;

        private static readonly string KeptWordsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GreekReFlow", "kept-words.txt");
        private static readonly object KeptWordsFileLock = new object();

        private static readonly string ExcludedAppsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GreekReFlow", "excluded-apps.txt");
        private static readonly ExcludedApps _excludedApps = new ExcludedApps(ExcludedAppsPath);
        private static bool _foregroundAppExcluded;
        private static string? _lastAppName; // the program the user was last in, for "Keep off in…"
        private static int _lastAppProcessId;
        // Windows tells GreekReFlow when the user switches windows, so "Keep off in…" names the right app
        // even before anything is typed there. Kept in a field so the delegate isn't collected.
        private static readonly WinEventDelegate _foregroundProc = OnForegroundChanged;
        private static IntPtr _foregroundHook;
        private static DateTime _keptWordsStamp; // when kept-words.txt was last read or written by us

        private static bool _startedByWindows;
        private static ReleaseInfo? _update;     // a newer version found on GitHub
        private static bool _updating;
        private static bool _checking;
        private static System.Windows.Forms.Timer? _updateTimer;
        private static DateTimeOffset _lastFailedCheck; // offline or GitHub unreachable: try again an hour later
        private static UpdateDialog? _updateDialog;

        [STAThread]
        static void Main()
        {
            // Two copies would both convert every word.
            // Starting it again (e.g. double-clicking the exe) just shows that the running copy is there.
            using EventWaitHandle showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GreekFlow.Show");
            using Mutex singleInstance = new Mutex(true, @"Local\GreekFlow.SingleInstance", out bool isFirstInstance);
            string[] args = Environment.GetCommandLineArgs();
            bool justUpdated = args.Contains(Updater.UpdatedArgument);
            if (!isFirstInstance && justUpdated)
            {
                // Started by the previous version, which is closing: wait for it.
                try { isFirstInstance = singleInstance.WaitOne(TimeSpan.FromSeconds(15)); }
                catch (AbandonedMutexException) { isFirstInstance = true; }
            }
            if (!isFirstInstance)
            {
                showSignal.Set();
                return;
            }

            Settings.BringOverFromOldName();
            Settings.KeepEarlierDefaults();
            Application.ThreadException += (_, e) => ErrorLog.Write(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception ex) ErrorLog.Write(ex, wait: true); };

            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            _startedByWindows = args.Contains(TrayManager.StartupArgument);
            Updater.CleanUp();

            _switchTimer = new System.Windows.Forms.Timer { Interval = 60 };
            _switchTimer.Tick += (_, _) => FinishDeferredSwitch();
            _overlay = new StatusOverlay();
            _trayManager = new TrayManager(_isEnabled, KeptWordsPath, ExcludedAppsPath, _excludedApps, LastApp);
            _trayManager.OnToggleRequested += ToggleAppState;
            _trayManager.ExcludedAppsChanged += () => _lastForegroundWindow = IntPtr.Zero; // re-check on the next key

            bool firstRun = Settings.IsFirstRun;
            if (firstRun)
            {
                // The welcome guide, before loading, so only the engine the user picks is ever loaded.
                // The keyboard fix is offered first and already chosen.
                Settings.Mode = Mode.KeyboardFix;
                using (WelcomeWindow welcome = new WelcomeWindow(_trayManager.AppIcon, mode => Settings.Mode = mode, () => { },
                           () => _trayManager.UpdateStatus(_isEnabled), TrayManager.IsStartupEnabled, _trayManager.SetStartup))
                {
                    welcome.LanguageChanged += _trayManager.LanguageChanged; // the tray menu follows ΕΛ/EN at once
                    welcome.ShowDialog();
                }
                Settings.MarkFirstRunDone();
                _trayManager.UpdateStatus(_isEnabled);
            }

            if (!LoadEngine(Settings.Mode))
            {
                _trayManager.Dispose();
                return;
            }
            ReleaseLoadingMemory();

            _hookID = SetHook(_proc);
            _mouseHookID = SetMouseHook(_mouseProc);
            _foregroundHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _foregroundProc, 0, 0, WINEVENT_OUTOFCONTEXT);
            OnForegroundChanged(IntPtr.Zero, EVENT_SYSTEM_FOREGROUND, GetForegroundWindow(), 0, 0, 0, 0);

            if (justUpdated) _overlay.ShowMessage("GreekReFlow", L.OverlayUpdated(Updater.Current.ToString()), Theme.Accent);
            else
            {
                if (!_startedByWindows && !firstRun) PlayToggleSound(_isEnabled);
                _overlay.ShowStatus(_isEnabled);
            }

            ThreadPool.RegisterWaitForSingleObject(showSignal, (state, timedOut) =>
                _overlay.BeginInvoke(() => _overlay.ShowMessage("GreekReFlow", _isEnabled ? L.OverlayAlreadyRunning : L.OverlayRunningOff, _isEnabled ? Theme.Accent : Theme.Off)),
                null, Timeout.Infinite, false);

            _trayManager.SettingsChanged += ApplySettings;
            _trayManager.UpdateRequested += () => { if (_update != null) ShowUpdateDialog(_update, unasked: false); };
            _trayManager.CheckForUpdatesRequested += CheckForUpdatesNow;
            _trayManager.ModeChangeRequested += ChangeMode;

            ScheduleUpdateChecks();
            // The first start: the settings window, so the user sees where everything is.
            if (firstRun) _trayManager.ShowSettingsWindow();
            Application.Run();
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;

            UnhookWindowsHookEx(_hookID);
            UnhookWindowsHookEx(_mouseHookID);
            if (_foregroundHook != IntPtr.Zero) UnhookWinEvent(_foregroundHook);
            _trayManager.Dispose();
            try { singleInstance.ReleaseMutex(); } catch { /* not held */ }
        }

        /// <summary>
        /// Looks for a new version once a day at 10:00 Athens time, or at the next start or wake-up that day if
        /// the PC was off or asleep then (see <see cref="UpdateSchedule"/>). The first look is half a minute after
        /// start, in the background, so starting is never slowed down. Offline: nothing is shown.
        /// </summary>
        private static void ScheduleUpdateChecks()
        {
            _updateTimer = new System.Windows.Forms.Timer { Interval = 30_000 };
            _updateTimer.Tick += (s, e) => CheckOnSchedule();
            _updateTimer.Start();
            // Timers don't run while the PC sleeps: look again a minute after it wakes (the network needs a moment).
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
        }

        private static void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.Resume || _updateTimer == null) return;
            _overlay?.BeginInvoke(() =>
            {
                _updateTimer.Stop();
                _updateTimer.Interval = 60_000;
                _updateTimer.Start();
            });
        }

        private static async void CheckOnSchedule()
        {
            if (_updateTimer == null) return;
            TimeZoneInfo? athens = UpdateSchedule.Athens;
            DateTimeOffset now = DateTimeOffset.UtcNow;
            DateTimeOffset? last = Settings.LastUpdateCheck == DateTime.MinValue ? null : new DateTimeOffset(DateTime.SpecifyKind(Settings.LastUpdateCheck, DateTimeKind.Utc));
            try
            {
                if (athens == null || !Settings.CheckForUpdates || _checking || _updating) return;
                bool due = Updater.UsesTestFeed || UpdateSchedule.IsDue(now, last, athens);
                if (!due || now - _lastFailedCheck < TimeSpan.FromHours(1)) return;
                _checking = true;
                ReleaseInfo? update = await Updater.CheckAsync();
                Settings.LastUpdateCheck = DateTime.UtcNow;
                last = DateTimeOffset.UtcNow;
                if (update != null) OfferUpdate(update, show: update.Version.ToString() != Settings.SkippedVersion, unasked: true);
            }
            catch
            {
                _lastFailedCheck = DateTimeOffset.UtcNow; // offline or GitHub unreachable: quietly try again later
            }
            finally
            {
                _checking = false;
                // Wake up for the next 10:00, or within 15 minutes, whichever is first (the clock may change meanwhile).
                TimeSpan wait = athens == null ? TimeSpan.FromHours(1) : UpdateSchedule.NextCheck(DateTimeOffset.UtcNow, last, athens) - DateTimeOffset.UtcNow;
                if (wait < TimeSpan.FromMinutes(1)) wait = TimeSpan.FromMinutes(1);
                if (wait > TimeSpan.FromMinutes(15)) wait = TimeSpan.FromMinutes(15);
                _updateTimer.Interval = (int)wait.TotalMilliseconds;
            }
        }

        /// <summary>The menu's Check for updates, About → Check for updates, or Check now in the settings window.</summary>
        private static async void CheckForUpdatesNow()
        {
            // The daily check may be under way: wait for it (a few seconds at most) rather than do nothing.
            for (int i = 0; _checking && i < 120; i++) await Task.Delay(250);
            if (_checking) return;
            ReleaseInfo? update;
            _checking = true;
            try
            {
                update = await Updater.CheckAsync();
                Settings.LastUpdateCheck = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                MessageBox.Show(L.UpdateCheckFailed(ex.Message), "GreekReFlow", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            finally
            {
                _checking = false;
            }

            if (update == null)
            {
                MessageBox.Show(L.UpdateLatest(Updater.Current.ToString()), "GreekReFlow");
                return;
            }
            OfferUpdate(update, show: true, unasked: false); // asked for: shown even if this version was skipped before
        }

        /// <summary>Puts "Update to …" in the menu and, if <paramref name="show"/>, the update window on screen.</summary>
        /// <param name="unasked">From the daily check: the window must not take the keyboard.</param>
        private static void OfferUpdate(ReleaseInfo update, bool show, bool unasked)
        {
            _update = update;
            _trayManager?.ShowUpdate(update.Version);
            if (show) ShowUpdateDialog(update, unasked);
        }

        /// <summary>What's new, and Update, Remind me later or Skip this version.</summary>
        private static void ShowUpdateDialog(ReleaseInfo update, bool unasked)
        {
            if (_trayManager == null || _updating) return;
            if (_updateDialog is { IsDisposed: false } open)
            {
                if (!unasked) open.Activate();
                return;
            }
            UpdateDialog dialog = new UpdateDialog(update, Updater.Current, _trayManager.AppIcon, unasked);
            _updateDialog = dialog;
            dialog.FormClosed += (s, e) =>
            {
                _updateDialog = null;
                switch (dialog.Choice)
                {
                    case UpdateChoice.Update:
                        _update = dialog.Release; // exactly the version the window showed
                        InstallUpdate();
                        break;
                    case UpdateChoice.Skip:
                        // Not offered by the daily check again; a newer one will be. Check for updates still shows it.
                        Settings.SkippedVersion = update.Version.ToString();
                        _trayManager?.ShowUpdate(null);
                        break;
                    // Later: "Update to …" stays in the menu, and the window comes back with the next daily check.
                }
                dialog.Dispose();
            };
            dialog.Show(); // unasked: on top but without the keyboard (UpdateDialog.ShowWithoutActivation)
            if (!unasked) dialog.Activate();
        }

        private static async void InstallUpdate()
        {
            if (_update == null || _updating) return;
            _updating = true;
            _overlay?.ShowMessage("GreekReFlow", L.OverlayUpdating(_update.Version.ToString()), Theme.Accent);
            try
            {
                await Updater.InstallAsync(_update);
            }
            catch (Exception ex)
            {
                _updating = false;
                if (MessageBox.Show(L.UpdateFailed(ex.Message), "GreekReFlow", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    Updater.OpenInBrowser(_update.PageUrl);
                return;
            }

            Updater.StartNewVersion(_startedByWindows);
            Application.Exit();
        }

        /// <summary>
        /// Loading the dictionaries needs about 200 MB of scratch space that a normal collection frees but keeps
        /// reserved. An aggressive, compacting collection hands it back to Windows: about 110 MB instead of 280 MB.
        /// </summary>
        private static void ReleaseLoadingMemory()
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }

        /// <summary>Loads the engine for the mode, and lets go of the other one.</summary>
        /// <returns>False if GreekFlow can't work, after telling the user why.</returns>
        private static bool LoadEngine(Mode mode)
        {
            string? problem;
            try
            {
                ResetEngines();
                _converter = null;
                _processor = null;
                _layoutLexicon = null;
                _layoutFixer = null;
                _keptWordsStamp = default; // read the kept words into the new engine

                if (mode == Mode.KeyboardFix)
                {
                    _layoutLexicon = LayoutLexicon.LoadEmbedded();
                    _englishLayout = LayoutKeyboard.InstalledLayout(KeyboardLanguage.English);
                    UseGreekLayout(LayoutKeyboard.InstalledLayout(KeyboardLanguage.Greek));
                    problem = _layoutLexicon.GreekWordCount == 0 || _layoutLexicon.EnglishWordCount == 0 ? L.ErrorEmptyDictionaries : null;
                }
                else
                {
                    _converter = GreeklishConverter.LoadEmbedded();
                    _processor = new KeystrokeProcessor(Convert);
                    _processor.WordKeptAsTyped += RememberKeptWord;
                    problem = _converter.GreekWordCount == 0 || _converter.EnglishWordCount == 0 ? L.ErrorEmptyDictionaries : null;
                }
                ApplySettings();
                ReloadKeptWordsIfEdited();
            }
            catch (Exception ex)
            {
                problem = ex.Message;
            }

            if (problem == null) return true;
            MessageBox.Show(L.ErrorLoading(problem), "GreekReFlow", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }

        /// <summary>The keys of this Greek layout (standard, 220, 319…), read from Windows; a new fixer that types with them.</summary>
        private static void UseGreekLayout(IntPtr greekLayout)
        {
            if (_layoutLexicon == null) return;
            _greekLayout = greekLayout;
            _layoutFixer = new LayoutFixer(_layoutLexicon, LayoutKeyboard.ReadGreekLayout(greekLayout));
            _layoutFixer.WordKeptAsTyped += RememberKeptWord;
            _keptWordsStamp = default;
            ApplySettings();
        }

        /// <summary>The settings window → the other mode: load its engine and let go of this one's memory.</summary>
        private static void ChangeMode(Mode mode)
        {
            if (mode == Settings.Mode && (mode == Mode.KeyboardFix ? _layoutFixer != null : _processor != null)) return;
            Mode previous = Settings.Mode;
            Settings.Mode = mode;
            Cursor.Current = Cursors.WaitCursor;
            bool loaded = LoadEngine(mode);
            Cursor.Current = Cursors.Default;
            if (!loaded)
            {
                Settings.Mode = previous;
                LoadEngine(previous);
            }
            ReleaseLoadingMemory();
            _trayManager?.UpdateStatus(_isEnabled);
            _overlay?.ShowMessage("GreekReFlow", Settings.Mode == Mode.KeyboardFix ? L.OverlayModeKeyboardFix : L.OverlayModeGreeklish, Theme.Accent);
        }

        private static void ApplySettings()
        {
            _doubleShiftOn = Settings.DoubleShift;
            _doubleShift.Reset();
            bool undo = Settings.UndoWithBackspace;
            if (_processor != null)
            {
                _processor.GreekQuestionMark = Settings.GreekQuestionMark;
                _processor.UndoAndKeepWords = undo;
            }
            if (_layoutFixer != null)
            {
                _layoutFixer.SwitchKeyboard = Settings.SwitchKeyboard;
                _layoutFixer.UndoAndKeepWords = undo;
            }
        }

        private static void ResetEngines()
        {
            _processor?.Reset();
            _layoutFixer?.Reset();
            _doubleShift.Reset();
            // A click may be on the language bar: believe what Windows reports from now on.
            FinishDeferredSwitch();
            _switchedTo = null;
        }

        /// <summary>Loads kept-words.txt at start, and again whenever the user has edited it.</summary>
        private static void ReloadKeptWordsIfEdited()
        {
            // Called from the keyboard hook, so never wait: if a word is being saved right now, check next time.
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
            catch { /* Αν δεν διαβάζεται το αρχείο, συνεχίζουμε χωρίς αυτό */ }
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
            // Write in the background: the keyboard hook must return quickly.
            Task.Run(() =>
            {
                try
                {
                    lock (KeptWordsFileLock)
                    {
                        UserListFile.Append(KeptWordsPath, word, L.KeptWordsHeader);
                        _keptWordsStamp = File.GetLastWriteTimeUtc(KeptWordsPath); // our own change: nothing to reload
                    }
                }
                catch { /* Αγνοούμε αν ο φάκελος είναι read-only */ }
            });
        }

        private static void ToggleAppState()
        {
            _isEnabled = !_isEnabled;
            ResetEngines();
            PlayToggleSound(_isEnabled);
            _overlay?.ShowStatus(_isEnabled);
            _trayManager?.UpdateStatus(_isEnabled);
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                return HandleKey(nCode, wParam, lParam);
            }
            catch (Exception ex)
            {
                // An error here would close GreekFlow (and Windows would drop the hook): let the key through
                // unchanged, start over, and note the error for a bug report.
                try { ResetEngines(); } catch { /* the state is reset on the next word anyway */ }
                ErrorLog.Write(ex);
                return CallNextHookEx(_hookID, nCode, wParam, lParam);
            }
        }

        private static IntPtr HandleKey(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode < 0) return CallNextHookEx(_hookID, nCode, wParam, lParam);
            bool keyDown = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
            bool keyUp = wParam == (IntPtr)WM_KEYUP || wParam == (IntPtr)WM_SYSKEYUP;
            KBDLLHOOKSTRUCT info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if (info.dwExtraInfo == InjectedMarker || !(keyDown || keyUp))
                return CallNextHookEx(_hookID, nCode, wParam, lParam);

            if (_deferredSwitchLayout != IntPtr.Zero)
            {
                _deferredKeys.Add(info);
                if (_deferredKeys.Count >= 64) FinishDeferredSwitch();
                return (IntPtr)1;
            }

            Keys key = (Keys)info.vkCode;
            // Ctrl, Alt or Win: maybe the user switching the keyboard back. Believe Windows from now on.
            if (keyDown && key is Keys.ControlKey or Keys.LControlKey or Keys.RControlKey or Keys.Menu or Keys.LMenu
                    or Keys.RMenu or Keys.LWin or Keys.RWin)
                _switchedTo = null;
            // Double Shift is watched on both key down and key up; it changes nothing by itself. The keys' own time
            // stamps are used, not the time they reach us, which can be late on a busy PC.
            if (_layoutFixer != null && _doubleShiftOn)
            {
                bool isShift = key is Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey;
                // With Ctrl, Alt or Win held, Shift belongs to a shortcut (Alt+Shift, Alt+Shift switches the
                // keyboard): not a tap. Only asked on Shift's own events, so it costs nothing per letter.
                bool modifierHeld = isShift && (IsKeyDown(Keys.ControlKey) || IsKeyDown(Keys.Menu) || IsKeyDown(Keys.LWin) || IsKeyDown(Keys.RWin));
                if (keyDown) _doubleShift.KeyDown(isShift, info.time, modifierHeld);
                else if (_doubleShift.KeyUp(isShift, info.time, modifierHeld)) SwapLastWord();
            }
            // The settings window is waiting for a new shortcut: every key goes to it untouched.
            if (Hotkey.IsRecording)
            {
                ResetEngines();
                return CallNextHookEx(_hookID, nCode, wParam, lParam);
            }

            // The on/off shortcut, if there is one; checked before Alt+key is passed on below, as it may use Alt.
            if (keyDown && Hotkey.IsSet && key == (Hotkey.Current & Keys.KeyCode)
                && Hotkey.Matches(key, IsKeyDown(Keys.ShiftKey), IsKeyDown(Keys.ControlKey), IsKeyDown(Keys.Menu), IsKeyDown(Keys.LWin) || IsKeyDown(Keys.RWin)))
            {
                // Alt let go with nothing in between would open the menu bar of the app in front: send a key
                // that does nothing in between, as other hotkey tools do.
                if ((Hotkey.Current & Keys.Alt) != 0)
                    SendInput(2, new[] { CreateKeyInput(0xE8, false), CreateKeyInput(0xE8, true) }, Marshal.SizeOf(typeof(INPUT)));
                ToggleAppState();
                return (IntPtr)1;
            }

            if (!keyDown || wParam != (IntPtr)WM_KEYDOWN)
            {
                // Alt+key (WM_SYSKEYDOWN) is a shortcut: start over.
                if (keyDown) ResetEngines();
                return CallNextHookEx(_hookID, nCode, wParam, lParam);
            }

            // GetKeyState is not reliable inside a low-level hook; GetAsyncKeyState is.
            bool shiftPressed = IsKeyDown(Keys.ShiftKey);
            bool shortcutModifier = IsKeyDown(Keys.ControlKey) || IsKeyDown(Keys.Menu) || IsKeyDown(Keys.LWin) || IsKeyDown(Keys.RWin);

            if (_layoutFixer != null) return FixKeyboardLanguage(nCode, wParam, lParam, info, key, shiftPressed, shortcutModifier);

            if (_processor == null || !_isEnabled || !IsTargetKeyboardLayoutActive())
            {
                _processor?.Reset();
                return CallNextHookEx(_hookID, nCode, wParam, lParam);
            }

            if (!CheckForegroundWindow())
                return CallNextHookEx(_hookID, nCode, wParam, lParam);

            KeyPress press = ToKeyPress(key, shiftPressed, shortcutModifier);
            KeyAction action = _processor.Process(press);

            if (action.Swallow)
            {
                if (SendReplacement(action.Backspaces, action.Text, action.PressEnter, action.ReplayKey ? (ushort)info.vkCode : (ushort)0))
                    return (IntPtr)1;

                // Nothing could be sent (e.g. into an app running as administrator):
                // let the key through unchanged rather than lose it.
                _processor.Reset();
            }

            return CallNextHookEx(_hookID, nCode, wParam, lParam);
        }

        /// <summary>
        /// Typing in another window: the word so far belongs to the previous one. Returns false if GreekFlow
        /// is kept off in the app in front.
        /// </summary>
        private static bool CheckForegroundWindow()
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground != _lastForegroundWindow)
            {
                _lastForegroundWindow = foreground;
                ResetEngines();
                _foregroundAppExcluded = IsExcludedApp(foreground);
                ReloadKeptWordsIfEdited();
            }
            return !_foregroundAppExcluded;
        }

        /// <summary>The keyboard fix mode's part of the hook: on either language, fix a word typed in the other.</summary>
        private static IntPtr FixKeyboardLanguage(int nCode, IntPtr wParam, IntPtr lParam, KBDLLHOOKSTRUCT info, Keys key, bool shiftPressed, bool shortcutModifier)
        {
            KeyboardLanguage? language = _isEnabled ? CurrentLanguage() : null;
            if (_layoutFixer == null || language == null || !CheckForegroundWindow())
            {
                _layoutFixer?.Reset();
                return CallNextHookEx(_hookID, nCode, wParam, lParam);
            }

            LayoutAction action = _layoutFixer.Process(LayoutKeyboard.ToPress(key, shiftPressed, shortcutModifier, language.Value));
            if (!action.Swallow) return CallNextHookEx(_hookID, nCode, wParam, lParam);

            if (Perform(action, (ushort)info.vkCode)) return (IntPtr)1;
            _layoutFixer.Reset(); // nothing could be sent: let the key through unchanged
            return CallNextHookEx(_hookID, nCode, wParam, lParam);
        }

        /// <summary>
        /// The language of the keyboard in the window in front: Greek, English, or null for another language
        /// (GreekFlow then stays out of the way). A Greek layout GreekFlow hasn't read yet is read now.
        /// </summary>
        private static KeyboardLanguage? CurrentLanguage()
        {
            IntPtr layout = LayoutKeyboard.ForegroundLayout(out uint thread);
            KeyboardLanguage? language = LayoutKeyboard.LanguageOf(layout);
            if (_switchedTo != null)
            {
                // Just switched: until Windows reports it, trust the switch.
                if (language == _switchedTo || thread != _switchedThread || Environment.TickCount64 > _switchedUntil) _switchedTo = null;
                else return _switchedTo;
            }
            if (language == KeyboardLanguage.Greek && layout != _greekLayout) UseGreekLayout(layout);
            if (language == KeyboardLanguage.English) _englishLayout = layout;
            return language;
        }

        /// <summary>Double Shift: retype the last word in the other language.</summary>
        private static void SwapLastWord()
        {
            KeyboardLanguage? language = _isEnabled && _layoutFixer != null ? CurrentLanguage() : null;
            if (language == null || !CheckForegroundWindow() || DoubleShiftUnsafeHere()) return;
            LayoutAction action = _layoutFixer!.Process(new LayoutKeyPress(LayoutKeyType.SwapLastWord, language.Value));
            if (action.Swallow && !Perform(action, 0)) _layoutFixer.Reset();
        }

        /// <summary>
        /// Where a double Shift is more likely something else, or can't be timed: a full-screen game or app (Shift
        /// is often sprint or dash there), a Remote Desktop window (the keys go to the other PC), or GreekReFlow
        /// itself running in a remote session (the taps arrive late and bunched).
        /// </summary>
        private static bool DoubleShiftUnsafeHere()
        {
            if (SystemInformation.TerminalServerSession) return true;
            // 2: a full-screen app, 3: a full-screen Direct3D game, 4: presentation mode.
            if (SHQueryUserNotificationState(out int state) == 0 && state is 2 or 3 or 4) return true;
            StringBuilder className = new StringBuilder(64);
            return GetClassName(GetForegroundWindow(), className, className.Capacity) > 0
                && className.ToString() is "TscShellContainerClass" or "RAIL_WINDOW"; // Remote Desktop
        }

        /// <summary>Carries out a fix: erase, retype, then switch the window's keyboard if asked.</summary>
        private static bool Perform(LayoutAction action, ushort vk)
        {
            if (!SendReplacement(action.Backspaces, action.Text, action.PressEnter, action.ReplayKey ? vk : (ushort)0, action.SendKeyFirst ? vk : (ushort)0))
                return false;

            if (action.SwitchTo is KeyboardLanguage target)
            {
                IntPtr layout = target == KeyboardLanguage.Greek ? _greekLayout : _englishLayout;
                if (layout == IntPtr.Zero) layout = LayoutKeyboard.InstalledLayout(target);
                if (layout != IntPtr.Zero)
                {
                    IntPtr window = GetForegroundWindow();
                    _switchedTo = target;
                    _switchedThread = GetWindowThreadProcessId(window, out _);
                    _switchedUntil = Environment.TickCount64 + 500;
                    if (action.SendKeyFirst && _switchTimer != null)
                    {
                        // Windows reads a switch request before keys already waiting, so switching now would
                        // turn the accent key's Space English. Let the window finish it with the old keyboard.
                        FinishDeferredSwitch();
                        _deferredSwitchWindow = window;
                        _deferredSwitchLayout = layout;
                        _switchedUntil += _switchTimer.Interval;
                        _switchTimer.Start();
                    }
                    else LayoutKeyboard.Switch(window, layout);
                }
            }
            return true;
        }

        /// <summary>Switches the keyboard that was waiting, then types the keys held meanwhile, in order.</summary>
        private static void FinishDeferredSwitch()
        {
            if (_deferredSwitchLayout == IntPtr.Zero) return;
            _switchTimer?.Stop();
            LayoutKeyboard.Switch(_deferredSwitchWindow, _deferredSwitchLayout);
            _deferredSwitchWindow = _deferredSwitchLayout = IntPtr.Zero;
            if (_deferredKeys.Count == 0) return;

            INPUT[] inputs = new INPUT[_deferredKeys.Count];
            for (int i = 0; i < inputs.Length; i++)
            {
                KBDLLHOOKSTRUCT held = _deferredKeys[i];
                const uint LLKHF_EXTENDED = 0x01, LLKHF_UP = 0x80, KEYEVENTF_EXTENDEDKEY = 0x01, KEYEVENTF_KEYUP = 0x02;
                inputs[i] = new INPUT
                {
                    type = 1,
                    u = new InputUnion
                    {
                        ki = new KEYBDINPUT
                        {
                            wVk = (ushort)held.vkCode,
                            wScan = (ushort)held.scanCode,
                            dwFlags = ((held.flags & LLKHF_EXTENDED) != 0 ? KEYEVENTF_EXTENDEDKEY : 0)
                                | ((held.flags & LLKHF_UP) != 0 ? KEYEVENTF_KEYUP : 0),
                            // Not marked as GreekFlow's own: the hook handles them as the user's keys.
                            dwExtraInfo = IntPtr.Zero
                        }
                    }
                };
            }
            _deferredKeys.Clear();
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        private static readonly Dictionary<uint, string> _processNames = new Dictionary<uint, string>();
        private static readonly Dictionary<int, string> _displayNames = new Dictionary<int, string>();

        /// <summary>The program name ("chrome") of a process, remembered per process.</summary>
        private static string ProcessNameOf(uint processId)
        {
            if (!_processNames.TryGetValue(processId, out string? name))
            {
                using Process process = Process.GetProcessById((int)processId);
                name = process.ProcessName;
                if (_processNames.Count > 500) _processNames.Clear();
                _processNames[processId] = name;
            }
            return name;
        }

        /// <summary>Whether the window belongs to an app listed in excluded-apps.txt. Checked once per window switch.</summary>
        private static bool IsExcludedApp(IntPtr window)
        {
            try
            {
                GetWindowThreadProcessId(window, out uint processId);
                string name = ProcessNameOf(processId);
                if (processId != Environment.ProcessId) { _lastAppName = name; _lastAppProcessId = (int)processId; }
                return _excludedApps.Contains(name);
            }
            catch
            {
                return false; // the process may have exited
            }
        }

        /// <summary>
        /// Windows reports a new window in front: remember its app for "Keep off in…". The taskbar, the tray and
        /// the desktop don't count, so clicking the α still names the app the user was in.
        /// </summary>
        private static void OnForegroundChanged(IntPtr hook, uint eventType, IntPtr window, int idObject, int idChild, uint thread, uint time)
        {
            try
            {
                if (window == IntPtr.Zero || IsShellWindow(window)) return;
                GetWindowThreadProcessId(window, out uint processId);
                if (processId == 0 || processId == Environment.ProcessId) return;
                _lastAppName = ProcessNameOf(processId);
                _lastAppProcessId = (int)processId;
            }
            catch { /* the window or its process is already gone */ }
        }

        private static readonly string[] ShellWindowClasses =
            { "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland", "Progman", "WorkerW" };

        private static bool IsShellWindow(IntPtr window)
        {
            StringBuilder className = new StringBuilder(64);
            return GetClassName(window, className, className.Capacity) > 0 && Array.IndexOf(ShellWindowClasses, className.ToString()) >= 0;
        }

        /// <summary>The app the user was last in, with the name to show ("Google Chrome"), or null if none yet.</summary>
        private static (string Name, string DisplayName)? LastApp()
        {
            string? name = _lastAppName;
            if (name == null) return null;
            int processId = _lastAppProcessId;
            if (!_displayNames.TryGetValue(processId, out string? display))
            {
                display = DisplayNameOf(processId, name);
                if (_displayNames.Count > 200) _displayNames.Clear();
                _displayNames[processId] = display;
            }
            return (name, display);
        }

        /// <summary>"chrome" → "Google Chrome", from that very program's description when Windows lets us read it.</summary>
        private static string DisplayNameOf(int processId, string processName)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                string? description = process.MainModule?.FileVersionInfo.FileDescription;
                if (!string.IsNullOrWhiteSpace(description) && description.Length <= 40) return description.Trim();
            }
            catch { /* e.g. an app running as administrator, or one that has closed */ }
            return processName.Length > 0 ? char.ToUpperInvariant(processName[0]) + processName[1..] : processName; // "notepad" → "Notepad"
        }

        /// <summary>Clicking can move the caret, so the word typed so far no longer ends at the caret.</summary>
        private static IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && (wParam == (IntPtr)WM_LBUTTONDOWN || wParam == (IntPtr)WM_RBUTTONDOWN || wParam == (IntPtr)WM_MBUTTONDOWN))
                ResetEngines();
            return CallNextHookEx(_mouseHookID, nCode, wParam, lParam);
        }

        private static bool IsKeyDown(Keys key) => (GetAsyncKeyState(key) & 0x8000) != 0;

        /// <summary>Translates a virtual key (English keyboard layout) into what the processor needs.</summary>
        private static KeyPress ToKeyPress(Keys key, bool shiftPressed, bool shortcutModifier)
        {
            if (key is Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey or Keys.Capital
                    or Keys.ControlKey or Keys.LControlKey or Keys.RControlKey
                    or Keys.Menu or Keys.LMenu or Keys.RMenu or Keys.LWin or Keys.RWin)
                return new KeyPress(KeyType.Modifier);

            if (key >= Keys.A && key <= Keys.Z)
            {
                bool upperCase = shiftPressed ^ Control.IsKeyLocked(Keys.CapsLock);
                char c = (char)key;
                return new KeyPress(KeyType.WordChar, upperCase ? c : char.ToLowerInvariant(c), shortcutModifier);
            }

            if (key >= Keys.D0 && key <= Keys.D9 && !shiftPressed)
                return new KeyPress(KeyType.WordChar, (char)key, shortcutModifier);

            char? punctuation = (key, shiftPressed) switch
            {
                (Keys.OemPeriod, false) => '.',
                (Keys.OemPeriod, true) => '>',
                (Keys.Oemcomma, false) => ',',
                (Keys.Oemcomma, true) => '<',
                (Keys.Oem1, false) => ';',
                (Keys.Oem1, true) => ':',
                (Keys.OemQuestion, false) => '/',
                (Keys.OemQuestion, true) => '?',
                (Keys.D1, true) => '!',
                _ => null,
            };
            if (punctuation != null)
                return new KeyPress(KeyType.Punctuation, punctuation.Value, shortcutModifier);

            // Other keys that end a word: ) ( " ' - = [ ] \ ` Tab and the number pad's + - * /.
            // They are replayed after the conversion; only the apostrophe matters to the converter (σ', μ').
            if (key is Keys.Tab or Keys.OemQuotes or Keys.OemMinus or Keys.Oemplus or Keys.OemOpenBrackets
                    or Keys.OemCloseBrackets or Keys.OemPipe or Keys.OemBackslash or Keys.Oemtilde
                    or Keys.Add or Keys.Subtract or Keys.Multiply or Keys.Divide
                || (key >= Keys.D0 && key <= Keys.D9 && shiftPressed))
                return new KeyPress(KeyType.WordEnd, key == Keys.OemQuotes && !shiftPressed ? '\'' : '\0', shortcutModifier);

            return key switch
            {
                Keys.Back => new KeyPress(KeyType.Backspace, '\0', shortcutModifier),
                Keys.Space => new KeyPress(KeyType.Space, ' ', shortcutModifier),
                Keys.Enter => new KeyPress(KeyType.Enter, '\0', shortcutModifier),
                _ => new KeyPress(KeyType.Other, '\0', shortcutModifier),
            };
        }

        private static Conversion? Convert(string word) => _converter?.Convert(word);

        /// <summary>Erases the typed word and types the replacement. Returns false if Windows accepted none of it.</summary>
        /// <param name="replayKey">A virtual key to press after the text (0 for none), e.g. the ) that ended the word.</param>
        /// <param name="firstKey">A virtual key to press before anything else (0 for none): the key that completes an accent key.</param>
        private static bool SendReplacement(int charsToErase, string replacement, bool appendEnter, ushort replayKey, ushort firstKey = 0)
        {
            List<INPUT> inputs = new List<INPUT>();

            if (firstKey != 0)
            {
                inputs.Add(CreateKeyInput(firstKey, false));
                inputs.Add(CreateKeyInput(firstKey, true));
            }

            // Chrome's and Edge's address bar show a guess after the caret ("ti" + "tanic.com"), selected. The first
            // Backspace would only remove that guess and leave a letter of the word ("tτι"). A Space typed first takes
            // the guess's place (addresses have no spaces, so no new guess comes), and one more Backspace erases it.
            // In a web page or any other box it is typed and erased, and the text after the caret stays.
            bool clearGuess = charsToErase > 0 && InChromiumWindow();
            if (clearGuess)
            {
                inputs.Add(CreateKeyInput(0x20, false));
                inputs.Add(CreateKeyInput(0x20, true));
            }

            for (int i = 0; i < charsToErase + (clearGuess ? 1 : 0); i++)
            {
                inputs.Add(CreateKeyInput(0x08, false));
                inputs.Add(CreateKeyInput(0x08, true));
            }

            foreach (char c in replacement)
            {
                if (c == ' ')
                {
                    // A real Space key press works in more applications than a Unicode space.
                    inputs.Add(CreateKeyInput(0x20, false));
                    inputs.Add(CreateKeyInput(0x20, true));
                }
                else
                {
                    inputs.Add(CreateUnicodeInput(c, false));
                    inputs.Add(CreateUnicodeInput(c, true));
                }
            }

            if (appendEnter)
            {
                inputs.Add(CreateKeyInput(0x0D, false));
                inputs.Add(CreateKeyInput(0x0D, true));
            }

            if (replayKey != 0)
            {
                // Sent as the same key, with Shift still held, so the keyboard layout picks the character.
                inputs.Add(CreateKeyInput(replayKey, false));
                inputs.Add(CreateKeyInput(replayKey, true));
            }

            if (inputs.Count == 0) return true;
            uint sent = SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
            return sent > 0;
        }

        /// <summary>
        /// True in Chrome, Edge, Brave and other Chromium browsers (and apps built on them): their windows are all
        /// Chrome_WidgetWin_1, the address bar and the web page alike.
        /// </summary>
        private static bool InChromiumWindow()
        {
            StringBuilder className = new StringBuilder(32);
            return GetClassName(GetForegroundWindow(), className, className.Capacity) > 0 && className.ToString() == "Chrome_WidgetWin_1";
        }

        private static INPUT CreateKeyInput(ushort vk, bool keyUp)
        {
            return new INPUT
            {
                type = 1,
                u = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = vk,
                        wScan = 0,
                        dwFlags = keyUp ? 0x0002u : 0x0000u,
                        time = 0,
                        dwExtraInfo = InjectedMarker
                    }
                }
            };
        }
        private static INPUT CreateUnicodeInput(char c, bool keyUp)
        {
            return new INPUT
            {
                type = 1,
                u = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = c,
                        dwFlags = 0x0004u | (keyUp ? 0x0002u : 0x0000u),
                        time = 0,
                        dwExtraInfo = InjectedMarker
                    }
                }
            };
        }
        private static readonly byte[]?[] _toggleSounds = new byte[]?[2];

        /// <summary>A short two-note chime: rising for on, falling for off. Each is built once.</summary>
        private static void PlayToggleSound(bool turnedOn)
        {
            if (!Settings.Sounds) return;
            Task.Run(() =>
            {
                try
                {
                    byte[] wav = _toggleSounds[turnedOn ? 1 : 0] ??= BuildChime(turnedOn ? 600.0 : 900.0, turnedOn ? 900.0 : 500.0);
                    using MemoryStream ms = new MemoryStream(wav, writable: false);
                    using System.Media.SoundPlayer player = new System.Media.SoundPlayer(ms);
                    player.PlaySync();
                }
                catch { /* Αγνοούμε αν δεν υπάρχει συσκευή ήχου */ }
            });
        }

        private static byte[] BuildChime(double freq1, double freq2)
        {
            const int sampleRate = 44100;
            int samples1 = sampleRate * 100 / 1000;
            int samples2 = sampleRate * 120 / 1000;
            int totalSamples = samples1 + samples2;

            using MemoryStream ms = new MemoryStream();
            using BinaryWriter writer = new BinaryWriter(ms);
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + totalSamples * 2);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // Mono
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(totalSamples * 2);

            for (int i = 0; i < totalSamples; i++)
            {
                double t = (double)i / sampleRate;
                bool isFirst = i < samples1;
                double freq = isFirst ? freq1 : freq2;
                int localIndex = isFirst ? i : i - samples1;
                int localTotal = isFirst ? samples1 : samples2;
                double envelope = 1.0 - (double)localIndex / localTotal;
                writer.Write((short)(Math.Sin(2 * Math.PI * freq * t) * 14000 * envelope));
            }

            writer.Flush();
            return ms.ToArray();
        }

        #region Win32 API Imports & Structs
        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)]
        struct KBDLLHOOKSTRUCT { public uint vkCode; public uint scanCode; public uint flags; public uint time; public IntPtr dwExtraInfo; }
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true, EntryPoint = "SetWindowsHookEx")]
        private static extern IntPtr SetWindowsHookExMouse(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(Keys vKey);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [StructLayout(LayoutKind.Sequential)]
        struct INPUT { public uint type; public InputUnion u; }
        [StructLayout(LayoutKind.Explicit)]
        struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)]
        struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)]
        struct HARDWAREINPUT { public uint uMsg; public ushort wParamL; public ushort wParamH; }
        private static IntPtr SetHook(LowLevelKeyboardProc proc)
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule? curModule = curProcess.MainModule)
            {
                return SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(curModule?.ModuleName ?? ""), 0);
            }
        }
        private static IntPtr SetMouseHook(LowLevelMouseProc proc)
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule? curModule = curProcess.MainModule)
            {
                return SetWindowsHookExMouse(WH_MOUSE_LL, proc, GetModuleHandle(curModule?.ModuleName ?? ""), 0);
            }
        }
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int state);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private delegate void WinEventDelegate(IntPtr hook, uint eventType, IntPtr window, int idObject, int idChild, uint thread, uint time);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate callback, uint idProcess, uint idThread, uint flags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWinEvent(IntPtr hook);

        // Unicode: the buffer holds two-byte characters (see LayoutKeyboard.ToUnicodeEx).
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder className, int maxCount);

        private static bool IsTargetKeyboardLayoutActive()
        {
            IntPtr foregroundWindow = GetForegroundWindow();
            uint threadId = GetWindowThreadProcessId(foregroundWindow, out _);
            IntPtr hkl = GetKeyboardLayout(threadId);
            int langId = (int)((long)hkl & 0xFFFF);

            // Any English layout (US, UK, US-International…): the low 10 bits are the primary language.
            const int LANG_ENGLISH = 0x09;
            return (langId & 0x3FF) == LANG_ENGLISH;
        }

        #endregion
    }
}
