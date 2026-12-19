using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;
using GreekFlow.Core;
using GreekFlow.Core.Updates;
using static GreekFlow.Mac.Native;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac.Ui
{
    /// <summary>
    /// What the Windows version's Program.cs and TrayManager do around the keyboard work: the windows (one of each),
    /// the on/off pill and chime, the daily update check, changing mode or language, uninstalling.
    /// </summary>
    internal static class UiController
    {
        private static SettingsWindow? _settings;
        private static WelcomeWindow? _welcome;
        private static InfoDialog? _help, _about;
        private static UpdateDialog? _updateDialog;
        private static StatusOverlay? _overlay;
        private static DispatcherTimer? _updateTimer;
        private static bool _checking, _updating;
        private static DateTimeOffset _lastFailedCheck;

        public static ReleaseInfo? AvailableUpdate { get; private set; }

        public static void Start(bool justUpdated)
        {
            Palette.Refresh();
            _overlay = new StatusOverlay();
            // Posted: a toggle can come from the event tap, which must return at once.
            MacApp.Toggled += on => Dispatcher.UIThread.Post(() =>
            {
                Sounds.PlayToggle(on);
                _overlay.ShowStatus(on);
            });
            MacApp.StateChanged += () => Dispatcher.UIThread.Post(RebuildOpenWindows);
            MacApp.Relaunching += Quit;

            if (!MacApp.Settings.FirstRunDone)
            {
                // The welcome guide, then the settings window, so the user sees where everything is.
                // The guide counts as done only when it is closed, not when the app restarts after
                // the permissions: then it carries on at the step after the permission one.
                ShowWelcome(MacApp.Settings.WelcomeStep);
                _welcome!.Closed += (_, _) =>
                {
                    if (_quitting) return;
                    MacApp.Settings.FirstRunDone = true;
                    MacApp.Settings.WelcomeStep = 0;
                    MacApp.Settings.Save();
                    ShowSettings();
                };
            }
            else if (justUpdated) _overlay.ShowMessage(L.OverlayUpdated(Updater.Current.ToString()), Palette.AccentColor);
            else if (!MacApp.HasPermission) _overlay.ShowMessage(L.OverlayNeedsPermission, Avalonia.Media.Colors.Orange);
            else _overlay.ShowStatus(MacApp.Enabled);

            ScheduleUpdateChecks();
        }

        /// <summary>The app was opened again while running (Finder, Spotlight): say so, as on Windows.</summary>
        public static void Reopened()
        {
            _overlay?.ShowMessage(MacApp.Enabled ? L.OverlayAlreadyRunning : L.OverlayRunningOff, MacApp.Enabled ? Palette.AccentColor : Palette.OffColor);
            ShowSettings();
        }

        // ---- Windows ----

        private static T ShowOne<T>(ref T? window, Func<T> create) where T : AppWindow
        {
            if (window is { } open)
            {
                open.Rebuild();
                ActivateApp();
                open.Activate();
                return open;
            }
            T made = create();
            window = made;
            made.ShowInFront();
            return made;
        }

        public static void ShowSettings()
        {
            SettingsWindow window = ShowOne(ref _settings, () => new SettingsWindow());
            window.Closed += (_, _) => { if (_settings == window) _settings = null; };
        }

        public static void ShowWelcome(int step = 0)
        {
            WelcomeWindow window = ShowOne(ref _welcome, () => new WelcomeWindow(step));
            window.Closed += (_, _) => { if (_welcome == window) _welcome = null; };
        }

        public static void ShowHelp()
        {
            InfoDialog window = ShowOne(ref _help, () => new InfoDialog(HelpContent.Help));
            window.Closed += (_, _) => { if (_help == window) _help = null; };
        }

        public static void ShowAbout()
        {
            InfoDialog window = ShowOne(ref _about, () => new InfoDialog(() => HelpContent.About(CheckForUpdatesNow)));
            window.Closed += (_, _) => { if (_about == window) _about = null; };
        }

        private static void RebuildOpenWindows()
        {
            foreach (AppWindow? window in new AppWindow?[] { _settings, _welcome, _help, _about, _updateDialog })
                window?.Rebuild();
            StatusMenu.Rebuild();
        }

        /// <summary>A setting changed in a window: save it, use it, and show it everywhere.</summary>
        public static void SettingsChanged()
        {
            MacApp.Settings.Save();
            MacApp.ApplySettings();
            Dispatcher.UIThread.Post(RebuildOpenWindows);
        }

        public static void LanguageChanged() => Dispatcher.UIThread.Post(RebuildOpenWindows);

        public static void ChangeMode(Mode mode)
        {
            if (mode == MacApp.Settings.Mode) return;
            MacApp.ChangeMode(mode);
            if (MacApp.LoadProblem is string problem) MessageDialog.Show(L.ErrorLoading(problem));
            _overlay?.ShowMessage(MacApp.Settings.Mode == Mode.KeyboardFix ? L.OverlayModeKeyboardFix : L.OverlayModeGreeklish, Palette.AccentColor);
            Dispatcher.UIThread.Post(RebuildOpenWindows);
        }

        // ---- Lists ----

        public static void OpenExcludedApps()
        {
            try
            {
                UserListFile.EnsureExists(MacApp.ExcludedAppsPath, L.ExcludedAppsHeader);
                Open("-t", MacApp.ExcludedAppsPath);
            }
            catch (Exception ex) { ErrorLog.Write(ex); }
        }

        /// <summary>The menu's "Keep off in Safari": on adds the app to the list, off takes it away.</summary>
        public static void SetKeptOff(string name, string? bundleId, bool off)
        {
            try
            {
                string entry = bundleId ?? name;
                if (off) UserListFile.Append(MacApp.ExcludedAppsPath, entry, L.ExcludedAppsHeader);
                else
                {
                    UserListFile.Remove(MacApp.ExcludedAppsPath, entry);
                    UserListFile.Remove(MacApp.ExcludedAppsPath, name);
                }
                MacApp.ExcludedAppsChanged();
            }
            catch (Exception ex) { ErrorLog.Write(ex); }
        }

        // ---- Updates ----

        /// <summary>
        /// Once a day at 10:00 Athens time, or at the next start or wake-up that day if the Mac was off or asleep then.
        /// The first look is half a minute after start. Offline: nothing is shown.
        /// </summary>
        private static void ScheduleUpdateChecks()
        {
            _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _updateTimer.Tick += (_, _) => CheckOnSchedule();
            _updateTimer.Start();
        }

        private static async void CheckOnSchedule()
        {
            if (_updateTimer == null) return;
            TimeZoneInfo? athens = UpdateSchedule.Athens;
            DateTimeOffset now = DateTimeOffset.UtcNow;
            MacSettings s = MacApp.Settings;
            DateTimeOffset? last = s.LastUpdateCheck == default ? null : new DateTimeOffset(DateTime.SpecifyKind(s.LastUpdateCheck, DateTimeKind.Utc));
            try
            {
                if (athens == null || !s.CheckForUpdates || _checking || _updating) return;
                if (!UpdateSchedule.IsDue(now, last, athens) || now - _lastFailedCheck < TimeSpan.FromHours(1)) return;
                _checking = true;
                ReleaseInfo? update = await Updater.CheckAsync();
                s.LastUpdateCheck = DateTime.UtcNow;
                s.Save();
                last = DateTimeOffset.UtcNow;
                if (update != null) OfferUpdate(update, show: update.Version.ToString() != s.SkippedVersion);
            }
            catch
            {
                _lastFailedCheck = DateTimeOffset.UtcNow;
            }
            finally
            {
                _checking = false;
                // Timers keep counting while the Mac sleeps, so look at least every 15 minutes.
                TimeSpan wait = athens == null ? TimeSpan.FromHours(1) : UpdateSchedule.NextCheck(DateTimeOffset.UtcNow, last, athens) - DateTimeOffset.UtcNow;
                if (wait < TimeSpan.FromMinutes(1)) wait = TimeSpan.FromMinutes(1);
                if (wait > TimeSpan.FromMinutes(15)) wait = TimeSpan.FromMinutes(15);
                _updateTimer.Interval = wait;
            }
        }

        /// <summary>The menu's Check for updates, About's button, or Check now in the settings window.</summary>
        public static async void CheckForUpdatesNow()
        {
            for (int i = 0; _checking && i < 120; i++) await Task.Delay(250);
            if (_checking) return;
            ReleaseInfo? update;
            _checking = true;
            try
            {
                update = await Updater.CheckAsync();
                MacApp.Settings.LastUpdateCheck = DateTime.UtcNow;
                MacApp.Settings.Save();
            }
            catch (Exception ex)
            {
                MessageDialog.Show(L.UpdateCheckFailed(ex.Message));
                return;
            }
            finally
            {
                _checking = false;
            }
            if (update == null) MessageDialog.Show(L.UpdateLatest(Updater.Current.ToString()));
            else OfferUpdate(update, show: true);
        }

        private static void OfferUpdate(ReleaseInfo update, bool show)
        {
            AvailableUpdate = update;
            RebuildOpenWindows();
            if (show) ShowUpdateDialog();
        }

        public static void ShowUpdateDialog()
        {
            if (AvailableUpdate is not { } update || _updating) return;
            if (_updateDialog != null)
            {
                _updateDialog.ShowInFront();
                return;
            }
            UpdateDialog dialog = _updateDialog = new UpdateDialog(update);
            dialog.Closed += (_, _) =>
            {
                _updateDialog = null;
                switch (dialog.Choice)
                {
                    case UpdateChoice.Update:
                        InstallUpdate(dialog.Release);
                        break;
                    case UpdateChoice.Skip:
                        MacApp.Settings.SkippedVersion = update.Version.ToString();
                        MacApp.Settings.Save();
                        AvailableUpdate = null;
                        RebuildOpenWindows();
                        break;
                }
            };
            dialog.ShowInFront();
        }

        private static async void InstallUpdate(ReleaseInfo update)
        {
            if (_updating) return;
            _updating = true;
            _overlay?.ShowMessage(L.OverlayUpdating(update.Version.ToString()), Palette.AccentColor);
            try
            {
                await Updater.InstallAsync(update);
            }
            catch (Exception ex)
            {
                _updating = false;
                MessageDialog.Ask(L.UpdateFailed(ex.Message), yes => { if (yes) Open(update.PageUrl); });
                return;
            }
            Updater.StartNewVersion();
            Quit();
        }

        // ---- Uninstall and quit ----

        public static void Uninstall()
        {
            MessageDialog.Ask(L.UninstallConfirm + "\n\n" + L.UninstallPermissionNote, yes =>
            {
                if (!yes) return;
                try { LoginItem.Set(false); } catch { /* not registered */ }
                try { if (Directory.Exists(MacSettings.Folder)) Directory.Delete(MacSettings.Folder, true); } catch { /* read-only */ }
                MacApp.Settings.Discard();
                if (Updater.AppBundle is string app)
                {
                    // To the Trash, as dragging it there would.
                    IntPtr url = Send(Class("NSURL"), Sel("fileURLWithPath:"), NSString(app));
                    IntPtr manager = Send(Class("NSFileManager"), Sel("defaultManager"));
                    Send(manager, Sel("trashItemAtURL:resultingItemURL:error:"), url, IntPtr.Zero, IntPtr.Zero);
                }
                Quit();
            });
        }

        private static bool _quitting;

        public static void Quit()
        {
            _quitting = true;
            if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
                desktop.Shutdown();
            else Environment.Exit(0);
        }
    }

    /// <summary>A short two-note chime when turning on (rising) or pausing (falling), as on Windows.</summary>
    internal static class Sounds
    {
        private static readonly IntPtr[] _sounds = new IntPtr[2];

        public static void PlayToggle(bool on)
        {
            if (!MacApp.Settings.Sounds) return;
            try
            {
                int i = on ? 1 : 0;
                if (_sounds[i] == IntPtr.Zero)
                {
                    byte[] wav = BuildChime(on ? 600.0 : 900.0, on ? 900.0 : 600.0);
                    IntPtr data;
                    unsafe
                    {
                        fixed (byte* p = wav) data = Send(Class("NSData"), Sel("dataWithBytes:length:"), (IntPtr)p, (IntPtr)wav.Length);
                    }
                    _sounds[i] = Send(Send(Class("NSSound"), Sel("alloc")), Sel("initWithData:"), data);
                }
                Send(_sounds[i], Sel("stop"));
                Send(_sounds[i], Sel("play"));
            }
            catch { /* no sound device */ }
        }

        private static byte[] BuildChime(double freq1, double freq2)
        {
            const int sampleRate = 44100;
            int samples1 = sampleRate * 100 / 1000, samples2 = sampleRate * 120 / 1000, total = samples1 + samples2;
            using MemoryStream ms = new MemoryStream();
            using BinaryWriter writer = new BinaryWriter(ms);
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + total * 2);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(total * 2);
            for (int i = 0; i < total; i++)
            {
                double t = (double)i / sampleRate;
                bool first = i < samples1;
                int local = first ? i : i - samples1, length = first ? samples1 : samples2;
                writer.Write((short)(Math.Sin(2 * Math.PI * (first ? freq1 : freq2) * t) * 14000 * (1.0 - (double)local / length)));
            }
            writer.Flush();
            return ms.ToArray();
        }
    }
}
