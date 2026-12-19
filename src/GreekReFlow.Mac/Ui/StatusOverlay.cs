using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac.Ui
{
    /// <summary>
    /// A pill near the top of the screen: the logo, "GreekReFlow" and an ON or PAUSED badge, or a short message.
    /// It never takes the keyboard, fades in and out, and disappears when clicked.
    /// </summary>
    internal sealed class StatusOverlay : Window
    {
        private readonly DispatcherTimer _timer = new DispatcherTimer();
        private int _ticks;
        private const int FadeTicks = 8, HoldTicks = 60; // 16 ms each: about 1.2 s on screen

        public StatusOverlay()
        {
            SystemDecorations = SystemDecorations.None;
            Topmost = true;
            ShowActivated = false;
            ShowInTaskbar = false;
            CanResize = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            _timer.Interval = TimeSpan.FromMilliseconds(16);
            _timer.Tick += (_, _) => Step();
            PointerPressed += (_, _) => Finish();
        }

        public void ShowStatus(bool on) => ShowContent(null, on ? L.OverlayOn : L.OverlayOff, on ? Palette.AccentColor : Palette.OffColor);

        public void ShowMessage(string message, Color color) => ShowContent(message, null, color);

        private void ShowContent(string? message, string? badge, Color color)
        {
            Palette.Refresh();
            StackPanel row = Kit.Row(10, Kit.Logo(26), Kit.Label("GreekReFlow", 15, Palette.Text, FontWeight.SemiBold));
            row.VerticalAlignment = VerticalAlignment.Center;
            if (badge != null)
                row.Children.Add(new Border
                {
                    Background = new SolidColorBrush(color),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 2),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = badge, FontSize = 12, FontWeight = FontWeight.Bold, Foreground = Brushes.White },
                });
            if (message != null) row.Children.Add(Kit.Label(message, 14, Palette.MutedText));
            Content = new Border
            {
                Background = Palette.Surface,
                BorderBrush = Palette.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(22),
                Padding = new Thickness(16, 9),
                Margin = new Thickness(12),
                BoxShadow = BoxShadows.Parse("0 4 16 0 #40000000"),
                Child = row,
            };

            Opacity = 0;
            if (!IsVisible) Show();
            // Centered near the top of the main screen, under the menu bar.
            Avalonia.Platform.Screen? screen = Screens.Primary;
            if (screen != null)
            {
                Measure(Size.Infinity);
                double scale = screen.Scaling;
                PixelRect area = screen.WorkingArea;
                int width = (int)(DesiredSize.Width * scale);
                Position = new PixelPoint(area.X + (area.Width - width) / 2, area.Y + (int)(36 * scale));
            }
            _ticks = 0;
            _timer.Start();
        }

        private void Step()
        {
            _ticks++;
            if (_ticks <= FadeTicks) Opacity = _ticks / (double)FadeTicks;
            else if (_ticks > FadeTicks + HoldTicks) Opacity = Math.Max(0, 1 - (_ticks - FadeTicks - HoldTicks) / (double)FadeTicks);
            if (_ticks >= FadeTicks * 2 + HoldTicks) Finish();
        }

        private void Finish()
        {
            _timer.Stop();
            Hide();
        }
    }
}
