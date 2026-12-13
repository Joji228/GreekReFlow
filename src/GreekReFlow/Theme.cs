using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow
{
    /// <summary>
    /// Light or dark colors, shared by the menu, the status pill and the dialogs: as picked in the settings window
    /// (light by default), or following the Windows light/dark app setting.
    /// </summary>
    internal static class Theme
    {
        public static bool IsDark { get; private set; } = ReadIsDark();

        /// <summary>Re-reads the setting; call before showing something.</summary>
        public static void Refresh() => IsDark = ReadIsDark();

        private static bool ReadIsDark() => Settings.Appearance switch
        {
            Appearance.Dark => true,
            Appearance.LikeWindows => WindowsIsDark(),
            _ => false,
        };

        public static Color Background => IsDark ? Color.FromArgb(44, 44, 44) : Color.FromArgb(249, 249, 249);
        public static Color Surface => IsDark ? Color.FromArgb(32, 32, 32) : Color.White;
        public static Color Text => IsDark ? Color.FromArgb(242, 242, 242) : Color.FromArgb(26, 26, 26);
        public static Color MutedText => IsDark ? Color.FromArgb(160, 160, 160) : Color.FromArgb(96, 96, 96);
        public static Color Hover => IsDark ? Color.FromArgb(61, 61, 61) : Color.FromArgb(234, 234, 234);
        public static Color Border => IsDark ? Color.FromArgb(70, 70, 70) : Color.FromArgb(222, 222, 222);
        public static Color KeyCap => IsDark ? Color.FromArgb(58, 58, 58) : Color.FromArgb(238, 238, 238);

        /// <summary>The blue of the GreekFlow logo: "on".</summary>
        public static readonly Color Accent = Color.FromArgb(0, 152, 230);
        public static Color Off => IsDark ? Color.FromArgb(120, 120, 120) : Color.FromArgb(150, 150, 150);

        private static bool WindowsIsDark()
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Dark title bar to match a dark window (Windows 10 2004+ and 11; ignored elsewhere).</summary>
        public static void ApplyTitleBar(Form form)
        {
            try
            {
                int dark = IsDark ? 1 : 0;
                DwmSetWindowAttribute(form.Handle, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref dark, sizeof(int));
            }
            catch { /* older Windows */ }
        }

        public static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }

    /// <summary>A flat, Windows 11-style tray menu in the current light or dark theme.</summary>
    internal sealed class MenuRenderer : ToolStripProfessionalRenderer
    {
        public MenuRenderer() : base(new MenuColors()) => RoundedEdges = false;

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF bounds = new RectangleF(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            using GraphicsPath path = Theme.RoundedRectangle(bounds, 4);
            using SolidBrush brush = new SolidBrush(Theme.Hover);
            e.Graphics.FillPath(brush, path);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled ? Theme.MutedText
                : e.Text == (e.Item as ToolStripMenuItem)?.ShortcutKeyDisplayString ? Theme.MutedText
                : Theme.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            // A plain check mark instead of the default boxed one.
            Rectangle r = e.ImageRectangle;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using Pen pen = new Pen(Theme.Text, Math.Max(1.5f, r.Height / 9f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            e.Graphics.DrawLines(pen, new[]
            {
                new PointF(r.Left + r.Width * 0.22f, r.Top + r.Height * 0.52f),
                new PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.72f),
                new PointF(r.Left + r.Width * 0.78f, r.Top + r.Height * 0.30f),
            });
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using Pen pen = new Pen(Theme.Border);
            e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
        }

        private sealed class MenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Theme.Background;
            public override Color ImageMarginGradientBegin => Theme.Background;
            public override Color ImageMarginGradientMiddle => Theme.Background;
            public override Color ImageMarginGradientEnd => Theme.Background;
            public override Color MenuBorder => Theme.Border;
            public override Color MenuItemBorder => Color.Transparent;
            public override Color MenuItemSelected => Theme.Hover;
            public override Color SeparatorDark => Theme.Border;
            public override Color SeparatorLight => Theme.Background;
            public override Color CheckBackground => Theme.Background;
            public override Color CheckSelectedBackground => Theme.Hover;
            public override Color CheckPressedBackground => Theme.Hover;
        }
    }
}
