using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GreekFlow.Core;
using Microsoft.Win32; // Προσθήκη Προγράμματος στο Startup των Windows

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)
// Αυτό το πρόγραμμα γράφτηκε από τον Ευστάθιο Τσασάκο στις 12-12-2026

namespace GreekFlow
{
    public class TrayManager : IDisposable
    {
        private readonly ToolStripMenuItem _toggleMenuItem;
        private readonly ToolStripMenuItem _appMenuItem;
        private readonly ToolStripMenuItem _startupMenuItem;
        private readonly NotifyIcon notifyIcon;
        private readonly Icon appIcon;
        private readonly Icon iconOn;
        private readonly Icon iconOff;
        private readonly Func<string?> _lastApp;
        private readonly ExcludedApps _excludedApps;
        private readonly string _excludedAppsPath;

        public event Action? OnToggleRequested; // Ειδοποίηση του προγράμματος όταν ο χρήστης πατάει On/Off

        /// <summary>The user turned GreekFlow off or back on for one app from the menu.</summary>
        public event Action? ExcludedAppsChanged;

        /// <param name="lastApp">The program name of the app the user last typed in, if known.</param>
        public TrayManager(bool initialState, string keptWordsPath, string excludedAppsPath, ExcludedApps excludedApps, Func<string?> lastApp)
        {
            _lastApp = lastApp;
            _excludedApps = excludedApps;
            _excludedAppsPath = excludedAppsPath;

            appIcon = LoadAppIcon();
            iconOn = new Icon(appIcon, SystemInformation.SmallIconSize);
            iconOff = CreateDisabledIcon(iconOn);
            notifyIcon = new NotifyIcon
            {
                Icon = initialState ? iconOn : iconOff,
                Visible = true
            };

            ContextMenuStrip contextMenu = new ContextMenuStrip
            {
                Renderer = new MenuRenderer(),
                Font = new Font("Segoe UI", 9.5f),
                ShowImageMargin = false,
                ShowCheckMargin = true,
                Padding = new Padding(0, 4, 0, 4),
            };

            // Double-clicking the tray icon does the same: shown in bold, as Windows does for a default action.
            _toggleMenuItem = new ToolStripMenuItem("Turn off", null, (s, e) => OnToggleRequested?.Invoke())
            {
                ShortcutKeyDisplayString = "Shift+Space",
            };
            _toggleMenuItem.Font = new Font(contextMenu.Font, FontStyle.Bold);

            _appMenuItem = new ToolStripMenuItem("", null, (s, e) => ToggleLastApp());

            _startupMenuItem = new ToolStripMenuItem("Start with Windows", null, (s, e) => SetStartup(!IsStartupEnabled()))
            {
                Checked = IsStartupEnabled()
            };

            ToolStripMenuItem keptWordsMenuItem = new ToolStripMenuItem("Words kept as typed…", null,
                (s, e) => OpenUserList(keptWordsPath, UserListFile.KeptWordsHeader));

            ToolStripMenuItem excludedAppsMenuItem = new ToolStripMenuItem("Apps where it's off…", null,
                (s, e) => OpenUserList(excludedAppsPath, UserListFile.ExcludedAppsHeader));

            ToolStripMenuItem helpMenuItem = new ToolStripMenuItem("How to use", null, (s, e) => InfoDialog.Show(HelpContent.GettingStarted(), appIcon));
            ToolStripMenuItem aboutMenuItem = new ToolStripMenuItem("About", null, (s, e) => InfoDialog.Show(HelpContent.About(), appIcon));
            ToolStripMenuItem exitMenuItem = new ToolStripMenuItem("Exit", null, (s, e) => Application.Exit());

            contextMenu.Items.Add(_toggleMenuItem);
            contextMenu.Items.Add(_appMenuItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(_startupMenuItem);
            contextMenu.Items.Add(keptWordsMenuItem);
            contextMenu.Items.Add(excludedAppsMenuItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(helpMenuItem);
            contextMenu.Items.Add(aboutMenuItem);
            contextMenu.Items.Add(exitMenuItem);

            foreach (ToolStripItem item in contextMenu.Items)
                if (item is ToolStripMenuItem) item.Padding = new Padding(4, 5, 4, 5);

            contextMenu.Opening += (s, e) =>
            {
                Theme.Refresh();
                UpdateAppMenuItem();
            };

            notifyIcon.ContextMenuStrip = contextMenu;
            notifyIcon.DoubleClick += (s, e) => OnToggleRequested?.Invoke();

            RefreshStartupPath();
            UpdateStatus(initialState);
        }

        public Icon AppIcon => appIcon;

        /// <summary>"Keep off in Visual Studio Code": one click to stop GreekFlow in the app the user was just typing in.</summary>
        private void UpdateAppMenuItem()
        {
            string? app = _lastApp();
            _appMenuItem.Visible = app != null;
            if (app == null) return;

            _appMenuItem.Text = $"Keep off in {FriendlyAppName(app)}";
            _appMenuItem.Checked = _excludedApps.Contains(app);
        }

        private void ToggleLastApp()
        {
            string? app = _lastApp();
            if (app == null) return;
            try
            {
                if (_excludedApps.Contains(app)) UserListFile.Remove(_excludedAppsPath, app);
                else UserListFile.Append(_excludedAppsPath, app, UserListFile.ExcludedAppsHeader);
                ExcludedAppsChanged?.Invoke();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Couldn't update the list of apps.\n{ex.Message}", "GreekFlow");
            }
        }

        /// <summary>"Code" → "Visual Studio Code", from the program's own description when Windows lets us read it.</summary>
        private static string FriendlyAppName(string processName)
        {
            try
            {
                Process[] processes = Process.GetProcessesByName(processName);
                try
                {
                    string? description = processes.Length > 0 ? processes[0].MainModule?.FileVersionInfo.FileDescription : null;
                    if (!string.IsNullOrWhiteSpace(description) && description.Length <= 40) return description.Trim();
                }
                finally
                {
                    foreach (Process process in processes) process.Dispose();
                }
            }
            catch { /* e.g. an app running as administrator */ }
            return processName;
        }

        /// <summary>Opens one of the user's list files in the default text editor, creating it first if needed.</summary>
        private static void OpenUserList(string path, string header)
        {
            try
            {
                UserListFile.EnsureExists(path, header);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Couldn't open {path}\n{ex.Message}", "GreekFlow");
            }
        }

        public void UpdateStatus(bool isEnabled)
        {
            notifyIcon.Icon = isEnabled ? iconOn : iconOff;
            notifyIcon.Text = isEnabled ? "GreekFlow is on\nShift+Space to pause" : "GreekFlow is off\nShift+Space to turn on";
            _toggleMenuItem.Text = isEnabled ? "Turn off" : "Turn on";
        }

        /// <summary>The app icon with all its sizes, so each place can pick a sharp one.</summary>
        private static Icon LoadAppIcon()
        {
            using Stream? iconStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("GreekFlow.app.ico");
            return iconStream != null ? new Icon(iconStream) : (Icon)SystemIcons.Application.Clone();
        }

        private static Icon CreateDisabledIcon(Icon originalIcon)
        {
            using Bitmap source = originalIcon.ToBitmap();
            Bitmap grayBitmap = new Bitmap(source.Width, source.Height);

            using (Graphics g = Graphics.FromImage(grayBitmap))
            {
                ColorMatrix colorMatrix = new ColorMatrix(new float[][]
                {
                    new float[] { 0.30f, 0.30f, 0.30f, 0, 0 },
                    new float[] { 0.59f, 0.59f, 0.59f, 0, 0 },
                    new float[] { 0.11f, 0.11f, 0.11f, 0, 0 },
                    new float[] { 0,     0,     0,     0.55f, 0 },
                    new float[] { 0,     0,     0,     0, 1 }
                });

                using ImageAttributes attributes = new ImageAttributes();
                attributes.SetColorMatrix(colorMatrix);

                g.DrawImage(
                    source,
                    new Rectangle(0, 0, source.Width, source.Height),
                    0, 0, source.Width, source.Height,
                    GraphicsUnit.Pixel,
                    attributes
                );
            }

            IntPtr hIcon = grayBitmap.GetHicon();
            Icon disabledIcon = (Icon)Icon.FromHandle(hIcon).Clone();
            DestroyIcon(hIcon);
            grayBitmap.Dispose();

            return disabledIcon;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private const string SETTINGS_REGISTRY_KEY = @"SOFTWARE\GreekFlow";
        private const string FIRST_RUN_VALUE = "GettingStartedShown";

        /// <summary>True until the Getting Started dialog has been shown once.</summary>
        public static bool IsFirstRun()
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(SETTINGS_REGISTRY_KEY, false);
                return key?.GetValue(FIRST_RUN_VALUE) == null;
            }
            catch
            {
                return true;
            }
        }

        public static void MarkFirstRunDone()
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(SETTINGS_REGISTRY_KEY);
                key.SetValue(FIRST_RUN_VALUE, 1, RegistryValueKind.DWord);
            }
            catch { /* Χωρίς πρόσβαση στο registry απλώς θα ξαναεμφανιστεί */ }
        }

        private const string RUN_REGISTRY_KEY = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string APP_REGISTRY_NAME = "GreekFlow";

        /// <summary>Passed when Windows starts GreekFlow at sign-in, so it can start quietly.</summary>
        public const string StartupArgument = "--startup";

        private static string StartupCommand => $"\"{Environment.ProcessPath ?? Application.ExecutablePath}\" {StartupArgument}";

        private static bool IsStartupEnabled()
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RUN_REGISTRY_KEY, false);
                return key?.GetValue(APP_REGISTRY_NAME) != null;
            }
            catch
            {
                return false;
            }
        }

        public void SetStartup(bool enabled)
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(RUN_REGISTRY_KEY);
                if (enabled) key.SetValue(APP_REGISTRY_NAME, StartupCommand);
                else key.DeleteValue(APP_REGISTRY_NAME, false);
                _startupMenuItem.Checked = enabled;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Couldn't change the Windows startup setting.\n{ex.Message}", "GreekFlow");
            }
        }

        /// <summary>If GreekFlow.exe was moved, point the startup entry at where it is now.</summary>
        private static void RefreshStartupPath()
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RUN_REGISTRY_KEY, true);
                if (key?.GetValue(APP_REGISTRY_NAME) is string current && current != StartupCommand)
                    key.SetValue(APP_REGISTRY_NAME, StartupCommand);
            }
            catch { /* leave it as it is */ }
        }

        public void Dispose()
        {
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
            appIcon.Dispose();
            iconOn.Dispose();
            iconOff.Dispose();
        }
    }
}
