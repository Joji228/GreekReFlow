using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac.Ui
{
    /// <summary>The colors of the windows and the on/off pill: the Windows version's, light or dark.</summary>
    internal static class Palette
    {
        public static bool IsDark { get; private set; }

        /// <summary>Reads the appearance setting (or macOS's own) and tells Avalonia's controls to match.</summary>
        public static void Refresh()
        {
            Application? app = Application.Current;
            if (app == null) return;
            app.RequestedThemeVariant = MacApp.Settings.Appearance switch
            {
                Appearance.Light => ThemeVariant.Light,
                Appearance.Dark => ThemeVariant.Dark,
                _ => ThemeVariant.Default,
            };
            IsDark = app.ActualThemeVariant == ThemeVariant.Dark;
        }

        private static IBrush Pick(uint light, uint dark) => new SolidColorBrush(Color.FromUInt32(IsDark ? dark : light));

        public static IBrush Background => Pick(0xFFF9F9F9, 0xFF2C2C2C);
        public static IBrush Surface => Pick(0xFFFFFFFF, 0xFF202020);
        public static IBrush Text => Pick(0xFF1A1A1A, 0xFFF2F2F2);
        public static IBrush MutedText => Pick(0xFF606060, 0xFFA0A0A0);
        public static IBrush Hover => Pick(0xFFEAEAEA, 0xFF3D3D3D);
        public static IBrush Border => Pick(0xFFDEDEDE, 0xFF464646);
        public static IBrush KeyCap => Pick(0xFFEEEEEE, 0xFF3A3A3A);
        public static readonly Color AccentColor = Color.FromRgb(0, 152, 230);
        public static IBrush Accent => new SolidColorBrush(AccentColor);
        public static Color OffColor => IsDark ? Color.FromRgb(120, 120, 120) : Color.FromRgb(150, 150, 150);
        public static IBrush Off => new SolidColorBrush(OffColor);
    }
}
