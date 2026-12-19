using System.Runtime.InteropServices;
using GreekFlow.Mac.Ui;
using static GreekFlow.Mac.Native;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac
{
    /// <summary>
    /// The α in the menu bar (the Windows version's tray icon) and its quick menu, as on Windows: Update to …,
    /// Turn on / Pause, Keep off in the app you were in, Settings, Welcome guide, How to use, Check for updates, About,
    /// Quit. Every setting is in the settings window. Built with AppKit through the Objective-C runtime.
    /// </summary>
    internal static unsafe class StatusMenu
    {
        private enum Item { Update = 1, Toggle, KeepOff, Settings, Welcome, Help, CheckUpdates, About, Quit, Permission, AddGreekKeyboard }

        private static IntPtr _statusItem;
        private static IntPtr _target;
        private static IntPtr _keepOffItem;
        private static (string Name, string? BundleId)? _lastApp; // the app the user was in when the menu opened

        public static void Create()
        {
            // A small Objective-C class: onMenu: for every item, menuWillOpen: to name the app for "Keep off in…".
            IntPtr cls = objc_allocateClassPair(Class("NSObject"), "GreekReFlowMenuTarget", 0);
            delegate* unmanaged<IntPtr, IntPtr, IntPtr, void> onMenu = &OnMenu;
            delegate* unmanaged<IntPtr, IntPtr, IntPtr, void> willOpen = &OnMenuWillOpen;
            class_addMethod(cls, Sel("onMenu:"), (IntPtr)onMenu, "v@:@");
            class_addMethod(cls, Sel("menuWillOpen:"), (IntPtr)willOpen, "v@:@");
            objc_registerClassPair(cls);
            _target = Send(Send(cls, Sel("alloc")), Sel("init"));

            IntPtr statusBar = Send(Class("NSStatusBar"), Sel("systemStatusBar"));
            _statusItem = Send(statusBar, Sel("statusItemWithLength:"), -1.0); // NSVariableStatusItemLength
            Send(_statusItem, Sel("retain"));
            MacApp.StateChanged += Rebuild;
            Rebuild();
        }

        public static void Rebuild()
        {
            if (_statusItem == IntPtr.Zero) return;
            IntPtr button = Send(_statusItem, Sel("button"));
            Send(button, Sel("setTitle:"), NSString("α"));
            // Dimmed while paused or waiting for permission, as the Windows icon greys out.
            SendBool(button, Sel("setAppearsDisabled:"), (byte)(MacApp.Enabled && MacApp.HasPermission ? 0 : 1));
            Send(button, Sel("setToolTip:"), NSString(Tip()));

            IntPtr menu = Send(Send(Class("NSMenu"), Sel("alloc")), Sel("init"));
            Send(menu, Sel("setDelegate:"), _target);
            if (UiController.AvailableUpdate is { } update)
            {
                Add(menu, L.UpdateTo(update.Version.ToString()), Item.Update, bold: true);
                Separator(menu);
            }
            if (!MacApp.HasPermission) Add(menu, MacApp.NeedsInputMonitoring ? L.NeedsInputMonitoring : L.NeedsPermission, Item.Permission);
            else if (MacApp.Settings.Mode == Mode.KeyboardFix && !MacApp.HasGreekKeyboard) Add(menu, L.NoGreekKeyboard, Item.AddGreekKeyboard);
            Add(menu, MacApp.Enabled ? L.TurnOff : L.TurnOn, Item.Toggle, bold: true);
            _keepOffItem = Add(menu, "", Item.KeepOff);
            UpdateKeepOff();
            Separator(menu);
            Add(menu, L.MenuSettings, Item.Settings, key: ",");
            Add(menu, L.MenuWelcome, Item.Welcome);
            Add(menu, L.MenuHelp, Item.Help);
            Add(menu, L.MenuCheckUpdates, Item.CheckUpdates);
            Add(menu, L.MenuAbout, Item.About);
            Separator(menu);
            Add(menu, L.MenuExit, Item.Quit, key: "q");

            Send(_statusItem, Sel("setMenu:"), menu);
            Send(menu, Sel("release"));
        }

        private static string Tip()
        {
            string mode = MacApp.Settings.Mode == Mode.KeyboardFix ? (L.English ? "keyboard fix" : "διόρθωση πληκτρολογίου") : "Greeklish";
            string state = MacApp.Enabled ? (L.English ? $"GreekReFlow is on ({mode})" : $"GreekReFlow: ενεργό ({mode})")
                : (L.English ? $"GreekReFlow is paused ({mode})" : $"GreekReFlow: σε παύση ({mode})");
            return Hotkey.CurrentText is string hotkey ? $"{state}\n{hotkey}" : state;
        }

        /// <summary>"Keep off in Safari", ticked if it already is; hidden until there is an app to name.</summary>
        private static void UpdateKeepOff()
        {
            if (_keepOffItem == IntPtr.Zero) return;
            if (_lastApp is not var (name, bundleId))
            {
                SendBool(_keepOffItem, Sel("setHidden:"), 1);
                return;
            }
            SendBool(_keepOffItem, Sel("setHidden:"), 0);
            Send(_keepOffItem, Sel("setTitle:"), NSString(L.KeepOffIn(name)));
            bool off = MacApp.ExcludedApps.Contains(name) || (bundleId != null && MacApp.ExcludedApps.Contains(bundleId));
            Send(_keepOffItem, Sel("setState:"), (IntPtr)(off ? 1 : 0));
        }

        private static IntPtr Add(IntPtr menu, string title, Item item, bool bold = false, string key = "")
        {
            IntPtr menuItem = Send(Send(Class("NSMenuItem"), Sel("alloc")), Sel("initWithTitle:action:keyEquivalent:"),
                NSString(title), Sel("onMenu:"), NSString(key));
            Send(menuItem, Sel("setTarget:"), _target);
            Send(menuItem, Sel("setTag:"), (IntPtr)item);
            if (bold)
            {
                IntPtr font = Send(Class("NSFont"), Sel("boldSystemFontOfSize:"), 14.0);
                IntPtr attributes = Send(Class("NSDictionary"), Sel("dictionaryWithObject:forKey:"), font, Global(AppKit, "NSFontAttributeName"));
                IntPtr text = Send(Send(Class("NSAttributedString"), Sel("alloc")), Sel("initWithString:attributes:"), NSString(title), attributes);
                Send(menuItem, Sel("setAttributedTitle:"), text);
                Send(text, Sel("release"));
            }
            Send(menu, Sel("addItem:"), menuItem);
            Send(menuItem, Sel("release"));
            return menuItem;
        }

        private static void Separator(IntPtr menu) => Send(menu, Sel("addItem:"), Send(Class("NSMenuItem"), Sel("separatorItem")));

        [UnmanagedCallersOnly]
        private static void OnMenuWillOpen(IntPtr self, IntPtr selector, IntPtr menu)
        {
            try
            {
                // Clicking the α doesn't bring GreekReFlow forward, so the app in front is still the user's.
                if (MacApp.FrontApp() is { } app) _lastApp = app;
                UpdateKeepOff();
            }
            catch (Exception ex) { ErrorLog.Write(ex); }
        }

        [UnmanagedCallersOnly]
        private static void OnMenu(IntPtr self, IntPtr selector, IntPtr sender)
        {
            try
            {
                Handle((Item)SendNint(sender, Sel("tag")));
            }
            catch (Exception ex)
            {
                ErrorLog.Write(ex);
            }
        }

        private static void Handle(Item item)
        {
            switch (item)
            {
                case Item.Update: UiController.ShowUpdateDialog(); break;
                case Item.Toggle: MacApp.Toggle(); break;
                case Item.KeepOff:
                    if (_lastApp is var (name, bundleId))
                    {
                        bool off = MacApp.ExcludedApps.Contains(name) || (bundleId != null && MacApp.ExcludedApps.Contains(bundleId));
                        UiController.SetKeptOff(name, bundleId, !off);
                    }
                    break;
                case Item.Settings: UiController.ShowSettings(); break;
                case Item.Welcome: UiController.ShowWelcome(); break;
                case Item.Help: UiController.ShowHelp(); break;
                case Item.CheckUpdates: UiController.CheckForUpdatesNow(); break;
                case Item.About: UiController.ShowAbout(); break;
                case Item.Permission: MacApp.AskForPermission(); break;
                case Item.AddGreekKeyboard: Open("x-apple.systempreferences:com.apple.Keyboard-Settings.extension"); break;
                case Item.Quit: UiController.Quit(); break;
            }
        }
    }

    /// <summary>Open at login, through SMAppService (macOS 13 and later).</summary>
    internal static class LoginItem
    {
        private static IntPtr Service()
        {
            NativeLibrary.TryLoad("/System/Library/Frameworks/ServiceManagement.framework/ServiceManagement", out _);
            IntPtr cls = Class("SMAppService");
            return cls == IntPtr.Zero ? IntPtr.Zero : Send(cls, Sel("mainAppService"));
        }

        public static bool IsEnabled
        {
            get
            {
                IntPtr service = Service();
                return service != IntPtr.Zero && SendNint(service, Sel("status")) == 1; // SMAppServiceStatusEnabled
            }
        }

        public static void Set(bool on)
        {
            IntPtr service = Service();
            if (service == IntPtr.Zero) return;
            Send(service, Sel(on ? "registerAndReturnError:" : "unregisterAndReturnError:"), IntPtr.Zero);
        }
    }
}
