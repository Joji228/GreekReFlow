using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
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
        public const string COPYRIGHT_NOTICE = "GreekFlow v1.0.1 - Copyright © 2026 Efstathios Tsasakos.\nLicensed Under GPLv3.";

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;

        private static LowLevelKeyboardProc _proc = HookCallback;
        private static IntPtr _hookID = IntPtr.Zero;

        private static bool _isEnabled = true;
        private static bool _isInjecting = false;
        private static StringBuilder _currentWord = new StringBuilder();

        private static StatusOverlay? _overlay;
        private static TrayManager? _trayManager;

        private static GreeklishConverter? _converter;

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            LoadConverter();

            _overlay = new StatusOverlay();
            _trayManager = new TrayManager(_isEnabled, COPYRIGHT_NOTICE);
            _trayManager.OnToggleRequested += ToggleAppState;

            _hookID = SetHook(_proc);

            PlayToggleSound(_isEnabled);
            _overlay.ShowStatus(_isEnabled);
            string gettingStartedText =
            "GreekFlow is now running in your system tray (bottom-right).\n\n" +
            "QUICK START:\n" +
            "1. Set your Windows keyboard to English (US) and type Greeklish as usual.\n" +
            "2. Press Space, Enter, or punctuation to convert words into accented Greek.\n" +
            "3. Common English terms (e.g., email, meeting, Google) are automatically preserved.\n" +
            "4. Capitalize proper names (e.g., Maria, Stathi) for accurate accent placement.\n\n" +
            "CONTROLS:\n" +
            "• Shift + Space : Toggle ON / OFF\n" +
            "• Alt + Shift : Switch to Greek (auto-pauses GreekFlow)\n" +
            "• Tray Icon (Right-click) : Exit\n\n" +
            "No user data is logged or transmitted. Hopefully, it will have been worth the weight.";

            TrayManager.ShowCustomDialog("Getting Started", gettingStartedText);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect(); //Optimization για να ρίξω τη χρήση RAM

            Application.Run();

            UnhookWindowsHookEx(_hookID);
            _trayManager.Dispose();
        }
        private static void WriteDiagnosticLog(string message)
        {
            try
            {
                string logPath = Path.Combine(AppContext.BaseDirectory, "greekflow.log");
                File.WriteAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
            catch { /* Αγνοούμε αν ο φάκελος είναι read-only */ }
        }


        private static void LoadConverter()
        {
            try
            {
                _converter = GreeklishConverter.LoadEmbedded();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"ΠΡΟΣΟΧΗ: Δεν φορτώθηκαν τα λεξικά!\n{ex.Message}", "GreekFlow Error");
                return;
            }

            if (_converter.GreekWordCount == 0 || _converter.EnglishWordCount == 0)
            {
                MessageBox.Show(
                    $"ΠΡΟΣΟΧΗ: Δεν φορτώθηκαν τα λεξικά!\nΕλληνικά: {_converter.GreekWordCount}\nΑγγλικά: {_converter.EnglishWordCount}",
                    "GreekFlow Error"
                );
            }
        }

        private static void ToggleAppState()
        {
            _isEnabled = !_isEnabled;
            _currentWord.Clear();
            PlayToggleSound(_isEnabled);
            _overlay?.ShowStatus(_isEnabled);
            _trayManager?.UpdateStatus(_isEnabled);
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam == (IntPtr)WM_KEYDOWN && !_isInjecting)
            {
                int vkCode = Marshal.ReadInt32(lParam);
                Keys key = (Keys)vkCode;

                bool shiftPressed = ((GetKeyState((int)Keys.LShiftKey) & 0x8000) != 0) ||
                                    ((GetKeyState((int)Keys.RShiftKey) & 0x8000) != 0);
                bool capsLockOn = Control.IsKeyLocked(Keys.CapsLock);
                bool isUpperCase = shiftPressed ^ capsLockOn;

                if (shiftPressed && key == Keys.Space)
                {
                    ToggleAppState();
                    return (IntPtr)1;
                }

                if (!_isEnabled || !IsTargetKeyboardLayoutActive())
                {
                    _currentWord.Clear();
                    return CallNextHookEx(_hookID, nCode, wParam, lParam);
                }

                bool isSpaceOrEnter = (key == Keys.Space || key == Keys.Enter);
                bool isPunctuation = (key == Keys.OemPeriod || key == Keys.Oemcomma || key == Keys.Oem1 || key == Keys.OemQuestion ||
                                     (shiftPressed && (key == Keys.D1 || key == Keys.Oem1 || key == Keys.OemQuestion)));

                if (isSpaceOrEnter || isPunctuation)
                {
                    if (_currentWord.Length > 0)
                    {
                        string typed = _currentWord.ToString();
                        _currentWord.Clear();

                        if (TryProcessAndReplace(typed, key == Keys.Enter, isPunctuation))
                        {
                            if (isSpaceOrEnter)
                                return (IntPtr)1;
                        }
                    }
                }
                else if (key == Keys.Back && _currentWord.Length > 0)
                {
                    _currentWord.Length--;
                }
                else if ((key >= Keys.A && key <= Keys.Z) || (key >= Keys.D0 && key <= Keys.D9 && !shiftPressed))
                {
                    char c = (char)vkCode;
                    _currentWord.Append(isUpperCase ? char.ToUpper(c) : char.ToLower(c));
                }
                else if (key != Keys.LShiftKey && key != Keys.RShiftKey && key != Keys.ShiftKey && key != Keys.Capital)
                {
                    _currentWord.Clear();
                }
            }

            return CallNextHookEx(_hookID, nCode, wParam, lParam);
        }


        private static bool TryProcessAndReplace(string word, bool isEnter, bool isPunctuation = false)
        {
            Conversion? conversion = _converter?.Convert(word);
            if (conversion is null) return false;

            if (conversion.Value.Source == ConversionSource.Transliteration)
                Debug.WriteLine($"[GREEKFLOW DEBUG] Λέξη: '{word}' -> Αποτέλεσμα: '{conversion.Value.Text}' (Από fallback)");

            InstantReplace(word.Length, conversion.Value.Text, isEnter, isPunctuation);
            return true;
        }

        private static void InstantReplace(int charsToErase, string replacement, bool appendEnter, bool isPunctuation = false)
        {
            _isInjecting = true;
            List<INPUT> inputs = new List<INPUT>();

            try
            {
                for (int i = 0; i < charsToErase; i++)
                {
                    inputs.Add(CreateKeyInput(0x08, false));
                    inputs.Add(CreateKeyInput(0x08, true));
                }

                foreach (char c in replacement)
                {
                    inputs.Add(CreateUnicodeInput(c, false));
                    inputs.Add(CreateUnicodeInput(c, true));
                }

                if (appendEnter)
                {
                    inputs.Add(CreateKeyInput(0x0D, false));
                    inputs.Add(CreateKeyInput(0x0D, true));
                }
                else if (!isPunctuation)
                {
                    inputs.Add(CreateKeyInput(0x20, false));
                    inputs.Add(CreateKeyInput(0x20, true));
                }

                SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
            }
            finally
            {
                _isInjecting = false;
            }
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
                        dwExtraInfo = IntPtr.Zero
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
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
        }
        private static void PlayToggleSound(bool turnedOn)
        {
            Task.Run(() =>
            {
                try
                {
                    int sampleRate = 44100;
                    int firstMs = 100;
                    int secondMs = 120;
                    int samples1 = sampleRate * firstMs / 1000;
                    int samples2 = sampleRate * secondMs / 1000;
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

                    double freq1 = turnedOn ? 600.0 : 900.0;
                    double freq2 = turnedOn ? 900.0 : 500.0;

                    for (int i = 0; i < totalSamples; i++)
                    {
                        double t = (double)i / sampleRate;
                        bool isFirst = i < samples1;
                        double freq = isFirst ? freq1 : freq2;
                        int localIndex = isFirst ? i : (i - samples1);
                        int localTotal = isFirst ? samples1 : samples2;

                        double envelope = 1.0 - ((double)localIndex / localTotal);
                        short sample = (short)(Math.Sin(2 * Math.PI * freq * t) * 14000 * envelope);
                        writer.Write(sample);
                    }

                    ms.Position = 0;
                    using System.Media.SoundPlayer player = new System.Media.SoundPlayer(ms);
                    player.PlaySync();
                }
                catch { /* Αγνοούμε αν δεν υπάρχει συσκευή ήχου */ }
            });
        }

        #region Win32 API Imports & Structs
        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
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
        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);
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

            return langId == 0x0409;
        }

        #endregion
    }
}
