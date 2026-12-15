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
    internal class TrayManager : IDisposable
    {
        private readonly ToolStripMenuItem _toggleMenuItem;
        private readonly ToolStripMenuItem _appMenuItem;
        private readonly ToolStripMenuItem _updateMenuItem;
        private readonly ToolStripSeparator _updateSeparator;
        private readonly ToolStripMenuItem _settingsMenuItem, _welcomeMenuItem, _helpMenuItem, _checkUpdatesMenuItem, _aboutMenuItem, _exitMenuItem;
        private WelcomeWindow? _welcomeWindow;
        private Action? _notificationClicked;
        private readonly NotifyIcon notifyIcon;
        private readonly Icon appIcon;
        private readonly Icon iconOn;
        private readonly Icon iconOff;
        private readonly Func<(string Name, string DisplayName)?> _lastApp;
        private readonly ExcludedApps _excludedApps;
        private readonly string _excludedAppsPath;
        private readonly string _keptWordsPath;
        private SettingsWindow? _settingsWindow;

        public event Action? OnToggleRequested; // Ειδοποίηση του προγράμματος όταν ο χρήστης πατάει On/Off

        /// <summary>The user turned GreekFlow off or back on for one app from the menu.</summary>
        public event Action? ExcludedAppsChanged;

        /// <summary>A setting the running program uses changed (Greek question mark, keyboard switch, undo).</summary>
        public event Action? SettingsChanged;

        /// <summary>The user clicked "Update to …": show what's new and the choices.</summary>
        public event Action? UpdateRequested;

        /// <summary>The user clicked Check for updates (menu, About, or Check now in the settings window).</summary>
        public event Action? CheckForUpdatesRequested;

        /// <summary>The user picked the other mode under Settings.</summary>
        public event Action<Mode>? ModeChangeRequested;

        /// <param name="lastApp">The app the user was last in (program name and the name to show), if known.</param>
        public TrayManager(bool initialState, string keptWordsPath, string excludedAppsPath, ExcludedApps excludedApps, Func<(string Name, string DisplayName)?> lastApp)
        {
            _lastApp = lastApp;
            _excludedApps = excludedApps;
            _excludedAppsPath = excludedAppsPath;
            _keptWordsPath = keptWordsPath;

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

            // The main action, in bold.
            _toggleMenuItem = new ToolStripMenuItem("", null, (s, e) => OnToggleRequested?.Invoke());
            _toggleMenuItem.Font = new Font(contextMenu.Font, FontStyle.Bold);

            _appMenuItem = new ToolStripMenuItem("", null, (s, e) => ToggleLastApp());

            // Every setting is in the settings window, so the menu keeps only quick actions: no submenus.
            _settingsMenuItem = new ToolStripMenuItem("", null, (s, e) => ShowSettingsWindow());
            _welcomeMenuItem = new ToolStripMenuItem("", null, (s, e) => ShowWelcome());
            _helpMenuItem = new ToolStripMenuItem("", null, (s, e) => ShowHelp());
            _checkUpdatesMenuItem = new ToolStripMenuItem("", null, (s, e) => CheckForUpdates());
            _aboutMenuItem = new ToolStripMenuItem("", null, (s, e) => ShowAbout());
            _exitMenuItem = new ToolStripMenuItem("", null, (s, e) => Application.Exit());

            // Shown only when a new version is out.
            _updateMenuItem = new ToolStripMenuItem("", null, (s, e) => UpdateRequested?.Invoke()) { Visible = false };
            _updateMenuItem.Font = new Font(contextMenu.Font, FontStyle.Bold);
            _updateSeparator = new ToolStripSeparator { Visible = false };

            contextMenu.Items.Add(_updateMenuItem);
            contextMenu.Items.Add(_updateSeparator);
            contextMenu.Items.Add(_toggleMenuItem);
            contextMenu.Items.Add(_appMenuItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(_settingsMenuItem);
            contextMenu.Items.Add(_welcomeMenuItem);
            contextMenu.Items.Add(_helpMenuItem);
            contextMenu.Items.Add(_checkUpdatesMenuItem);
            contextMenu.Items.Add(_aboutMenuItem);
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add(_exitMenuItem);

            foreach (ToolStripItem item in contextMenu.Items)
                if (item is ToolStripMenuItem) item.Padding = new Padding(4, 5, 4, 5);

            contextMenu.Opening += (s, e) =>
            {
                Theme.Refresh();
                UpdateAppMenuItem();
            };

            // The settings window shows what was just changed from the menu.
            contextMenu.Closed += (s, e) => _settingsWindow?.RefreshValues();

            notifyIcon.ContextMenuStrip = contextMenu;
            notifyIcon.BalloonTipClicked += (s, e) => _notificationClicked?.Invoke();
            notifyIcon.BalloonTipClosed += (s, e) => _notificationClicked = null;
            // A left click (or double click) opens the settings window; a right click, the menu.
            notifyIcon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowSettingsWindow(); };

            RefreshStartupPath();
            ApplyTexts();
            UpdateStatus(initialState);
        }

        /// <summary>The menu's words, in the language in use.</summary>
        private void ApplyTexts()
        {
            _settingsMenuItem.Text = L.MenuSettings;
            _welcomeMenuItem.Text = L.MenuWelcome;
            _helpMenuItem.Text = L.MenuHelp;
            _checkUpdatesMenuItem.Text = L.MenuCheckUpdates;
            _aboutMenuItem.Text = L.MenuAbout;
            _exitMenuItem.Text = L.MenuExit;
            if (AvailableUpdate is Version update) _updateMenuItem.Text = L.UpdateTo(update.ToString());
        }

        /// <summary>The user switched the language: the menu and the tray tip follow at once.</summary>
        internal void LanguageChanged()
        {
            ApplyTexts();
            UpdateStatus(IsOn); // also tells an open settings window, which rebuilds itself in the new language
        }

        public Icon AppIcon => appIcon;

        /// <summary>Adds "Update to 1.2.0" to the top of the menu, or takes it away (null).</summary>
        public void ShowUpdate(Version? version)
        {
            AvailableUpdate = version;
            if (version != null) _updateMenuItem.Text = L.UpdateTo(version.ToString());
            _updateMenuItem.Visible = _updateSeparator.Visible = version != null;
            _settingsWindow?.RefreshValues();
        }

        /// <summary>A Windows notification from the tray icon; clicking it runs <paramref name="onClick"/>.</summary>
        public void ShowNotification(string title, string text, Action? onClick)
        {
            _notificationClicked = onClick;
            notifyIcon.ShowBalloonTip(10_000, title, text, ToolTipIcon.None);
        }

        /// <summary>
        /// The welcome guide, from the menu or the settings window (the first start shows it from Program, before
        /// anything is loaded). Each choice applies at once.
        /// </summary>
        public void ShowWelcome()
        {
            if (_welcomeWindow is { IsDisposed: false } open)
            {
                open.Activate();
                return;
            }
            _welcomeWindow = new WelcomeWindow(appIcon, RequestMode, RaiseSettingsChanged, () => UpdateStatus(IsOn), IsStartupEnabled, SetStartup);
            _welcomeWindow.LanguageChanged += LanguageChanged;
            _welcomeWindow.FormClosed += (s, e) =>
            {
                _welcomeWindow = null;
                _settingsWindow?.RefreshValues();
            };
            _welcomeWindow.Show();
            _welcomeWindow.Activate();
        }

        /// <summary>Opens the settings window, or brings it forward if it's already open.</summary>
        /// <param name="at">Where to put it (when it reopens in new colors); centered otherwise.</param>
        /// <param name="activate">False to open it behind the window in use (rebuilt after a change made there).</param>
        public void ShowSettingsWindow(Point? at = null, bool activate = true)
        {
            if (_settingsWindow is { IsDisposed: false } open)
            {
                if (open.WindowState == FormWindowState.Minimized) open.WindowState = FormWindowState.Normal;
                open.Activate();
                return;
            }
            _settingsWindow = new SettingsWindow(this) { OpenQuietly = !activate };
            if (at is Point location)
            {
                _settingsWindow.StartPosition = FormStartPosition.Manual;
                _settingsWindow.Location = location;
            }
            SettingsWindow opened = _settingsWindow;
            _settingsWindow.FormClosed += (s, e) => { if (_settingsWindow == opened) _settingsWindow = null; };
            _settingsWindow.Show();
            if (activate) _settingsWindow.Activate();
        }

        // What the settings window does: the same as the menu items.
        internal bool IsOn { get; private set; }
        internal Version? AvailableUpdate { get; private set; }
        internal void RequestToggle() => OnToggleRequested?.Invoke();
        internal void RequestMode(Mode mode) => ModeChangeRequested?.Invoke(mode);
        internal void ShowUpdateDialog() => UpdateRequested?.Invoke();
        internal void CheckForUpdates() => CheckForUpdatesRequested?.Invoke();
        internal void RaiseSettingsChanged() => SettingsChanged?.Invoke();
        internal void OpenKeptWords() => OpenUserList(_keptWordsPath, L.KeptWordsHeader);
        internal void OpenExcludedApps() => OpenUserList(_excludedAppsPath, L.ExcludedAppsHeader);
        internal void ShowHelp() => InfoDialog.Show(HelpContent.Help(Settings.Mode), appIcon);
        internal void ShowAbout() => InfoDialog.Show(HelpContent.About(CheckForUpdates), appIcon);

        /// <summary>
        /// Uninstall, after asking: No is the default, so Enter or a stray click can't remove anything. Then everything
        /// is deleted and the app closes; the exe goes once it has closed.
        /// </summary>
        internal void Uninstall(IWin32Window owner)
        {
            if (MessageBox.Show(owner, L.UninstallConfirm, "GreekReFlow", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            Uninstaller.RemoveData();
            MessageBox.Show(owner, L.UninstallDone, "GreekReFlow", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Uninstaller.RemoveExeAfterExit();
            notifyIcon.Visible = false;
            Application.Exit();
        }

        /// <summary>"Keep off in Visual Studio Code": one click to stop GreekFlow in the app the user was just typing in.</summary>
        private void UpdateAppMenuItem()
        {
            (string Name, string DisplayName)? app = _lastApp();
            _appMenuItem.Visible = app != null;
            if (app == null) return;

            _appMenuItem.Text = L.KeepOffIn(app.Value.DisplayName);
            _appMenuItem.Checked = _excludedApps.Contains(app.Value.Name);
        }

        private void ToggleLastApp()
        {
            string? app = _lastApp()?.Name;
            if (app == null) return;
            try
            {
                if (_excludedApps.Contains(app)) UserListFile.Remove(_excludedAppsPath, app);
                else UserListFile.Append(_excludedAppsPath, app, L.ExcludedAppsHeader);
                ExcludedAppsChanged?.Invoke();
            }
            catch (Exception ex)
            {
                MessageBox.Show(L.ErrorAppList(ex.Message), "GreekReFlow");
            }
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
                MessageBox.Show(L.ErrorOpenFile(path, ex.Message), "GreekReFlow");
            }
        }

        public void UpdateStatus(bool isEnabled)
        {
            notifyIcon.Icon = isEnabled ? iconOn : iconOff;
            // NotifyIcon throws past 127 characters; keep it short.
            string text = L.TrayTip(isEnabled, Settings.Mode == Mode.KeyboardFix, Hotkey.IsSet ? Hotkey.ToText(Hotkey.Current) : null);
            notifyIcon.Text = text.Length <= 127 ? text : text[..127];
            _toggleMenuItem.Text = isEnabled ? L.TurnOff : L.TurnOn;
            _toggleMenuItem.ShortcutKeyDisplayString = Hotkey.IsSet ? Hotkey.ToText(Hotkey.Current) : "";
            IsOn = isEnabled;
            _settingsWindow?.RefreshValues();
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

        private const string RUN_REGISTRY_KEY = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string APP_REGISTRY_NAME = "GreekReFlow";

        /// <summary>Passed when Windows starts GreekFlow at sign-in, so it can start quietly.</summary>
        public const string StartupArgument = "--startup";

        private static string StartupCommand => $"\"{Environment.ProcessPath ?? Application.ExecutablePath}\" {StartupArgument}";

        internal static bool IsStartupEnabled()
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
            }
            catch (Exception ex)
            {
                MessageBox.Show(L.ErrorStartup(ex.Message), "GreekReFlow");
            }
        }

        /// <summary>If GreekReFlow.exe was moved, point the startup entry at where it is now.</summary>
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
            _settingsWindow?.Dispose();
            _welcomeWindow?.Dispose();
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
            appIcon.Dispose();
            iconOn.Dispose();
            iconOff.Dispose();
        }
    }
}
