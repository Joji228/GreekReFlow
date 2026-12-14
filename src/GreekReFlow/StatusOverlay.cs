using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)
// Αυτό το πρόγραμμα γράφτηκε από τον Ευστάθιο Τσασάκο στις 12-12-2026

namespace GreekFlow
{
    /// <summary>
    /// A pill near the top of the screen: the logo, "GreekReFlow" and an ON or OFF badge, or a short message.
    /// Drawn with smooth edges and a soft shadow (a per-pixel-alpha window); it never takes the focus, fades in
    /// and out, and disappears when clicked. Its picture exists only while it shows.
    /// </summary>
    public class StatusOverlay : Form
    {
        private const byte MaxAlpha = 250;
        private const int HoldMs = 1500;
        private const int TickMs = 15;
        private const float Size125 = 1.25f; // 25% bigger than the 1.2.1 pill

        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = TickMs };

        private string _title = "GreekReFlow";
        private string _state = "on";
        private Color _color = Theme.Accent;
        private bool _badge; // ON / OFF in a colored badge, rather than a message
        private int _holdTicksLeft;
        private bool _fadingIn;
        private int _alpha;

        public StatusOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;

            _timer.Tick += (s, e) => Step();
            MouseDown += (s, e) => HideNow();
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // WS_EX_LAYERED (drawn with UpdateLayeredWindow) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW (never in Alt+Tab)
                cp.ExStyle |= 0x00080000 | 0x08000000 | 0x00000080;
                return cp;
            }
        }

        public void ShowStatus(bool isEnabled) => Display("GreekReFlow", isEnabled ? L.OverlayOn : L.OverlayOff, isEnabled ? Theme.Accent : Theme.Off, badge: true);

        /// <summary>Shows "GreekReFlow" and a short message for a moment, e.g. "updated to 1.2.2".</summary>
        public void ShowMessage(string title, string state, Color color) => Display(title, state, color, badge: false);

        private void Display(string title, string state, Color color, bool badge)
        {
            Theme.Refresh();
            _title = title;
            _state = state;
            _color = color;
            _badge = badge;

            _holdTicksLeft = HoldMs / TickMs;
            _fadingIn = true;
            if (!Visible) _alpha = 0;
            Render();
            if (!Visible) Show();
            _timer.Start();
        }

        /// <summary>Draws the pill, sizes it around its text and puts it near the top of the screen being typed on.</summary>
        private void Render()
        {
            Screen screen = Screen.FromHandle(GetForegroundWindow());
            float scale = DeviceDpi / 96f * Size125;
            int S(float v) => (int)Math.Round(v * scale);

            float px = 96f / 72f * scale; // the bitmap is 96 dpi: font sizes in pixels, scaled like the rest
            using Font titleFont = new Font("Segoe UI Semibold", 10f * px, GraphicsUnit.Pixel);
            using Font stateFont = new Font("Segoe UI", 10f * px, GraphicsUnit.Pixel);
            using Font badgeFont = new Font("Segoe UI", 7.5f * px, FontStyle.Bold, GraphicsUnit.Pixel);
            Font font = _badge ? badgeFont : stateFont;

            using Bitmap measure = new Bitmap(1, 1);
            using Graphics m = Graphics.FromImage(measure);
            SizeF titleSize = m.MeasureString(_title, titleFont, PointF.Empty, StringFormat.GenericTypographic);
            SizeF stateSize = m.MeasureString(_state, font, PointF.Empty, StringFormat.GenericTypographic);

            int height = S(40), pad = S(12), logo = S(24), gap = S(9), badgePad = S(8), shadow = S(10);
            int stateWidth = (int)Math.Ceiling(stateSize.Width) + (_badge ? badgePad * 2 : 0);
            int width = pad + logo + gap + (int)Math.Ceiling(titleSize.Width) + gap + stateWidth + S(16);

            using Bitmap picture = new Bitmap(width + shadow * 2, height + shadow * 2, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(picture))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                // A soft shadow, a little lower than the pill.
                for (int i = shadow; i > 0; i--)
                {
                    float t = 1f - i / (float)shadow;
                    using GraphicsPath ring = Theme.RoundedRectangle(new RectangleF(shadow - i, shadow - i + S(2), width + i * 2, height + i * 2), (height + i * 2) / 2f);
                    using SolidBrush dim = new SolidBrush(Color.FromArgb((int)((Theme.IsDark ? 16 : 9) * t * t) + 1, 0, 0, 0));
                    g.FillPath(dim, ring);
                }

                RectangleF pill = new RectangleF(shadow, shadow, width - 1, height - 1);
                using (GraphicsPath shape = Theme.RoundedRectangle(pill, height / 2f))
                using (SolidBrush fill = new SolidBrush(Theme.IsDark ? Color.FromArgb(44, 44, 44) : Color.White))
                using (Pen edge = new Pen(Theme.Border))
                {
                    g.FillPath(fill, shape);
                    g.DrawPath(edge, shape);
                }

                float x = shadow + pad, middle = shadow + height / 2f;
                using (Bitmap icon = LoadLogo(logo)) g.DrawImage(icon, x, middle - logo / 2f, logo, logo);
                x += logo + gap;

                using (SolidBrush text = new SolidBrush(Theme.Text))
                    g.DrawString(_title, titleFont, text, x, middle - titleSize.Height / 2f, StringFormat.GenericTypographic);
                x += (float)Math.Ceiling(titleSize.Width) + gap;

                if (_badge)
                {
                    // ON in the accent blue, OFF in gray: a small rounded badge with white letters.
                    float badgeHeight = S(20);
                    RectangleF badge = new RectangleF(x, middle - badgeHeight / 2f, stateWidth, badgeHeight);
                    using GraphicsPath badgeShape = Theme.RoundedRectangle(badge, badgeHeight / 2f);
                    using SolidBrush badgeFill = new SolidBrush(_color);
                    g.FillPath(badgeFill, badgeShape);
                    using SolidBrush white = new SolidBrush(Color.White);
                    g.DrawString(_state, font, white, x + badgePad, middle - stateSize.Height / 2f, StringFormat.GenericTypographic);
                }
                else
                {
                    using SolidBrush muted = new SolidBrush(Theme.MutedText);
                    g.DrawString(_state, font, muted, x, middle - stateSize.Height / 2f, StringFormat.GenericTypographic);
                }
            }

            Rectangle area = screen.WorkingArea;
            Point at = new Point(area.Left + (area.Width - picture.Width) / 2, area.Top + S(28) - shadow);
            Bounds = new Rectangle(at, picture.Size);
            SetPicture(picture, at);
        }

        private static Bitmap LoadLogo(int size)
        {
            using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("GreekFlow.app.ico");
            if (stream == null) return new Bitmap(size, size);
            using Icon icon = new Icon(stream, size, size);
            return icon.ToBitmap();
        }

        private void Step()
        {
            if (_fadingIn)
            {
                _alpha = Math.Min(MaxAlpha, _alpha + 40);
                if (_alpha >= MaxAlpha) _fadingIn = false;
            }
            else if (_holdTicksLeft > 0)
            {
                _holdTicksLeft--;
                return;
            }
            else if (_alpha > 15)
            {
                _alpha -= 15;
            }
            else
            {
                HideNow();
                return;
            }
            SetAlpha((byte)_alpha);
        }

        private void HideNow()
        {
            _timer.Stop();
            _alpha = 0;
            Hide();
        }

        /// <summary>Gives the window its picture (with its own transparency) and position.</summary>
        private void SetPicture(Bitmap picture, Point at)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memoryDc = CreateCompatibleDC(screenDc);
            IntPtr bitmap = picture.GetHbitmap(Color.FromArgb(0));
            IntPtr previous = SelectObject(memoryDc, bitmap);
            try
            {
                POINT position = new POINT { X = at.X, Y = at.Y }, source = default;
                SIZE size = new SIZE { Width = picture.Width, Height = picture.Height };
                BLENDFUNCTION blend = Blend((byte)_alpha);
                UpdateLayeredWindow(Handle, screenDc, ref position, ref size, memoryDc, ref source, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                SelectObject(memoryDc, previous);
                DeleteObject(bitmap);
                DeleteDC(memoryDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        /// <summary>Fades the picture already given, without drawing it again.</summary>
        private void SetAlpha(byte alpha)
        {
            BLENDFUNCTION blend = Blend(alpha);
            UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref blend, ULW_ALPHA);
        }

        private static BLENDFUNCTION Blend(byte alpha) => new BLENDFUNCTION { BlendOp = 0 /* AC_SRC_OVER */, SourceConstantAlpha = alpha, AlphaFormat = 1 /* AC_SRC_ALPHA */ };

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }

        private const int ULW_ALPHA = 2;

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int Width, Height; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hDC);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc,
            ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll")]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, IntPtr psize, IntPtr hdcSrc,
            IntPtr pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    }
}
