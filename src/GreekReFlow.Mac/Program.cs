using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using GreekFlow.Mac.Ui;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception ex) ErrorLog.Write(ex); };
            AppBuilder.Configure<GreekReFlowApp>()
                .UsePlatformDetect()
                // A menu bar app: no Dock icon (as LSUIElement in Info.plist, also when run outside the bundle).
                .With(new MacOSPlatformOptions { ShowInDock = false })
                .StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
        }
    }

    internal sealed class GreekReFlowApp : Application
    {
        public override void Initialize()
        {
            Name = "GreekReFlow";
            Styles.Add(new FluentTheme());
        }

        public override void OnFrameworkInitializationCompleted()
        {
            base.OnFrameworkInitializationCompleted();
            string[] args = (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Args ?? Array.Empty<string>();
            L.English = MacApp.Settings.English;
            Palette.Refresh();
            if (!MacApp.Start())
            {
                // Without its dictionaries GreekReFlow can't work: say why, then quit.
                MessageDialog.Ask(L.ErrorLoading(MacApp.LoadProblem ?? ""), _ => UiController.Quit());
                return;
            }
            StatusMenu.Create();
            UiController.Start(justUpdated: args.Contains(Updater.UpdatedArgument));

            // Opened again while running (Finder, Spotlight, Launchpad): say it's already running.
            if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
                activatable.Activated += (_, e) => { if (e.Kind == ActivationKind.Reopen) UiController.Reopened(); };
        }
    }
}
