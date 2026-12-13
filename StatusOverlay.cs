using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// GreekFlow - Real-time Greeklish-to-Greek typing assistant
// Copyright (C) 2026 Efstathios Tsasakos
// Licensed under the GNU General Public License v3.0 (GPLv3)
// Αυτό το πρόγραμμα γράφτηκε από τον Ευστάθιο Τσασάκο στις 12-12-2026

namespace GreekFlow
{
    /// <summary>
    /// A small pill at the bottom of the screen, like the Windows volume indicator: "● GreekReFlow on".
    /// It never takes the focus, fades in and out, and disappears when clicked.
    /// </summary>
    public class StatusOverlay : Form
    {
        private const double MaxOpacity = 0.96;
        private const int HoldMs = 1400;
        private const int TickMs = 15;

        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = TickMs };
        private readonly Font _titleFont = new Font("Segoe UI Semibold", 10f);
        private readonly Font _stateFont = new Font("Segoe UI", 10f);

        private string _title = "GreekReFlow";
        private string _state = "on";
        private Color _dot = Theme.Accent;
        private int _holdTicksLeft;
        private bool _fadingIn;

        public StatusOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            Opacity = 0;

            _timer.Tick += (s, e) => Step();
            MouseDown += (s, e) => { _timer.Stop(); Hide(); };
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW (never in Alt+Tab)
                cp.ClassStyle |= 0x00020000;          // CS_DROPSHADOW
                return cp;
            }
        }

        public void ShowStatus(bool isEnabled) =>
            ShowMessage("GreekReFlow", isEnabled ? "on" : "off", isEnabled ? Theme.Accent : Theme.Off);

        /// <summary>Shows "● title state" for a moment, e.g. "● GreekReFlow on".</summary>
        public void ShowMessage(string title, string state, Color dot)
        {
            Theme.Refresh();
            _title = title;
            _state = state;
            _dot = dot;

            LayOut();
            _holdTicksLeft = HoldMs / TickMs;
            _fadingIn = true;
            if (!Visible) { Opacity = 0; Show(); }
            Invalidate();
            _timer.Start();
        }

        /// <summary>Sizes the pill around its text and centers it above the taskbar of the screen being typed on.</summary>
        private void LayOut()
        {
            float scale = DeviceDpi / 96f;
            int pad = (int)(18 * scale), dot = (int)(8 * scale), gap = (int)(10 * scale), space = (int)(5 * scale);
            Size title = TextRenderer.MeasureText(_title, _titleFont, Size.Empty, TextFormatFlags.NoPadding);
            Size state = TextRenderer.MeasureText(_state, _stateFont, Size.Empty, TextFormatFlags.NoPadding);
            int height = (int)(40 * scale);
            int width = pad + dot + gap + title.Width + space + state.Width + pad;

            Screen screen = Screen.FromHandle(GetForegroundWindow());
            Rectangle area = screen.WorkingArea;
            Bounds = new Rectangle(area.Left + (area.Width - width) / 2, area.Bottom - height - (int)(56 * scale), width, height);

            using GraphicsPath shape = Theme.RoundedRectangle(new RectangleF(0, 0, width, height), height / 2f);
            Region?.Dispose();
            Region = new Region(shape);
        }

        private void Step()
        {
            if (_fadingIn)
            {
                Opacity = Math.Min(MaxOpacity, Opacity + 0.16);
                if (Opacity >= MaxOpacity) _fadingIn = false;
            }
            else if (_holdTicksLeft > 0)
            {
                _holdTicksLeft--;
            }
            else if (Opacity > 0.06)
            {
                Opacity -= 0.06;
            }
            else
            {
                _timer.Stop();
                Hide();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            float scale = DeviceDpi / 96f;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // The window shape is a hard-edged region; a 1px border drawn just inside it softens the curve.
            g.Clear(Theme.Border);
            using (GraphicsPath inner = Theme.RoundedRectangle(new RectangleF(1, 1, Width - 2, Height - 2), (Height - 2) / 2f))
            using (SolidBrush fill = new SolidBrush(Theme.Background))
                g.FillPath(fill, inner);

            int pad = (int)(18 * scale), dot = (int)(8 * scale), gap = (int)(10 * scale), space = (int)(5 * scale);
            using (SolidBrush dotBrush = new SolidBrush(_dot))
                g.FillEllipse(dotBrush, pad, (Height - dot) / 2f, dot, dot);

            int x = pad + dot + gap;
            Rectangle line = new Rectangle(x, 0, Width - x, Height);
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, _title, _titleFont, line, Theme.Text, flags);
            line.X += TextRenderer.MeasureText(_title, _titleFont, Size.Empty, TextFormatFlags.NoPadding).Width + space;
            TextRenderer.DrawText(g, _state, _stateFont, line, Theme.MutedText, flags);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                _titleFont.Dispose();
                _stateFont.Dispose();
            }
            base.Dispose(disposing);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
    }
}
