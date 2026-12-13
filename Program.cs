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

        private static readonly string KeptWordsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GreekFlow", "kept-words.txt");
        private static readonly object KeptWordsFileLock = new object();

        private static readonly string ExcludedAppsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GreekFlow", "excluded-apps.txt");
        private static readonly ExcludedApps _excludedApps = new ExcludedApps(ExcludedAppsPath);
        private static bool _foregroundAppExcluded;
        private static string? _lastAppName; // the program the user last typed in, for "Keep off in…"
        private static DateTime _keptWordsStamp; // when kept-words.txt was last read or written by us

        private static bool _startedByWindows;
        private static UpdateInfo? _update;      // a newer version found on GitHub
        private static bool _updating;
        private static System.Windows.Forms.Timer? _updateTimer;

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

            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (!LoadConverter()) return;
            ReleaseLoadingMemory();

            _startedByWindows = args.Contains(TrayManager.StartupArgument);
            Updater.CleanUp();

            _overlay = new StatusOverlay();
            _trayManager = new TrayManager(_isEnabled, KeptWordsPath, ExcludedAppsPath, _excludedApps, () => _lastAppName);
            _trayManager.OnToggleRequested += ToggleAppState;
            _trayManager.ExcludedAppsChanged += () => _lastForegroundWindow = IntPtr.Zero; // re-check on the next key

            _hookID = SetHook(_proc);
            _mouseHookID = SetMouseHook(_mouseProc);

            if (justUpdated) _overlay.ShowMessage("GreekFlow", $"updated to {Updater.Current}", Theme.Accent);
            else
            {
                if (!_startedByWindows && !Settings.IsFirstRun) PlayToggleSound(_isEnabled);
                _overlay.ShowStatus(_isEnabled);
            }

            ThreadPool.RegisterWaitForSingleObject(showSignal, (state, timedOut) =>
                _overlay.BeginInvoke(() => _overlay.ShowMessage("GreekFlow", _isEnabled ? "is already running" : "is running, but off", _isEnabled ? Theme.Accent : Theme.Off)),
                null, Timeout.Infinite, false);

            _trayManager.SettingsChanged += ApplySettings;
            _trayManager.UpdateRequested += InstallUpdate;
            _trayManager.CheckForUpdatesRequested += CheckForUpdatesNow;
            if (Settings.IsFirstRun)
            {
                bool[] choices = InfoDialog.Show(HelpContent.Help(welcome: true), _trayManager.AppIcon);
                if (choices[0]) _trayManager.SetStartup(true);
                Settings.Sounds = choices[1];
                Settings.GreekQuestionMark = choices[2];
                Settings.CheckForUpdates = choices[3];
                Settings.MarkFirstRunDone();
                ApplySettings();
            }

            ScheduleUpdateChecks();
            Application.Run();

            UnhookWindowsHookEx(_hookID);
            UnhookWindowsHookEx(_mouseHookID);
            _trayManager.Dispose();
            try { singleInstance.ReleaseMutex(); } catch { /* not held */ }
        }

        /// <summary>Asks GitHub for a new version a minute after start, then about once a day.</summary>
        private static void ScheduleUpdateChecks()
        {
            _updateTimer = new System.Windows.Forms.Timer { Interval = 60_000 };
            _updateTimer.Tick += async (s, e) =>
            {
                _updateTimer.Interval = 60 * 60 * 1000; // then look hourly whether a day has passed
                if (!Settings.CheckForUpdates || _update != null) return;
                if (DateTime.UtcNow - Settings.LastUpdateCheck < TimeSpan.FromHours(23)) return;
                try
                {
                    UpdateInfo? update = await Updater.CheckAsync();
                    Settings.LastUpdateCheck = DateTime.UtcNow;
                    if (update != null) OfferUpdate(update, announce: true);
                }
                catch { /* offline: try again later */ }
            };
            _updateTimer.Start();
        }

        /// <summary>Help → Check for updates.</summary>
        private static async void CheckForUpdatesNow()
        {
            UpdateInfo? update;
            try
            {
                update = await Updater.CheckAsync();
                Settings.LastUpdateCheck = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Couldn't reach GitHub to check for updates.\n\n{ex.Message}", "GreekFlow", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (update == null)
            {
                MessageBox.Show($"You have the latest version, {Updater.Current}.", "GreekFlow");
                return;
            }

            OfferUpdate(update, announce: false);
            if (MessageBox.Show($"GreekFlow {update.Version} is out. You have {Updater.Current}.\n\nUpdate now? It takes a few seconds, then GreekFlow restarts.",
                    "GreekFlow", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                InstallUpdate();
        }

        /// <summary>Puts "Update to …" in the menu, and tells the user once per version.</summary>
        private static void OfferUpdate(UpdateInfo update, bool announce)
        {
            _update = update;
            _trayManager?.ShowUpdate(update.Version);
            string version = update.Version.ToString();
            if (announce && Settings.AnnouncedVersion != version)
            {
                Settings.AnnouncedVersion = version;
                _trayManager?.ShowNotification($"GreekFlow {version} is out", "Click here, or click the α and choose Update.", InstallUpdate);
            }
        }

        private static async void InstallUpdate()
        {
            if (_update == null || _updating) return;
            _updating = true;
            _overlay?.ShowMessage("GreekFlow", $"updating to {_update.Version}…", Theme.Accent);
            try
            {
                await Updater.InstallAsync(_update);
            }
            catch (Exception ex)
            {
                _updating = false;
                if (MessageBox.Show($"GreekFlow couldn't update itself.\n\n{ex.Message}\n\nOpen the download page to update by hand?",
                        "GreekFlow", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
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

        /// <returns>False if GreekFlow can't work, after telling the user why.</returns>
        private static bool LoadConverter()
        {
            string? problem;
            try
            {
                _converter = GreeklishConverter.LoadEmbedded();
                _processor = new KeystrokeProcessor(Convert);
                _processor.WordKeptAsTyped += RememberKeptWord;
                ApplySettings();
                ReloadKeptWordsIfEdited();
                problem = _converter.GreekWordCount == 0 || _converter.EnglishWordCount == 0 ? "The dictionaries inside GreekFlow.exe are empty." : null;
            }
            catch (Exception ex)
            {
                problem = ex.Message;
            }

            if (problem == null) return true;
            MessageBox.Show($"GreekFlow couldn't load its dictionaries, so it can't run.\n\n{problem}\n\nTry downloading GreekFlow.exe again.",
                "GreekFlow", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }

        private static void ApplySettings()
        {
            if (_processor != null) _processor.GreekQuestionMark = Settings.GreekQuestionMark;
        }

        /// <summary>Loads kept-words.txt at start, and again whenever the user has edited it.</summary>
        private static void ReloadKeptWordsIfEdited()
        {
            // Called from the keyboard hook, so never wait: if a word is being saved right now, check next time.
            if (_converter == null || !Monitor.TryEnter(KeptWordsFileLock)) return;
            try
            {
                DateTime stamp = File.Exists(KeptWordsPath) ? File.GetLastWriteTimeUtc(KeptWordsPath) : DateTime.MinValue;
                if (stamp == _keptWordsStamp) return;
                _keptWordsStamp = stamp;
                _converter.ReplaceKeptWords(UserListFile.Read(KeptWordsPath).ToList());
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
            // Write in the background: the keyboard hook must return quickly.
            Task.Run(() =>
            {
                try
                {
                    lock (KeptWordsFileLock)
                    {
                        UserListFile.Append(KeptWordsPath, word, UserListFile.KeptWordsHeader);
                        _keptWordsStamp = File.GetLastWriteTimeUtc(KeptWordsPath); // our own change: nothing to reload
                    }
                }
                catch { /* Αγνοούμε αν ο φάκελος είναι read-only */ }
            });
        }

        private static void ToggleAppState()
        {
            _isEnabled = !_isEnabled;
            _processor?.Reset();
            PlayToggleSound(_isEnabled);
            _overlay?.ShowStatus(_isEnabled);
            _trayManager?.UpdateStatus(_isEnabled);
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam == (IntPtr)WM_KEYDOWN)
            {
                KBDLLHOOKSTRUCT info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                if (info.dwExtraInfo == InjectedMarker)
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);

                Keys key = (Keys)info.vkCode;

                // GetKeyState is not reliable inside a low-level hook; GetAsyncKeyState is.
                bool shiftPressed = IsKeyDown(Keys.ShiftKey);
                bool shortcutModifier = IsKeyDown(Keys.ControlKey) || IsKeyDown(Keys.Menu) || IsKeyDown(Keys.LWin) || IsKeyDown(Keys.RWin);

                if (shiftPressed && !shortcutModifier && key == Keys.Space)
                {
                    ToggleAppState();
                    return (IntPtr)1;
                }

                if (_processor == null || !_isEnabled || !IsTargetKeyboardLayoutActive())
                {
                    _processor?.Reset();
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }

                // Typing in another window: the word so far belongs to the previous one.
                IntPtr foreground = GetForegroundWindow();
                if (foreground != _lastForegroundWindow)
                {
                    _lastForegroundWindow = foreground;
                    _processor.Reset();
                    _foregroundAppExcluded = IsExcludedApp(foreground);
                    ReloadKeptWordsIfEdited();
                }

                if (_foregroundAppExcluded)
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
            }

            return CallNextHookEx(_hookID, nCode, wParam, lParam);
        }

        private static readonly Dictionary<uint, string> _processNames = new Dictionary<uint, string>();

        /// <summary>Whether the window belongs to an app listed in excluded-apps.txt. Checked once per window switch.</summary>
        private static bool IsExcludedApp(IntPtr window)
        {
            try
            {
                GetWindowThreadProcessId(window, out uint processId);
                if (!_processNames.TryGetValue(processId, out string? name))
                {
                    using Process process = Process.GetProcessById((int)processId);
                    name = process.ProcessName;
                    if (_processNames.Count > 500) _processNames.Clear();
                    _processNames[processId] = name;
                }
                if (processId != Environment.ProcessId) _lastAppName = name;
                return _excludedApps.Contains(name);
            }
            catch
            {
                return false; // the process may have exited
            }
        }

        /// <summary>Clicking can move the caret, so the word typed so far no longer ends at the caret.</summary>
        private static IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && (wParam == (IntPtr)WM_LBUTTONDOWN || wParam == (IntPtr)WM_RBUTTONDOWN || wParam == (IntPtr)WM_MBUTTONDOWN))
                _processor?.Reset();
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

        private static Conversion? Convert(string word)
        {
            Conversion? conversion = _converter?.Convert(word);
            if (conversion?.Source == ConversionSource.Transliteration)
                Debug.WriteLine($"[GREEKFLOW DEBUG] Λέξη: '{word}' -> Αποτέλεσμα: '{conversion.Value.Text}' (Από fallback)");
            return conversion;
        }

        /// <summary>Erases the typed word and types the replacement. Returns false if Windows accepted none of it.</summary>
        /// <param name="replayKey">A virtual key to press after the text (0 for none), e.g. the ) that ended the word.</param>
        private static bool SendReplacement(int charsToErase, string replacement, bool appendEnter, ushort replayKey)
        {
            List<INPUT> inputs = new List<INPUT>();

            for (int i = 0; i < charsToErase; i++)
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

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

        private static bool IsTargetKeyboardLayoutActive()
        {
            IntPtr foregroundWindow = GetForegroundWindow();
            uint threadId = GetWindowThreadProcessId(foregroundWindow, out _);
            IntPtr hkl = GetKeyboardLayout(threadId);
            int langId = (int)hkl & 0xFFFF;

            // Any English layout (US, UK, US-International…): the low 10 bits are the primary language.
            const int LANG_ENGLISH = 0x09;
            return (langId & 0x3FF) == LANG_ENGLISH;
        }

        #endregion
    }
}
